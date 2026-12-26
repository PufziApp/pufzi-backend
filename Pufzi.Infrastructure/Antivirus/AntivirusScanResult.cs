namespace Pufzi.Infrastructure.Antivirus;

public sealed class AntivirusScanResult
{
    public required AntivirusScanStatus Status { get; init; }

    public string? ThreatName { get; init; }

    public string? ErrorCode { get; init; }
}