namespace Pufzi.Infrastructure.Antivirus;

public sealed class ClamAvOptions
{
    public const string SectionName = "ClamAv";

    public bool Enabled { get; init; } = true;

    public string Host { get; init; } = "localhost";

    public int Port { get; init; } = 3310;

    public int TimeoutSeconds { get; init; } = 120;

    public int MaxConcurrentScans { get; init; } = 2;
}