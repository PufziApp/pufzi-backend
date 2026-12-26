using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Options;

namespace Pufzi.Infrastructure.Antivirus;

public sealed class ClamAvAntivirusScanner
    : IAntivirusScanner, IDisposable
{
    private const int BufferSize = 64 * 1024;

    private const int MaxResponseBytes = 4096;

    private const long MaxScanSizeBytes =
        20L * 1024 * 1024;

    private readonly ClamAvOptions _options;

    private readonly SemaphoreSlim _scanGate;

    public ClamAvAntivirusScanner(
        IOptions<ClamAvOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _options = options.Value;

        if (string.IsNullOrWhiteSpace(_options.Host))
        {
            throw new InvalidOperationException(
                "Hostname-ul ClamAV nu este configurat.");
        }

        if (_options.Port is < 1 or > 65535)
        {
            throw new InvalidOperationException(
                "Portul ClamAV este invalid.");
        }

        if (_options.TimeoutSeconds is < 1 or > 300)
        {
            throw new InvalidOperationException(
                "Timeout-ul ClamAV este invalid.");
        }

        if (_options.MaxConcurrentScans is < 1 or > 8)
        {
            throw new InvalidOperationException(
                "Numărul scanărilor simultane este invalid.");
        }

        _scanGate = new SemaphoreSlim(
            _options.MaxConcurrentScans,
            _options.MaxConcurrentScans);
    }

    public async Task<AntivirusScanResult> ScanAsync(
        Stream content,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        cancellationToken.ThrowIfCancellationRequested();

        if (!content.CanRead || !content.CanSeek)
        {
            throw new ArgumentException(
                "Stream-ul trebuie să permită citirea " +
                "și repoziționarea.",
                nameof(content));
        }

        if (!_options.Enabled)
        {
            return Unavailable("AntivirusDisabled");
        }

        if (content.Length <= 0 ||
            content.Length > MaxScanSizeBytes)
        {
            return Unavailable("InvalidScanSize");
        }

        using var timeoutSource =
            CancellationTokenSource
                .CreateLinkedTokenSource(
                    cancellationToken);

        timeoutSource.CancelAfter(
            TimeSpan.FromSeconds(
                _options.TimeoutSeconds));

        var scanToken = timeoutSource.Token;

        var originalPosition = content.Position;

        var gateAcquired = false;

        try
        {
            await _scanGate.WaitAsync(scanToken);

            gateAcquired = true;

            content.Position = 0;

            using var client = new TcpClient();

            await client.ConnectAsync(
                _options.Host,
                _options.Port,
                scanToken);

            await using var networkStream =
                client.GetStream();

            await networkStream.WriteAsync(
                Encoding.ASCII.GetBytes("zINSTREAM\0"),
                scanToken);

            var buffer = new byte[BufferSize];

            var chunkLength = new byte[4];

            long totalBytes = 0;

            while (true)
            {
                var bytesRead =
                    await content.ReadAsync(
                        buffer.AsMemory(),
                        scanToken);

                if (bytesRead == 0)
                {
                    break;
                }

                totalBytes += bytesRead;

                if (totalBytes > MaxScanSizeBytes)
                {
                    return Unavailable(
                        "ScanSizeLimitExceeded");
                }

                BinaryPrimitives.WriteUInt32BigEndian(
                    chunkLength,
                    (uint)bytesRead);

                await networkStream.WriteAsync(
                    chunkLength.AsMemory(),
                    scanToken);

                await networkStream.WriteAsync(
                    buffer.AsMemory(0, bytesRead),
                    scanToken);
            }

            if (totalBytes != content.Length ||
                totalBytes == 0)
            {
                return Unavailable(
                    "IncompleteScanContent");
            }

            Array.Clear(
                chunkLength,
                0,
                chunkLength.Length);

            await networkStream.WriteAsync(
                chunkLength.AsMemory(),
                scanToken);

            await networkStream.FlushAsync(
                scanToken);

            var response = await ReadResponseAsync(
                networkStream,
                scanToken);

            return ParseResponse(response);
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            return Unavailable("AntivirusTimeout");
        }
        catch (SocketException)
        {
            return Unavailable(
                "AntivirusConnectionFailed");
        }
        catch (IOException)
        {
            return Unavailable(
                "AntivirusCommunicationFailed");
        }
        finally
        {
            if (gateAcquired)
            {
                _scanGate.Release();
            }

            content.Position = originalPosition;
        }
    }

    private static async Task<string?>
        ReadResponseAsync(
            NetworkStream stream,
            CancellationToken cancellationToken)
    {
        var buffer = new byte[512];

        using var response = new MemoryStream();

        while (true)
        {
            var bytesRead = await stream.ReadAsync(
                buffer.AsMemory(),
                cancellationToken);

            if (bytesRead == 0)
            {
                return null;
            }

            for (var index = 0;
                 index < bytesRead;
                 index++)
            {
                if (buffer[index] == 0)
                {
                    return Encoding.UTF8.GetString(
                        response.ToArray());
                }

                if (response.Length >= MaxResponseBytes)
                {
                    return null;
                }

                response.WriteByte(buffer[index]);
            }
        }
    }

    private static AntivirusScanResult ParseResponse(
        string? response)
    {
        if (string.IsNullOrWhiteSpace(response))
        {
            return Unavailable(
                "InvalidAntivirusResponse");
        }

        if (string.Equals(
                response,
                "stream: OK",
                StringComparison.Ordinal))
        {
            return new AntivirusScanResult
            {
                Status = AntivirusScanStatus.Clean
            };
        }

        const string prefix = "stream: ";
        const string suffix = " FOUND";

        if (response.StartsWith(
                prefix,
                StringComparison.Ordinal) &&
            response.EndsWith(
                suffix,
                StringComparison.Ordinal))
        {
            var threatName = response[
                prefix.Length..^suffix.Length];

            if (string.IsNullOrWhiteSpace(threatName))
            {
                return Unavailable(
                    "InvalidAntivirusResponse");
            }

            return new AntivirusScanResult
            {
                Status = AntivirusScanStatus.Infected,

                ThreatName = threatName
            };
        }

        return Unavailable("AntivirusScanFailed");
    }

    private static AntivirusScanResult Unavailable(
        string errorCode)
    {
        return new AntivirusScanResult
        {
            Status = AntivirusScanStatus.Unavailable,

            ErrorCode = errorCode
        };
    }

    public void Dispose()
    {
        _scanGate.Dispose();
    }
}