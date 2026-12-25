using System.Security.Cryptography;
using Pufzi.Infrastructure.Configuration;

namespace Pufzi.Infrastructure.Notifications;

public static class WebPushInputValidator
{
    public static bool IsAllowedEndpoint(
        string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint) ||
            endpoint.Length > 4096 ||
            !endpoint.StartsWith(
                "https://",
                StringComparison.Ordinal))
        {
            return false;
        }

        if (!Uri.TryCreate(
                endpoint,
                UriKind.Absolute,
                out var uri) ||
            !uri.IsWellFormedOriginalString() ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !uri.IsDefaultPort ||
            uri.HostNameType != UriHostNameType.Dns ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            return false;
        }

        var host = uri.IdnHost;

        return
            host.Equals(
                "fcm.googleapis.com",
                StringComparison.OrdinalIgnoreCase) ||

            host.Equals(
                "updates.push.services.mozilla.com",
                StringComparison.OrdinalIgnoreCase) ||

            host.EndsWith(
                ".push.apple.com",
                StringComparison.OrdinalIgnoreCase) ||

            host.EndsWith(
                ".notify.windows.com",
                StringComparison.OrdinalIgnoreCase);
    }

    public static bool HasValidSubscriptionKeys(
        string? p256dh,
        string? auth)
    {
        if (!TryDecodeBase64Url(
                p256dh,
                65,
                out var publicKey) ||
            !TryDecodeBase64Url(
                auth,
                16,
                out _) ||
            publicKey[0] != 0x04)
        {
            return false;
        }

        try
        {
            using var ecdh =
                ECDiffieHellman.Create(
                    new ECParameters
                    {
                        Curve =
                            ECCurve.NamedCurves.nistP256,

                        Q = new ECPoint
                        {
                            X = publicKey[1..33],

                            Y = publicKey[33..65]
                        }
                    });

            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool TryDecodeBase64Url(
        string? value,
        int expectedBytes,
        out byte[] bytes)
    {
        bytes = [];

        var expectedLength =
            (expectedBytes * 8 + 5) / 6;

        if (string.IsNullOrWhiteSpace(value) ||
            value.Length != expectedLength ||
            !value.All(x =>
                char.IsAsciiLetterOrDigit(x) ||
                x is '-' or '_'))
        {
            return false;
        }

        try
        {
            var base64 = value
                .Replace('-', '+')
                .Replace('_', '/');

            base64 = base64.PadRight(
                (base64.Length + 3) / 4 * 4,
                '=');

            bytes =
                Convert.FromBase64String(base64);

            return bytes.Length == expectedBytes;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static bool HasValidVapidConfiguration(
        WebPushOptions options)
    {
        if (!options.Enabled)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(options.Subject) ||
            !Uri.TryCreate(
                options.Subject,
                UriKind.Absolute,
                out var subject) ||
            (
                subject.Scheme != Uri.UriSchemeMailto &&
                subject.Scheme != Uri.UriSchemeHttps
            ))
        {
            return false;
        }

        if (!TryDecodeBase64Url(
                options.PublicKey,
                65,
                out var publicKey) ||
            publicKey[0] != 0x04)
        {
            return false;
        }

        if (!TryDecodeBase64Url(
                options.PrivateKey,
                32,
                out var privateKey))
        {
            return false;
        }

        try
        {
            var publicParameters = new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,

                Q = new ECPoint
                {
                    X = publicKey[1..33],

                    Y = publicKey[33..65]
                }
            };

            var privateParameters = publicParameters;

            privateParameters.D = privateKey;

            using var signer =
                ECDsa.Create(privateParameters);

            using var verifier =
                ECDsa.Create(publicParameters);

            byte[] validationData = [1, 2, 3];

            var signature =
                signer.SignData(
                    validationData,
                    HashAlgorithmName.SHA256);

            return verifier.VerifyData(
                validationData,
                signature,
                HashAlgorithmName.SHA256);
        }
        catch (CryptographicException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(privateKey);
        }
    }
}