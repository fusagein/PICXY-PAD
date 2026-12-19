namespace PICXY.Pad.App.Views;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using PICXY.Pad.Diagnostics;

/// <summary>
/// Diagnostics center (spec §32 / Phase 6E): runs DiagnosticsRunner, renders
/// pass/fail/skip results honestly, exports JSON, copies to clipboard.
/// </summary>
public sealed partial class DiagnosticsPage : Page
{
    private IReadOnlyList<DiagnosticResult> _results = [];

    public DiagnosticsPage()
    {
        InitializeComponent();
    }

    private async void Run_Click(object sender, RoutedEventArgs e)
    {
        RunButton.IsEnabled = false;
        ExportButton.IsEnabled = false;
        CopyButton.IsEnabled = false;
        ResultsPanel.Children.Clear();
        RunProgress.IsActive = true;
        RunProgress.Visibility = Visibility.Visible;
        ShowStatus("Running diagnostics…");

        try
        {
            var results = await Task.Run(() =>
                DiagnosticsRunner.RunAsync(
                    msg => DispatcherQueue.TryEnqueue(() => ShowStatus(msg))));

            _results = results;
            foreach (var r in results)
                ResultsPanel.Children.Add(BuildRow(r));

            int failed = results.Count(r => r.Status == "fail");
            int skipped = results.Count(r => r.Status == "skip");
            ShowStatus(
                failed == 0
                    ? $"Done — {results.Count} checks, all healthy" +
                      (skipped > 0 ? $" ({skipped} skipped)" : "") + "."
                    : $"Done — {failed} of {results.Count} checks FAILED.");
            ExportButton.IsEnabled = true;
            CopyButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            ShowStatus($"Diagnostics crashed: {ex.Message}", error: true);
        }
        finally
        {
            RunProgress.IsActive = false;
            RunProgress.Visibility = Visibility.Collapsed;
            RunButton.IsEnabled = true;
        }
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_results.Count == 0) return;

        try
        {
            var picker = new FileSavePicker
            {
                SuggestedFileName = $"picxy-diagnostics-{DateTime.Now:yyyyMMdd-HHmmss}",
            };
            picker.FileTypeChoices.Add("JSON", [".json"]);

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(MainWindow.Instance!);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSaveFileAsync();
            if (file is null) return; // user cancelled

            await FileIO.WriteTextAsync(file, DiagnosticsRunner.ToJson(_results));
            ShowStatus($"Exported to {file.Path}");
        }
        catch (Exception ex)
        {
            ShowStatus($"Export failed: {ex.Message}", error: true);
        }
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (_results.Count == 0) return;

        string text = string.Join(
            Environment.NewLine,
            _results.Select(r => $"{r.StatusGlyph} {r.Name}: {r.Detail}"));

        var package = new DataPackage();
        package.SetText(text);
        Clipboard.SetContent(package);
        ShowStatus("Results copied to clipboard.");
    }

    private static UIElement BuildRow(DiagnosticResult r)
    {
        var glyph = new TextBlock
        {
            Text = r.StatusGlyph,
            FontSize = 18,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 0, 0),
        };
        var name = new TextBlock
        {
            Text = r.Name,
            Style = (Style)App.Current.Resources["CardTitleStyle"],
        };
        var detail = new TextBlock
        {
            Text = r.Detail,
            Style = (Style)App.Current.Resources["CaptionTextStyle"],
            TextWrapping = TextWrapping.Wrap,
        };
        var text = new StackPanel { Spacing = 2 };
        text.Children.Add(name);
        text.Children.Add(detail);

        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(glyph, 0);
        Grid.SetColumn(text, 1);
        grid.Children.Add(glyph);
        grid.Children.Add(text);

        var card = new Border
        {
            Style = (Style)App.Current.Resources["CardStyle"],
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 8),
            Child = grid,
        };
        return card;
    }

    private void ShowStatus(string message, bool error = false)
    {
        StatusText.Text = message;
        StatusText.Opacity = error ? 1 : 0.85;
        StatusBorder.Visibility = Visibility.Visible;
    }
}
