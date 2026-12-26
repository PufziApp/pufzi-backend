using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Pufzi.Contracts.Requests.Auth;
using Pufzi.Contracts.Responses.Auth;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Infrastructure.Authentication;
using Pufzi.Infrastructure.Email;
using Pufzi.Services.EmailTemplates;

namespace Pufzi.Services.Auth;

public class AuthService : IAuthService
{
    private readonly PufziDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ISecureTokenGenerator _tokenGenerator;
    private readonly IJwtService _jwtService;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly IGoogleAuthService _googleAuthService;

    public AuthService(
        PufziDbContext dbContext,
        IPasswordHasher passwordHasher,
        ISecureTokenGenerator tokenGenerator,
        IJwtService jwtService,
        IEmailService emailService,
        IConfiguration configuration,
        IGoogleAuthService googleAuthService)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _tokenGenerator = tokenGenerator;
        _jwtService = jwtService;
        _emailService = emailService;
        _configuration = configuration;
        _googleAuthService = googleAuthService;
    }

    public async Task<RegisterResponse> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidatePassword(
            request.Password,
            request.ConfirmPassword);

        var firstName = request.FirstName.Trim();
        var lastName = request.LastName.Trim();
        var email = request.Email.Trim();
        var normalizedEmail = email.ToLowerInvariant();

        var emailExists = await _dbContext.Users
            .AnyAsync(
                x => x.NormalizedEmail == normalizedEmail,
                cancellationToken);

        if (emailExists)
        {
            throw new InvalidOperationException(
                "Există deja un cont cu această adresă de email.");
        }

        var now = DateTime.UtcNow;

        var user = new User
        {
            Id = Guid.NewGuid(),
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            NormalizedEmail = normalizedEmail,

            PasswordHash =
                _passwordHasher.Hash(request.Password),

            PlatformRole = PlatformRole.User,

            EmailConfirmed = false,
            IsActive = true,

            CreatedAt = now,
            UpdatedAt = now
        };

        _dbContext.Users.Add(user);

        var confirmationToken =
            _tokenGenerator.GenerateToken();

        var userToken = new UserToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,

            Type = UserTokenType.EmailConfirmation,

            TokenHash =
                _tokenGenerator.HashToken(
                    confirmationToken),

            CreatedAt = now,
            ExpiresAt = now.AddHours(24)
        };

        _dbContext.UserTokens.Add(userToken);

        await _dbContext.SaveChangesAsync(
            cancellationToken);

        var apiUrl =
            _configuration["Api:PublicUrl"]
            ?? throw new InvalidOperationException(
                "API public URL is not configured.");

        var confirmationUrl =
            $"{apiUrl.TrimEnd('/')}/api/auth/confirm-email" +
            $"?token={Uri.EscapeDataString(confirmationToken)}";

        var htmlContent =
            AuthEmailTemplates.EmailConfirmation(
                user.FirstName,
                confirmationUrl);

        await _emailService.SendAsync(
            user.Email,
            "Confirmă contul Pufzi",
            htmlContent,
            cancellationToken);

        return new RegisterResponse
        {
            Message =
                "Contul a fost creat. Verifică emailul pentru confirmare."
        };
    }

    public async Task ConfirmEmailAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException(
                "Tokenul de confirmare este invalid.");
        }

        var tokenHash =
            _tokenGenerator.HashToken(token);

        var userToken = await _dbContext.UserTokens
            .Include(x => x.User)
            .FirstOrDefaultAsync(
                x =>
                    x.TokenHash == tokenHash &&
                    x.Type == UserTokenType.EmailConfirmation,
                cancellationToken);

        if (userToken is null)
        {
            throw new InvalidOperationException(
                "Tokenul de confirmare este invalid.");
        }

        if (userToken.UsedAt.HasValue)
        {
            throw new InvalidOperationException(
                "Acest link de confirmare a fost deja folosit.");
        }

        if (userToken.ExpiresAt <= DateTime.UtcNow)
        {
            throw new InvalidOperationException(
                "Linkul de confirmare a expirat.");
        }

        var now = DateTime.UtcNow;

        userToken.User.EmailConfirmed = true;
        userToken.User.UpdatedAt = now;
        userToken.UsedAt = now;

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }

    public async Task<AuthResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail =
            request.Email.Trim().ToLowerInvariant();

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var user = await _dbContext.Users
            .FromSqlInterpolated(
                $"""
            SELECT *
            FROM "Users"
            WHERE "NormalizedEmail" = {normalizedEmail}
            FOR UPDATE
            """)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        if (user is null ||
            string.IsNullOrWhiteSpace(user.PasswordHash) ||
            !_passwordHasher.Verify(
                request.Password,
                user.PasswordHash))
        {
            throw new UnauthorizedAccessException(
                "Email sau parolă incorectă.");
        }

        if (!user.IsActive)
        {
            throw new UnauthorizedAccessException(
                "Contul este dezactivat.");
        }

        if (!user.EmailConfirmed)
        {
            throw new UnauthorizedAccessException(
                "Adresa de email nu a fost confirmată.");
        }

        var response = await CreateAuthResponseAsync(
            user,
            request.RememberMe,
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return response;
    }

    public async Task<AuthResponse> GoogleLoginAsync(
    GoogleLoginRequest request,
    CancellationToken cancellationToken = default)
    {
        var googleUser =
            await _googleAuthService.ValidateIdTokenAsync(
                request.IdToken,
                cancellationToken);

        var normalizedEmail =
            googleUser.Email.Trim().ToLowerInvariant();

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var externalLogin =
            await _dbContext.ExternalLogins
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x =>
                        x.Provider == ExternalLoginProvider.Google &&
                        x.ProviderUserId == googleUser.Subject,
                    cancellationToken);

        if (externalLogin is not null)
        {
            var existingUser = await LockUserAsync(
                externalLogin.UserId,
                cancellationToken);

            if (existingUser is null ||
                !existingUser.IsActive ||
                !existingUser.EmailConfirmed)
            {
                throw new UnauthorizedAccessException(
                    "Contul nu este eligibil pentru autentificare.");
            }

            var existingResponse =
                await CreateAuthResponseAsync(
                    existingUser,
                    rememberMe: true,
                    cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return existingResponse;
        }

        var user = await _dbContext.Users
            .FromSqlInterpolated(
                $"""
            SELECT *
            FROM "Users"
            WHERE "NormalizedEmail" = {normalizedEmail}
            FOR UPDATE
            """)
            .SingleOrDefaultAsync(cancellationToken);

        var now = DateTime.UtcNow;

        if (user is null)
        {
            user = new User
            {
                Id = Guid.NewGuid(),

                FirstName = googleUser.FirstName.Trim(),

                LastName = googleUser.LastName.Trim(),

                Email = googleUser.Email.Trim(),

                NormalizedEmail = normalizedEmail,

                PasswordHash = null,

                PlatformRole = PlatformRole.User,

                EmailConfirmed = true,

                IsActive = true,

                CreatedAt = now,

                UpdatedAt = now
            };

            _dbContext.Users.Add(user);
        }
        else
        {
            if (!user.IsActive)
            {
                throw new UnauthorizedAccessException(
                    "Contul este dezactivat.");
            }

            // Verificăm din nou asocierea după
            // obținerea blocării utilizatorului.
            externalLogin =
                await _dbContext.ExternalLogins
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        x =>
                            x.Provider == ExternalLoginProvider.Google &&
                            x.ProviderUserId == googleUser.Subject,
                        cancellationToken);

            if (externalLogin is not null)
            {
                if (externalLogin.UserId != user.Id ||
                    !user.EmailConfirmed)
                {
                    throw new UnauthorizedAccessException(
                        "Asocierea contului Google este invalidă.");
                }

                var existingResponse =
                    await CreateAuthResponseAsync(
                        user,
                        rememberMe: true,
                        cancellationToken);

                await transaction.CommitAsync(
                    cancellationToken);

                return existingResponse;
            }

            // Nu asociem automat o identitate Google
            // unui cont existent doar pe baza emailului.
            throw new InvalidOperationException(
                "Există deja un cont cu această adresă de email. " +
                "Autentifică-te folosind metoda inițială.");
        }

        var googleLogin = new ExternalLogin
        {
            Id = Guid.NewGuid(),

            UserId = user.Id,

            Provider = ExternalLoginProvider.Google,

            ProviderUserId = googleUser.Subject,

            CreatedAt = now
        };

        _dbContext.ExternalLogins.Add(googleLogin);

        await _dbContext.SaveChangesAsync(
            cancellationToken);

        var response = await CreateAuthResponseAsync(
            user,
            rememberMe: true,
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return response;
    }

    public async Task<AuthResponse> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new UnauthorizedAccessException(
                "Refresh token invalid.");
        }

        var tokenHash =
            _tokenGenerator.HashToken(refreshToken);

        var tokenOwner = await _dbContext.RefreshTokens
            .AsNoTracking()
            .Where(x => x.TokenHash == tokenHash)
            .Select(x => new
            {
                x.UserId
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (tokenOwner is null)
        {
            throw new UnauthorizedAccessException(
                "Refresh token invalid.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var user = await LockUserAsync(
            tokenOwner.UserId,
            cancellationToken);

        if (user is null ||
            !user.IsActive ||
            !user.EmailConfirmed)
        {
            throw new UnauthorizedAccessException(
                "Contul nu este eligibil pentru autentificare.");
        }

        var storedToken = await _dbContext.RefreshTokens
            .FromSqlInterpolated(
                $"""
            SELECT *
            FROM "RefreshTokens"
            WHERE "TokenHash" = {tokenHash}
            FOR UPDATE
            """)
            .SingleOrDefaultAsync(cancellationToken);

        var now = DateTime.UtcNow;

        if (storedToken is null ||
            storedToken.UserId != user.Id ||
            storedToken.RevokedAt.HasValue ||
            storedToken.ExpiresAt <= now ||
            storedToken.SessionId == Guid.Empty)
        {
            throw new UnauthorizedAccessException(
                "Refresh token invalid sau expirat.");
        }

        var accessTokenExpiresAt =
            now.AddMinutes(
                GetAccessTokenExpirationMinutes());

        var refreshTokenExpiresAt =
            now.AddDays(
                GetRefreshTokenExpirationDays());

        var newRefreshToken =
            _tokenGenerator.GenerateToken();

        var newRefreshTokenHash =
            _tokenGenerator.HashToken(
                newRefreshToken);

        storedToken.RevokedAt = now;

        storedToken.ReplacedByTokenHash =
            newRefreshTokenHash;

        var newStoredToken = new RefreshToken
        {
            Id = Guid.NewGuid(),

            UserId = user.Id,

            SessionId = storedToken.SessionId,

            TokenHash = newRefreshTokenHash,

            CreatedAt = now,

            ExpiresAt = refreshTokenExpiresAt,

            RememberMe = storedToken.RememberMe
        };

        _dbContext.RefreshTokens.Add(
            newStoredToken);

        var accessToken =
            GenerateAccessToken(
                user,
                storedToken.SessionId);

        await _dbContext.SaveChangesAsync(
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return new AuthResponse
        {
            AccessToken = accessToken,

            RefreshToken = newRefreshToken,

            AccessTokenExpiresAt =
                accessTokenExpiresAt,

            RefreshTokenExpiresAt =
                refreshTokenExpiresAt,

            RememberMe =
                storedToken.RememberMe
        };
    }

    public async Task LogoutAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var tokenHash =
            _tokenGenerator.HashToken(refreshToken);

        var storedToken = await _dbContext.RefreshTokens
            .AsNoTracking()
            .Where(x => x.TokenHash == tokenHash)
            .Select(x => new
            {
                x.UserId,
                x.SessionId
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (storedToken is null ||
            storedToken.SessionId == Guid.Empty)
        {
            return;
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var user = await LockUserAsync(
            storedToken.UserId,
            cancellationToken);

        if (user is null)
        {
            return;
        }

        var nowUtc = DateTime.UtcNow;

        await _dbContext.RefreshTokens
            .Where(x =>
                x.UserId == storedToken.UserId &&
                x.SessionId == storedToken.SessionId &&
                x.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.RevokedAt,
                        (DateTime?)nowUtc),
                cancellationToken);

        await _dbContext.UserDevices
            .Where(x =>
                x.UserId == storedToken.UserId &&
                x.SessionId == storedToken.SessionId &&
                x.IsActive)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.IsActive,
                        false)
                    .SetProperty(
                        x => x.UpdatedAt,
                        nowUtc),
                cancellationToken);

        await _dbContext.WebPushSubscriptions
            .Where(x =>
                x.UserId == storedToken.UserId &&
                x.SessionId == storedToken.SessionId &&
                x.IsActive)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.IsActive,
                        false)
                    .SetProperty(
                        x => x.DeactivatedAt,
                        (DateTime?)nowUtc)
                    .SetProperty(
                        x => x.UpdatedAt,
                        nowUtc)
                    .SetProperty(
                        x => x.RegistrationVersion,
                        x => x.RegistrationVersion + 1),
                cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);
    }

    public async Task ForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail =
            request.Email.Trim().ToLowerInvariant();

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(
                x =>
                    x.NormalizedEmail == normalizedEmail &&
                    x.IsActive,
                cancellationToken);

        if (user is null)
        {
            return;
        }

        var now = DateTime.UtcNow;

        var resetToken =
            _tokenGenerator.GenerateToken();

        var resetTokenEntity = new UserToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,

            Type = UserTokenType.PasswordReset,

            TokenHash =
                _tokenGenerator.HashToken(
                    resetToken),

            CreatedAt = now,
            ExpiresAt = now.AddHours(1)
        };

        _dbContext.UserTokens.Add(
            resetTokenEntity);

        await _dbContext.SaveChangesAsync(
            cancellationToken);

        var frontendUrl =
            GetFrontendUrl();

        var resetUrl =
            $"{frontendUrl}/reset-password?token=" +
            Uri.EscapeDataString(resetToken);

        var htmlContent =
            AuthEmailTemplates.PasswordReset(
                user.FirstName,
                resetUrl);

        await _emailService.SendAsync(
            user.Email,
            "Resetare parolă Pufzi",
            htmlContent,
            cancellationToken);
    }

    public async Task ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidatePassword(
            request.Password,
            request.ConfirmPassword);

        if (string.IsNullOrWhiteSpace(request.Token))
        {
            throw new InvalidOperationException(
                "Tokenul este invalid.");
        }

        var tokenHash =
            _tokenGenerator.HashToken(
                request.Token);

        var tokenOwner = await _dbContext.UserTokens
            .AsNoTracking()
            .Where(x =>
                x.TokenHash == tokenHash &&
                x.Type == UserTokenType.PasswordReset)
            .Select(x => new
            {
                x.UserId
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (tokenOwner is null)
        {
            throw new InvalidOperationException(
                "Linkul de resetare este invalid sau a expirat.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var user = await LockUserAsync(
            tokenOwner.UserId,
            cancellationToken);

        if (user is null || !user.IsActive)
        {
            throw new InvalidOperationException(
                "Linkul de resetare este invalid sau a expirat.");
        }

        var userToken = await _dbContext.UserTokens
            .SingleOrDefaultAsync(
                x =>
                    x.TokenHash == tokenHash &&
                    x.UserId == user.Id &&
                    x.Type == UserTokenType.PasswordReset,
                cancellationToken);

        var nowUtc = DateTime.UtcNow;

        if (userToken is null ||
            userToken.UsedAt.HasValue ||
            userToken.ExpiresAt <= nowUtc)
        {
            throw new InvalidOperationException(
                "Linkul de resetare este invalid sau a expirat.");
        }

        var passwordHash =
            _passwordHasher.Hash(
                request.Password);

        await _dbContext.Users
            .Where(x => x.Id == user.Id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.PasswordHash,
                        passwordHash)
                    .SetProperty(
                        x => x.UpdatedAt,
                        nowUtc),
                cancellationToken);

        await _dbContext.UserTokens
            .Where(x =>
                x.UserId == user.Id &&
                x.Type == UserTokenType.PasswordReset &&
                x.UsedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.UsedAt,
                        (DateTime?)nowUtc),
                cancellationToken);

        await _dbContext.RefreshTokens
            .Where(x =>
                x.UserId == user.Id &&
                x.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.RevokedAt,
                        (DateTime?)nowUtc),
                cancellationToken);

        await _dbContext.UserDevices
            .Where(x =>
                x.UserId == user.Id &&
                x.IsActive)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.IsActive,
                        false)
                    .SetProperty(
                        x => x.UpdatedAt,
                        nowUtc),
                cancellationToken);

        await _dbContext.WebPushSubscriptions
            .Where(x =>
                x.UserId == user.Id &&
                x.IsActive)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.IsActive,
                        false)
                    .SetProperty(
                        x => x.DeactivatedAt,
                        (DateTime?)nowUtc)
                    .SetProperty(
                        x => x.UpdatedAt,
                        nowUtc)
                    .SetProperty(
                        x => x.RegistrationVersion,
                        x => x.RegistrationVersion + 1),
                cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);
    }

    private async Task<AuthResponse> CreateAuthResponseAsync(
        User user,
        bool rememberMe,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        var sessionId = Guid.NewGuid();

        var accessTokenExpiresAt =
            now.AddMinutes(
                GetAccessTokenExpirationMinutes());

        var refreshTokenExpiresAt =
            now.AddDays(
                GetRefreshTokenExpirationDays());

        var accessToken =
            GenerateAccessToken(
                user,
                sessionId);

        var refreshToken =
            _tokenGenerator.GenerateToken();

        var refreshTokenEntity =
            new RefreshToken
            {
                Id = Guid.NewGuid(),

                UserId =
                    user.Id,

                SessionId =
                    sessionId,

                TokenHash =
                    _tokenGenerator.HashToken(
                        refreshToken),

                CreatedAt =
                    now,

                ExpiresAt =
                    refreshTokenExpiresAt,

                RememberMe =
                    rememberMe
            };

        _dbContext.RefreshTokens.Add(
            refreshTokenEntity);

        await _dbContext.SaveChangesAsync(
            cancellationToken);

        return new AuthResponse
        {
            AccessToken =
                accessToken,

            RefreshToken =
                refreshToken,

            AccessTokenExpiresAt =
                accessTokenExpiresAt,

            RefreshTokenExpiresAt =
                refreshTokenExpiresAt,

            RememberMe =
                rememberMe
        };
    }

    private async Task<User?> LockUserAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await _dbContext.Users
            .FromSqlInterpolated(
                $"""
            SELECT *
            FROM "Users"
            WHERE "Id" = {userId}
            FOR UPDATE
            """)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
    }

    private string GenerateAccessToken(
        User user,
        Guid sessionId)
    {
        return _jwtService.GenerateAccessToken(
            new JwtUserData
            {
                UserId =
                    user.Id,

                SessionId =
                    sessionId,

                Email =
                    user.Email,

                EmailConfirmed =
                    user.EmailConfirmed,

                PlatformRole =
                    user.PlatformRole.ToString()
            });
    }

    private string GetFrontendUrl()
    {
        return _configuration[
                "Frontend:WebUrl"]
            ?? throw new InvalidOperationException(
                "Frontend URL is not configured.");
    }

    private int GetAccessTokenExpirationMinutes()
    {
        var minutes =
            _configuration.GetValue<int>(
                "Jwt:AccessTokenExpirationMinutes");

        return minutes > 0
            ? minutes
            : 15;
    }

    private int GetRefreshTokenExpirationDays()
    {
        var days =
            _configuration.GetValue<int>(
                "Jwt:RefreshTokenExpirationDays");

        return days > 0
            ? days
            : 30;
    }

    private static void ValidatePassword(
    string password,
    string confirmPassword)
    {
        if (password != confirmPassword)
        {
            throw new InvalidOperationException(
                "Parolele nu coincid.");
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Parola este obligatorie.");
        }

        if (password.Length < 8)
        {
            throw new InvalidOperationException(
                "Parola trebuie să conțină cel puțin 8 caractere.");
        }

        if (password.Length > 128)
        {
            throw new InvalidOperationException(
                "Parola nu poate conține mai mult de 128 de caractere.");
        }

        if (!password.Any(char.IsUpper))
        {
            throw new InvalidOperationException(
                "Parola trebuie să conțină cel puțin o literă mare.");
        }

        if (!password.Any(char.IsDigit))
        {
            throw new InvalidOperationException(
                "Parola trebuie să conțină cel puțin o cifră.");
        }

        if (!password.Any(character =>
                !char.IsLetterOrDigit(character)))
        {
            throw new InvalidOperationException(
                "Parola trebuie să conțină cel puțin un caracter special.");
        }
    }
}