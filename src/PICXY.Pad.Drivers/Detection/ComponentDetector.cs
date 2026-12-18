namespace PICXY.Pad.Drivers.Detection;

using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using PICXY.Pad.Core.Interfaces;

/// <summary>
/// Detects component presence and verifies file hashes/signatures.
/// Read-only detection only — installation/repair/removal lands in Phase 7
/// with explicit consent, elevation, and rollback (spec §22).
/// </summary>
public sealed class ComponentDetector : IComponentDetector
{
    private readonly IReadOnlyList<ComponentProbe> _probes;

    public ComponentDetector(IReadOnlyList<ComponentProbe> probes) => _probes = probes;

    public Task<IReadOnlyList<ComponentInfo>> DetectAsync(CancellationToken ct = default)
    {
        var results = new List<ComponentInfo>(_probes.Count);

        foreach (var probe in _probes)
        {
            ct.ThrowIfCancellationRequested();

            if (!File.Exists(probe.ExpectedPath))
            {
                results.Add(new ComponentInfo
                {
                    Name = probe.Name,
                    State = ComponentState.Missing,
                    Detail = $"Not found at {probe.ExpectedPath}",
                });
                continue;
            }

            var version = System.Diagnostics.FileVersionInfo
                .GetVersionInfo(probe.ExpectedPath).FileVersion;

            if (probe.ExpectedSha256 is not null)
            {
                var actual = Convert.ToHexStringLower(
                    SHA256.HashData(File.ReadAllBytes(probe.ExpectedPath)));
                if (!string.Equals(actual, probe.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
                {
                    results.Add(new ComponentInfo
                    {
                        Name = probe.Name,
                        State = ComponentState.VerificationFailed,
                        Version = version,
                        Detail = "SHA-256 hash mismatch — file does not match the audited build.",
                    });
                    continue;
                }
            }

            bool signatureValid = TryValidateSignature(probe.ExpectedPath, out var publisher);
            results.Add(new ComponentInfo
            {
                Name = probe.Name,
                State = signatureValid || !probe.RequiresSignature
                    ? ComponentState.Installed
                    : ComponentState.VerificationFailed,
                Version = version,
                Publisher = publisher,
                Detail = signatureValid
                    ? "Signature valid."
                    : probe.RequiresSignature
                        ? "No valid Authenticode signature found."
                        : "Signature not required for this component.",
            });
        }

        return Task.FromResult<IReadOnlyList<ComponentInfo>>(results);
    }

    private static bool TryValidateSignature(string path, out string? publisher)
    {
        publisher = null;
        try
        {
            var cert = X509Certificate.CreateFromSignedFile(path);
            using var x509 = new X509Certificate2(cert);
            publisher = x509.Subject;
            // Full chain + time validity check:
            using var chain = new X509Chain();
            chain.ChainPolicy.RevocationMode = X509RevocationMode.Online;
            return chain.Build(x509);
        }
        catch (CryptographicException)
        {
            return false; // unsigned file
        }
        catch (IOException)
        {
            return false;
        }
    }
}

/// <summary>What to look for when probing one component.</summary>
public sealed record ComponentProbe
{
    public required string Name { get; init; }
    public required string ExpectedPath { get; init; }
    public string? ExpectedSha256 { get; init; }
    public bool RequiresSignature { get; init; } = true;
}
