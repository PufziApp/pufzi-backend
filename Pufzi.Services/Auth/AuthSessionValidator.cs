using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database;

namespace Pufzi.Services.Auth;

/// <summary>
/// Validează sesiunile de autentificare
/// folosind datele persistate în PostgreSQL.
/// </summary>
public sealed class AuthSessionValidator
    : IAuthSessionValidator
{
    private readonly PufziDbContext _dbContext;

    public AuthSessionValidator(
        PufziDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<bool> IsActiveAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty ||
            sessionId == Guid.Empty)
        {
            return false;
        }

        var nowUtc = DateTime.UtcNow;

        return await _dbContext.RefreshTokens
            .AsNoTracking()
            .AnyAsync(
                x =>
                    x.UserId == userId &&
                    x.SessionId == sessionId &&
                    x.RevokedAt == null &&
                    x.ExpiresAt > nowUtc &&
                    x.User.IsActive &&
                    x.User.EmailConfirmed,
                cancellationToken);
    }
}