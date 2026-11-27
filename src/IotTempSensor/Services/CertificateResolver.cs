using System.Security.Cryptography.X509Certificates;
using IotTempSensor.Models;

namespace IotTempSensor.Services;

/// <summary>
/// Resolves the mTLS client certificate from the Windows certificate store
/// by subject name. The matched certificate must have an associated private
/// key (required for mutual TLS). The private key stays in the store and is
/// used in place by SChannel/SslStream - it is never exported.
/// </summary>
public static class CertificateResolver
{
    public static X509Certificate2 Resolve(CertConfig cfg)
    {
        if (!Enum.TryParse<StoreLocation>(cfg.StoreLocation, ignoreCase: true, out var location))
            throw new InvalidOperationException(
                $"cert.storeLocation '{cfg.StoreLocation}' is not valid (use CurrentUser or LocalMachine).");

        using var store = new X509Store(cfg.StoreName, location);
        store.Open(OpenFlags.ReadOnly);

        var wanted = cfg.SubjectName.Trim();
        var simpleWanted = wanted.StartsWith("CN=", StringComparison.OrdinalIgnoreCase)
            ? wanted[3..].Trim()
            : wanted;

        var matches = store.Certificates
            .Cast<X509Certificate2>()
            .Where(c =>
                string.Equals(c.Subject, wanted, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.GetNameInfo(X509NameType.SimpleName, forIssuer: false), simpleWanted,
                    StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matches.Count == 0)
            throw new InvalidOperationException(
                $"No certificate matching subject '{wanted}' was found in {location}\\{cfg.StoreName}.");

        var withKey = matches.Where(c => c.HasPrivateKey).ToList();

        if (withKey.Count == 0)
            throw new InvalidOperationException(
                $"A certificate matching '{wanted}' was found, but it has no associated private key. " +
                "Import the certificate together with its private key (as a .pfx).");

        if (withKey.Count > 1)
            throw new InvalidOperationException(
                $"Multiple certificates with a private key match '{wanted}'. " +
                "Use a subject that is unique within the store.");

        return withKey[0];
    }
}
