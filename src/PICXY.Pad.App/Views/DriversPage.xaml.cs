namespace PICXY.Pad.App.Views;

using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Microsoft.Extensions.DependencyInjection;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Devices.Providers;
using PICXY.Pad.Virtual.Backends;

/// <summary>
/// Drivers &amp; Components page (spec §23): read-only detection of the
/// components PICXY PAD actually depends on, with an explicit statement of
/// what is NOT shipped (no driver payload — TD-005). Nothing is installed,
/// removed or "repaired" from here (Phase 7 limitation, stated honestly).
/// </summary>
public sealed partial class DriversPage : Page
{
    private string _report = "";

    public DriversPage()
    {
        InitializeComponent();
        _ = RefreshAsync();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async Task RefreshAsync()
    {
        // Spec §23 detection engine: presence + hash + signature per probe.
        try
        {
            var detector = App.Services.GetRequiredService<IComponentDetector>();
            var components = await detector.DetectAsync();
            DetectionText.Text = string.Join(
                Environment.NewLine,
                components.Select(c =>
                    $"• {c.Name}: {c.State}" +
                    (string.IsNullOrEmpty(c.Version) ? "" : $" (v{c.Version})") +
                    $" — {c.Detail}"));
        }
        catch (Exception ex)
        {
            DetectionText.Text = $"Detection failed: {ex.Message}";
        }

        var sb = new StringBuilder();

        sb.AppendLine($"Windows: {Environment.OSVersion.VersionString} ({RuntimeInformation.OSArchitecture})");
        sb.AppendLine($".NET runtime: {Environment.Version} (self-contained with the app)");
        sb.AppendLine($"Windows App SDK: {typeof(Microsoft.UI.Xaml.Application).Assembly.GetName().Version}");
        sb.AppendLine($"Executable: {Environment.ProcessPath ?? "unknown"}");

        try
        {
            using var hid = new HidGamepadProvider();
            sb.AppendLine($"HID provider: loaded (\"{hid.Name}\")");
        }
        catch (Exception ex)
        {
            sb.AppendLine($"HID provider: FAILED to load — {ex.Message}");
        }

        try
        {
            using var xinput = new XInputProvider();
            sb.AppendLine($"XInput provider: loaded (\"{xinput.Name}\")");
        }
        catch (Exception ex)
        {
            sb.AppendLine($"XInput provider: FAILED to load — {ex.Message}");
        }

        var backend = new UnconfiguredBackend();
        var status = backend.GetStatusAsync(CancellationToken.None).GetAwaiter().GetResult();
        sb.AppendLine($"Virtual backend: {status.Status} — {status.Message}");
        sb.AppendLine("Driver payload: NOT BUNDLED (TD-005) — no install/repair/remove available.");

        _report = sb.ToString();
        ComponentsText.Text = _report;

        SignatureText.Text = DescribeSignature();
        ShowStatus("Scan complete.");
    }

    private static string DescribeSignature()
    {
        string? exe = Environment.ProcessPath;
        if (exe is null)
            return "Executable path unavailable.";

        try
        {
            using var cert = new X509Certificate2(exe);
            return $"Signed by: {cert.Subject} (validity {cert.NotBefore:d} – {cert.NotAfter:d}).";
        }
        catch (CryptographicException)
        {
            return "NOT SIGNED — development build. Release artifacts must be Authenticode-signed before distribution.";
        }
        catch (Exception ex)
        {
            return $"Signature check failed: {ex.Message}";
        }
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(
            "PICXY PAD — component report" + Environment.NewLine +
            Environment.NewLine +
            DetectionText.Text + Environment.NewLine + Environment.NewLine +
            _report + Environment.NewLine +
            SignatureText.Text);
        Clipboard.SetContent(package);
        ShowStatus("Report copied to clipboard.");
    }

    private void ShowStatus(string message)
    {
        StatusText.Text = message;
        StatusBorder.Visibility = Visibility.Visible;
    }
}
