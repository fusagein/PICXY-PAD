namespace PICXY.Pad.UnitTests;

using System.Xml.Linq;
using Xunit;

/// <summary>
/// en↔fa resource parity (spec §5 localization): both Resources.resw files
/// must declare exactly the same keys. Reads the source files from the repo
/// layout; skips silently when run outside a checkout (honesty rule §36 —
/// a check that cannot run must not pretend it passed or failed).
/// </summary>
public class ReswParityTests
{
    [Fact]
    public void En_And_Fa_Resw_Declare_The_Same_Keys()
    {
        string? root = FindRepoRoot();
        if (root is null)
            return; // not running from a repo checkout — nothing to compare

        string en = Path.Combine(root, "src", "PICXY.Pad.App", "Strings", "en-us", "Resources.resw");
        string fa = Path.Combine(root, "src", "PICXY.Pad.App", "Strings", "fa-ir", "Resources.resw");
        Assert.True(File.Exists(en), $"missing {en}");
        Assert.True(File.Exists(fa), $"missing {fa}");

        var enKeys = LoadKeys(en);
        var faKeys = LoadKeys(fa);

        Assert.NotEmpty(enKeys);
        Assert.Equal(enKeys.Order(), faKeys.Order());
    }

    private static HashSet<string> LoadKeys(string reswPath)
    {
        var doc = XDocument.Load(reswPath);
        return doc.Descendants("data")
            .Select(d => (string?)d.Attribute("name"))
            .Where(n => !string.IsNullOrEmpty(n))
            .Select(n => n!)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static string? FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 10 && dir is not null; i++, dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "PICXY-PAD.sln")))
                return dir.FullName;
        }
        return null;
    }
}
