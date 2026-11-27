using System.Text.Json.Nodes;
using TerminalHacker.Core.Install;
using TerminalHacker.Core.Themes;

namespace TerminalHacker.Tests;

public sealed class InstallerTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "th-tests-" + Guid.NewGuid().ToString("N"));
    readonly InstallPaths paths;
    readonly List<string> logs = new();
    readonly ThemeStore store = new(Path.Combine(Path.GetTempPath(), "th-tests-store-" + Guid.NewGuid().ToString("N")));

    const string ProfileContent = "Set-Alias ll Get-ChildItem   # mon alias à moi\r\n";

    public InstallerTests()
    {
        Directory.CreateDirectory(dir);
        paths = InstallPaths.ForTest(dir);
        File.Copy(Fixture("settings-original.json"), Settings);
        File.WriteAllText(paths.PowerShellProfiles[0].Path, ProfileContent, new System.Text.UTF8Encoding(true));
    }

    public void Dispose()
    {
        try { Directory.Delete(dir, true); } catch { }
        try { Directory.Delete(store.UserThemesDir, true); } catch { }
    }

    static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);
    string Settings => Path.Combine(dir, "settings.json");
    ThemeInstaller Installer() => new(paths, logs.Add);
    static JsonNode Parse(string path) => JsonNode.Parse(File.ReadAllText(path))!;

    void AssertBackToOriginal()
    {
        Assert.True(JsonNode.DeepEquals(Parse(Fixture("settings-original.json")), Parse(Settings)),
            "settings.json n'est pas revenu à l'original :\n" + File.ReadAllText(Settings));
        Assert.Equal(ProfileContent.Trim(), File.ReadAllText(paths.PowerShellProfiles[0].Path).Trim());
        Assert.False(File.Exists(paths.PowerShellProfiles[1].Path));
        Assert.False(File.Exists(paths.PromptConfigPath));
        Assert.False(File.Exists(paths.StateFile));
    }

    [Fact]
    public void Appliquer_deux_themes_puis_restaurer_revient_a_l_original()
    {
        var a = store.Find("hacker-violet")!;
        var b = store.Find("matrix-vert")!;
        var inst = Installer();

        inst.Apply(a, store.GetImage(a));
        var defaults = Parse(Settings)["profiles"]!["defaults"]!;
        Assert.Equal("TH - Hacker violet", defaults["colorScheme"]!.GetValue<string>());
        Assert.True(File.Exists(defaults["backgroundImage"]!.GetValue<string>()));
        Assert.Equal("hacker-violet", inst.CurrentThemeId());

        inst.Apply(b, store.GetImage(b));
        var root = Parse(Settings);
        var schemes = root["schemes"]!.AsArray().Select(s => s!["name"]!.GetValue<string>()).ToList();
        Assert.Equal(new[] { "TH - Matrix vert" }, schemes);
        Assert.Single(Directory.GetFiles(paths.CurrentDir, "bg-*.png"));
        var profile = File.ReadAllText(paths.PowerShellProfiles[0].Path);
        Assert.Equal(1, profile.Split(PowerShellProfile.BlockStart).Length - 1);
        Assert.Contains("mon alias à moi", profile);

        inst.Restore();
        AssertBackToOriginal();
    }

    [Fact]
    public void Theme_sans_image_retire_l_image_de_fond()
    {
        var t = store.Find("rouge-sombre")!.Clone();
        t.Image.File = null;
        Installer().Apply(t, null);
        var defaults = Parse(Settings)["profiles"]!["defaults"]!.AsObject();
        Assert.False(defaults.ContainsKey("backgroundImage"));
        Assert.Equal("TH - Rouge sombre", defaults["colorScheme"]!.GetValue<string>());
    }

    [Fact]
    public void Restaure_une_installation_faite_par_la_v1()
    {
        // État tel que la v1 l'écrivait, et settings.json tel que la v1 le laissait.
        var original = Parse(Fixture("settings-original.json")).AsObject();
        var v1State = new JsonObject
        {
            ["settings"] = new JsonObject
            {
                [Settings] = new JsonObject
                {
                    ["defaults"] = original["profiles"]!["defaults"]!.DeepClone(),
                    ["hadScheme"] = false,
                    ["existed"] = true,
                },
            },
            ["themeExisted"] = false,
        };
        Directory.CreateDirectory(paths.StateDir);
        File.WriteAllText(paths.StateFile, v1State.ToJsonString());

        var themed = original.DeepClone().AsObject();
        themed["profiles"]!["defaults"] = new JsonObject
        {
            ["backgroundImage"] = paths.LegacyBackgroundPath,
            ["colorScheme"] = "Aurelia",
            ["opacity"] = 85,
        };
        themed["schemes"] = new JsonArray(new JsonObject { ["name"] = "Aurelia", ["background"] = "#1A1A1A" });
        File.WriteAllText(Settings, themed.ToJsonString());
        File.WriteAllText(paths.LegacyBackgroundPath, "png");
        File.WriteAllText(paths.LegacyPromptConfigPath, "{}");
        File.AppendAllText(paths.PowerShellProfiles[0].Path,
            "\r\n" + PowerShellProfile.Block("powershell", paths.LegacyPromptConfigPath));

        Installer().Restore();

        AssertBackToOriginal();
        Assert.False(File.Exists(paths.LegacyBackgroundPath));
        Assert.False(File.Exists(paths.LegacyPromptConfigPath));
    }

    [Fact]
    public void Installation_manuelle_d_origine_est_reconnue()
    {
        // Thème posé à la main avant l'app (Aurelia + ligne oh-my-posh brute), sans state.json.
        var manual = Parse(Fixture("settings-original.json")).AsObject();
        var d = manual["profiles"]!["defaults"]!.AsObject();
        d["backgroundImage"] = "C:\\x\\hacker-fondu-3.png";
        d["colorScheme"] = "Aurelia";
        d["useAcrylic"] = true;
        d["font"] = new JsonObject { ["face"] = "CaskaydiaCove NF" };
        manual["schemes"] = new JsonArray(new JsonObject { ["name"] = "Aurelia" });
        File.WriteAllText(Settings, manual.ToJsonString());
        File.AppendAllText(paths.PowerShellProfiles[0].Path,
            "oh-my-posh init powershell --config \"$env:USERPROFILE\\.config\\oh-my-posh\\purple-man.omp.json\" | Invoke-Expression\r\n");

        var inst = Installer();
        var t = store.Find("bleu-ocean")!;
        inst.Apply(t, store.GetImage(t));
        var schemes = Parse(Settings)["schemes"]!.AsArray().Select(s => s!["name"]!.GetValue<string>()).ToList();
        Assert.Equal(new[] { "TH - Bleu océan" }, schemes);

        inst.Restore();
        AssertBackToOriginal();
    }

    [Fact]
    public void Lit_un_settings_avec_commentaires_et_virgules_finales()
    {
        File.WriteAllText(Settings, """
            // commentaire
            {
                "profiles": [ { "name": "cmd", }, ], /* bloc */
                "schemes": [],
            }
            """);
        var t = store.Find("cyberpunk-neon")!;
        Installer().Apply(t, null);
        var root = Parse(Settings);
        Assert.Equal("cmd", root["profiles"]!["list"]![0]!["name"]!.GetValue<string>());
        Assert.Equal("TH - Cyberpunk néon", root["profiles"]!["defaults"]!["colorScheme"]!.GetValue<string>());
    }
}
