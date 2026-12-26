namespace Pufzi.Services.Auth;

/// <summary>
/// Verifică dacă o sesiune de autentificare
/// este activă și aparține utilizatorului.
/// </summary>
public interface IAuthSessionValidator
{
    Task<bool> IsActiveAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default);
}