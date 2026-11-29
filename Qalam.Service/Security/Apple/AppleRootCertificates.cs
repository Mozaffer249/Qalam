using System.Reflection;
using System.Security.Cryptography.X509Certificates;

namespace Qalam.Service.Security.Apple;

/// <summary>
/// Loads Apple's public Root CA certificates (G2 + G3) from embedded resources.
/// Used as the trust anchor for verifying App Store Server API responses and
/// App Store Server Notifications V2 JWS payloads.
/// </summary>
public static class AppleRootCertificates
{
    private static readonly Lazy<X509Certificate2Collection> _roots = new(LoadRoots);

    public static X509Certificate2Collection Roots => _roots.Value;

    private static X509Certificate2Collection LoadRoots()
    {
        var assembly = typeof(AppleRootCertificates).Assembly;
        var collection = new X509Certificate2Collection();

        foreach (var resourceName in new[]
        {
            "Qalam.Service.Security.Apple.Resources.AppleRootCA_G2.cer",
            "Qalam.Service.Security.Apple.Resources.AppleRootCA_G3.cer",
            "Qalam.Service.Security.Apple.Resources.AppleRootCA-G2.cer",
            "Qalam.Service.Security.Apple.Resources.AppleRootCA-G3.cer",
        })
        {
            var cert = TryLoad(assembly, resourceName);
            if (cert != null) collection.Add(cert);
        }

        if (collection.Count == 0)
            throw new InvalidOperationException(
                "Apple root CA certificates not found as embedded resources in Qalam.Service. " +
                "Expected Security/Apple/Resources/AppleRootCA-G2.cer and AppleRootCA-G3.cer.");

        return collection;
    }

    private static X509Certificate2? TryLoad(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream == null) return null;

        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return new X509Certificate2(ms.ToArray());
    }
}
