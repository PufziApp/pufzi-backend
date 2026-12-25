namespace Pufzi.Infrastructure.Antivirus;

public interface IAntivirusScanner
{
    Task<AntivirusScanResult> ScanAsync(
        Stream content,
        CancellationToken cancellationToken = default);
}