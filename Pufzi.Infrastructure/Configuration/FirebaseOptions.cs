namespace Pufzi.Infrastructure.Configuration;

/// <summary>
/// Conține configurația necesară pentru
/// integrarea Firebase Cloud Messaging.
/// </summary>
public sealed class FirebaseOptions
{
    public const string SectionName = "Firebase";

    public bool Enabled { get; set; }

    public string ProjectId { get; set; } = string.Empty;
}