using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TerminalHacker.Core.Imaging;
using TerminalHacker.Core.Prompt;
using TerminalHacker.Core.Themes;

namespace TerminalHacker.Tests;

public sealed class ThemeTests : IDisposable
{
    readonly ThemeStore store = new(Path.Combine(Path.GetTempPath(), "th-store-" + Guid.NewGuid().ToString("N")));

    public void Dispose()
    {
        try { Directory.Delete(store.UserThemesDir, true); } catch { }
    }

    [Fact]
    public void Les_six_themes_integres_ont_une_image()
    {
        var themes = store.BuiltInThemes();
        Assert.Equal(new[] { "hacker-violet", "bleu-ocean", "cyberpunk-neon", "joker-electrique", "matrix-vert", "rouge-sombre" },
            themes.Select(t => t.Id));
        foreach (var t in themes)
        {
            Assert.True(t.BuiltIn);
            Assert.NotNull(store.GetImage(t));
        }
    }

    [Fact]
    public void Le_detourage_reproduit_l_image_faite_avec_python()
    {
        var theme = store.Find("hacker-violet")!;
        var result = BackgroundProcessor.Process(store.GetImage(theme)!, theme.Image);
        var reference = BackgroundProcessor.Decode(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "hacker-fondu-reference.png")));
        Assert.Equal(reference.PixelWidth, result.PixelWidth);
        Assert.Equal(reference.PixelHeight, result.PixelHeight);

        static byte[] Pixels(BitmapSource b)
        {
            var c = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0);
            var px = new byte[c.PixelWidth * c.PixelHeight * 4];
            c.CopyPixels(px, c.PixelWidth * 4, 0);
            return px;
        }
        var a = Pixels(result);
        var r = Pixels(reference);
        double diff = 0;
        for (int i = 3; i < a.Length; i += 4) diff += Math.Abs(a[i] - r[i]);
        Assert.True(diff / (a.Length / 4) < 2.0, $"Écart moyen d'opacité trop grand : {diff / (a.Length / 4):F2}");
    }

    [Fact]
    public void Le_prompt_genere_est_un_json_valide_aux_bonnes_couleurs()
    {
        var theme = store.Find("rouge-sombre")!;
        var json = PromptBuilder.Build(theme.Prompt);
        var node = JsonNode.Parse(json)!;
        Assert.Equal(3, node["blocks"]!.AsArray().Count);
        Assert.Contains(theme.Prompt.Segment1, json);
        Assert.DoesNotContain("%", json.Replace("%\"", ""));
    }

    [Fact]
    public void Oh_my_posh_accepte_le_prompt_genere()
    {
        var omp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "oh-my-posh.exe");
        if (!File.Exists(omp)) return; // pas installé sur cette machine
        foreach (var theme in store.BuiltInThemes())
        {
            var file = Path.Combine(store.UserThemesDir, theme.Id + ".omp.json");
            Directory.CreateDirectory(store.UserThemesDir);
            File.WriteAllText(file, PromptBuilder.Build(theme.Prompt));
            var psi = new ProcessStartInfo(omp, $"print primary --config \"{file}\" --shell pwsh --plain")
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8,
            };
            using var p = Process.Start(psi)!;
            var output = p.StandardOutput.ReadToEnd();
            var err = p.StandardError.ReadToEnd();
            p.WaitForExit();
            Assert.True(p.ExitCode == 0, theme.Id + " : " + err);
            Assert.Contains("╭[", output);
            Assert.Contains("╰[", output);
        }
    }

    [Fact]
    public void Copie_export_et_import_d_un_theme()
    {
        var source = store.Find("joker-electrique")!;
        var copy = store.SaveAsNew(source, source.Name);
        Assert.Equal("Joker électrique (copie)", copy.Name);
        Assert.Equal("joker-electrique-copie", copy.Id);
        Assert.False(copy.BuiltIn);
        Assert.Equal(store.GetImage(source), store.GetImage(copy));

        copy.Palette.Background = "#123456";
        store.Save(copy);
        Assert.Equal("#123456", store.Find(copy.Id)!.Palette.Background);

        var zip = Path.Combine(store.UserThemesDir, "export" + ThemeStore.ExportExtension);
        store.Export(copy, zip);
        var imported = store.Import(zip);
        Assert.Equal("Joker électrique (copie) (copie)", imported.Name);
        Assert.Equal("#123456", imported.Palette.Background);
        Assert.Equal(store.GetImage(copy), store.GetImage(imported));

        store.Delete(copy);
        Assert.Null(store.Find(copy.Id));
        Assert.Throws<InvalidOperationException>(() => store.Delete(source));
    }
}
