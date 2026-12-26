using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Pufzi.Contracts.Notifications.Requests;
using Pufzi.Contracts.Notifications.Responses;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Infrastructure.Configuration;
using Pufzi.Infrastructure.Notifications;
using Pufzi.Services.Auth;

namespace Pufzi.Services.Notifications.WebPush;

public sealed class WebPushSubscriptionService
    : IWebPushSubscriptionService
{
    private readonly PufziDbContext
        _dbContext;

    private readonly IAuthSessionValidator
        _sessionValidator;

    private readonly WebPushOptions
        _options;

    private readonly TimeProvider
        _timeProvider;

    public WebPushSubscriptionService(
        PufziDbContext dbContext,
        IAuthSessionValidator sessionValidator,
        IOptions<WebPushOptions> options,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;

        _sessionValidator = sessionValidator;

        _options = options.Value;

        _timeProvider = timeProvider;
    }

    public WebPushConfigurationResponse GetConfiguration()
    {
        return new WebPushConfigurationResponse
        {
            Enabled = _options.Enabled,

            PublicKey = _options.Enabled
                ? _options.PublicKey
                : null
        };
    }

    public async Task<WebPushSubscriptionResponse>
        RegisterAsync(
            Guid userId,
            Guid sessionId,
            RegisterWebPushSubscriptionRequest request,
            string? userAgent,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!_options.Enabled)
        {
            throw new InvalidOperationException(
                "Web Push is disabled.");
        }

        if (!WebPushInputValidator
                .IsAllowedEndpoint(request.Endpoint))
        {
            throw new ArgumentException(
                "Invalid Web Push endpoint.");
        }

        if (!WebPushInputValidator
                .HasValidSubscriptionKeys(
                    request.P256dh,
                    request.Auth))
        {
            throw new ArgumentException(
                "Invalid Web Push subscription keys.");
        }

        if (request.Language is not ("ro" or "en" or "hu"))
        {
            throw new ArgumentException(
                "Invalid notification language.");
        }

        if (request.RegistrationVersion <= 0 ||
            request.RegistrationVersion >
                9_007_199_254_740_991L)
        {
            throw new ArgumentException(
                "Invalid registration version.");
        }

        var expiresAt =
            request.ExpiresAt?.UtcDateTime;

        var endpointHash =
            Convert.ToHexString(
                    SHA256.HashData(
                        Encoding.UTF8.GetBytes(
                            request.Endpoint)))
                .ToLowerInvariant();

        await using var transaction =
            await _dbContext.Database
                .BeginTransactionAsync(
                    cancellationToken);

        await LockAndValidateSessionAsync(
            userId,
            sessionId,
            cancellationToken);

        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        if (expiresAt.HasValue &&
            expiresAt.Value <= nowUtc)
        {
            throw new ArgumentException(
                "Web Push subscription has expired.");
        }

        var subscription =
            await _dbContext.WebPushSubscriptions
                .SingleOrDefaultAsync(
                    x => x.EndpointHash == endpointHash,
                    cancellationToken);

        if (subscription is not null &&
            (
                subscription.UserId != userId ||
                subscription.SessionId != sessionId ||
                subscription.Endpoint != request.Endpoint
            ))
        {
            throw new InvalidOperationException(
                "A new Web Push subscription is required.");
        }

        var latestVersion =
            await _dbContext.WebPushSubscriptions
                .AsNoTracking()
                .Where(x =>
                    x.UserId == userId &&
                    x.SessionId == sessionId)
                .MaxAsync(
                    x => (long?)x.RegistrationVersion,
                    cancellationToken)
            ?? 0L;

        if (request.RegistrationVersion < latestVersion)
        {
            throw new InvalidOperationException(
                "Web Push registration is outdated.");
        }

        if (request.RegistrationVersion == latestVersion)
        {
            if (subscription is null ||
                !subscription.IsActive ||
                subscription.RegistrationVersion !=
                    latestVersion ||
                subscription.P256dh != request.P256dh ||
                subscription.Auth != request.Auth ||
                subscription.Language != request.Language ||
                subscription.ExpiresAt != expiresAt)
            {
                throw new InvalidOperationException(
                    "Registration version has already been used.");
            }

            subscription.LastSeenAt = nowUtc;

            await _dbContext.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return MapResponse(subscription);
        }

        await _dbContext.WebPushSubscriptions
            .Where(x =>
                x.UserId == userId &&
                x.SessionId == sessionId &&
                x.EndpointHash != endpointHash &&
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
                        nowUtc),
                cancellationToken);

        if (subscription is null)
        {
            subscription = new WebPushSubscription
            {
                Id = Guid.NewGuid(),

                UserId = userId,

                SessionId = sessionId,

                Endpoint = request.Endpoint,

                EndpointHash = endpointHash,

                CreatedAt = nowUtc
            };

            _dbContext.WebPushSubscriptions.Add(
                subscription);
        }

        subscription.P256dh = request.P256dh;

        subscription.Auth = request.Auth;

        subscription.Language = request.Language;

        subscription.UserAgent =
            NormalizeUserAgent(userAgent);

        subscription.RegistrationVersion =
            request.RegistrationVersion;

        subscription.ExpiresAt = expiresAt;

        subscription.IsActive = true;

        subscription.DeactivatedAt = null;

        subscription.LastSeenAt = nowUtc;

        subscription.UpdatedAt = nowUtc;

        try
        {
            await _dbContext.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException(
                "Web Push subscription was updated " +
                "concurrently. Please retry.");
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            throw new InvalidOperationException(
                "Web Push subscription registration " +
                "conflicted with another registration.");
        }

        return MapResponse(subscription);
    }

    public async Task UnregisterAsync(
        Guid userId,
        Guid sessionId,
        Guid subscriptionId,
        long registrationVersion,
        CancellationToken cancellationToken = default)
    {
        if (subscriptionId == Guid.Empty ||
            registrationVersion <= 0)
        {
            throw new ArgumentException(
                "Invalid Web Push subscription.");
        }

        await using var transaction =
            await _dbContext.Database
                .BeginTransactionAsync(
                    cancellationToken);

        await LockAndValidateSessionAsync(
            userId,
            sessionId,
            cancellationToken);

        var subscription =
            await _dbContext.WebPushSubscriptions
                .SingleOrDefaultAsync(
                    x =>
                        x.Id == subscriptionId &&
                        x.UserId == userId &&
                        x.SessionId == sessionId,
                    cancellationToken);

        if (subscription is null)
        {
            throw new KeyNotFoundException(
                "Web Push subscription was not found.");
        }

        if (subscription.RegistrationVersion !=
                registrationVersion)
        {
            throw new InvalidOperationException(
                "Web Push registration is outdated.");
        }

        if (subscription.IsActive)
        {
            var nowUtc =
                _timeProvider.GetUtcNow().UtcDateTime;

            subscription.IsActive = false;

            subscription.DeactivatedAt = nowUtc;

            subscription.UpdatedAt = nowUtc;

            await _dbContext.SaveChangesAsync(
                cancellationToken);
        }

        await transaction.CommitAsync(
            cancellationToken);
    }

    private async Task LockAndValidateSessionAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty ||
            sessionId == Guid.Empty)
        {
            throw new UnauthorizedAccessException(
                "Invalid authentication session.");
        }

        var user =
            await _dbContext.Users
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM "Users"
                    WHERE "Id" = {userId}
                    FOR UPDATE
                    """)
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    cancellationToken);

        if (user is null ||
            !user.IsActive ||
            !user.EmailConfirmed)
        {
            throw new UnauthorizedAccessException(
                "User account is not eligible.");
        }

        var sessionIsActive =
            await _sessionValidator.IsActiveAsync(
                userId,
                sessionId,
                cancellationToken);

        if (!sessionIsActive)
        {
            throw new UnauthorizedAccessException(
                "Authentication session is no longer active.");
        }
    }

    private static string? NormalizeUserAgent(
        string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return null;
        }

        userAgent = userAgent.Trim();

        return userAgent.Length <= 1024
            ? userAgent
            : userAgent[..1024];
    }

    private static WebPushSubscriptionResponse MapResponse(
        WebPushSubscription subscription)
    {
        return new WebPushSubscriptionResponse
        {
            Id = subscription.Id,

            Language = subscription.Language,

            IsActive = subscription.IsActive,

            RegistrationVersion =
                subscription.RegistrationVersion,

            CreatedAt = subscription.CreatedAt,

            LastSeenAt = subscription.LastSeenAt,

            ExpiresAt = subscription.ExpiresAt
        };
    }
}