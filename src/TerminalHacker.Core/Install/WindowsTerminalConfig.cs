using System.Text.Json.Nodes;
using TerminalHacker.Core.Models;

namespace TerminalHacker.Core.Install;

/// <summary>Modifie settings.json de Windows Terminal (profils par défaut + jeu de couleurs).</summary>
public static class WindowsTerminalConfig
{
    public const string SchemePrefix = "TH - ";
    /// <summary>Nom du jeu de couleurs posé par la v1 et par l'installation manuelle d'origine.</summary>
    public const string LegacySchemeName = "Aurelia";

    static readonly string[] OurKeys =
    {
        "backgroundImage", "backgroundImageAlignment", "backgroundImageStretchMode", "backgroundImageOpacity",
        "colorScheme", "useAcrylic", "opacity", "font", "experimental.retroTerminalEffect",
    };

    public static IReadOnlyList<string> FindSettingsFiles(string localAppData)
    {
        var list = new List<string>();
        foreach (var p in new[] { "Microsoft.WindowsTerminal_8wekyb3d8bbwe", "Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe" })
        {
            var dir = Path.Combine(localAppData, "Packages", p, "LocalState");
            if (Directory.Exists(dir)) list.Add(Path.Combine(dir, "settings.json"));
        }
        var unpackaged = Path.Combine(localAppData, "Microsoft", "Windows Terminal", "settings.json");
        if (File.Exists(unpackaged)) list.Add(unpackaged);
        return list;
    }

    public static string SchemeName(Theme t) => SchemePrefix + t.Name;

    static bool IsOurScheme(JsonNode? n, bool includeLegacy)
    {
        var name = (n as JsonObject)?["name"]?.GetValue<string>();
        if (name == null) return false;
        return name.StartsWith(SchemePrefix, StringComparison.Ordinal) || (includeLegacy && name == LegacySchemeName);
    }

    /// <summary>Le profil par défaut porte déjà un de nos thèmes (v1, v2, ou installation manuelle d'origine).</summary>
    static bool LooksThemed(JsonObject defaults)
    {
        var cs = defaults["colorScheme"] is JsonValue v && v.TryGetValue(out string? s) ? s : null;
        return cs != null && (cs == LegacySchemeName || cs.StartsWith(SchemePrefix, StringComparison.Ordinal));
    }

    internal static JsonObject Defaults(JsonObject root)
    {
        var profiles = root["profiles"];
        if (profiles is not JsonObject pd)
        {
            pd = new JsonObject { ["defaults"] = new JsonObject() };
            if (profiles is JsonArray arr)
            {
                root.Remove("profiles");
                pd["list"] = arr;
            }
            root["profiles"] = pd;
        }
        return JsonFile.Obj(pd, "defaults");
    }

    static JsonArray Schemes(JsonObject root)
    {
        if (root["schemes"] is JsonArray a) return a;
        a = new JsonArray();
        root["schemes"] = a;
        return a;
    }

    static void RemoveSchemes(JsonArray schemes, bool includeLegacy)
    {
        for (int i = schemes.Count - 1; i >= 0; i--)
            if (IsOurScheme(schemes[i], includeLegacy)) schemes.RemoveAt(i);
    }

    static JsonObject SchemeNode(Theme t)
    {
        var o = new JsonObject { ["name"] = SchemeName(t) };
        foreach (var (key, _) in TerminalPalette.Entries) o[key] = t.Palette.Get(key);
        return o;
    }

    /// <summary>
    /// Applique le thème au fichier. <paramref name="saved"/> = entrée d'état de ce fichier : créée à la première
    /// application avec les réglages d'origine, réutilisée ensuite.
    /// </summary>
    public static void Apply(string path, Theme theme, string backgroundPath, JsonObject saved, string backupDir)
    {
        var root = JsonFile.ReadObject(path);
        var defaults = Defaults(root);
        var schemes = Schemes(root);

        if (saved["defaults"] == null)
        {
            // Première fois : on retient l'état d'origine pour pouvoir le restaurer.
            var original = (JsonObject)defaults.DeepClone();
            bool hadLegacy = schemes.Any(s => (s as JsonObject)?["name"]?.GetValue<string>() == LegacySchemeName);
            if (LooksThemed(original))
            {
                // Déjà habillé à la main avant l'app : l'« origine » est sans nos réglages.
                foreach (var k in OurKeys) original.Remove(k);
                hadLegacy = false;
            }
            saved["defaults"] = original;
            saved["hadScheme"] = hadLegacy;
            saved["existed"] = File.Exists(path);
            if (File.Exists(path))
            {
                Directory.CreateDirectory(backupDir);
                var tag = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(path)) ?? "") + "-" +
                          Path.GetFileName(Path.GetDirectoryName(path) ?? "wt");
                File.Copy(path, Path.Combine(backupDir, tag.Replace(' ', '_') + "-settings.json"), true);
            }
        }

        if (backgroundPath.Length > 0)
        {
            defaults["backgroundImage"] = backgroundPath;
            defaults["backgroundImageAlignment"] = "right";
            defaults["backgroundImageStretchMode"] = "uniform";
            defaults["backgroundImageOpacity"] = Math.Round(Math.Clamp(theme.Image.Opacity, 0, 1), 2);
        }
        else
        {
            defaults.Remove("backgroundImage");
            defaults.Remove("backgroundImageAlignment");
            defaults.Remove("backgroundImageStretchMode");
            defaults.Remove("backgroundImageOpacity");
        }
        defaults["colorScheme"] = SchemeName(theme);
        defaults["useAcrylic"] = true;
        defaults["opacity"] = Math.Clamp(theme.WindowOpacity, 0, 100);
        defaults["font"] = new JsonObject { ["face"] = "CaskaydiaCove NF" };
        defaults["experimental.retroTerminalEffect"] = false;

        bool keepLegacy = JsonFile.Flag(saved, "hadScheme");
        RemoveSchemes(schemes, includeLegacy: !keepLegacy);
        schemes.Add(SchemeNode(theme));

        JsonFile.Write(path, root);
    }

    /// <summary>Remet le fichier comme avant. <paramref name="saved"/> null : on retire juste nos réglages.</summary>
    public static bool Restore(string path, JsonObject? saved)
    {
        if (!File.Exists(path)) return false;
        var root = JsonFile.ReadObject(path);
        var defaults = Defaults(root);
        var schemes = Schemes(root);

        if (saved?["defaults"] is JsonObject orig)
        {
            ((JsonObject)root["profiles"]!)["defaults"] = orig.DeepClone();
            RemoveSchemes(schemes, includeLegacy: !JsonFile.Flag(saved, "hadScheme"));
        }
        else
        {
            if (!LooksThemed(defaults)) return false;
            foreach (var k in OurKeys) defaults.Remove(k);
            RemoveSchemes(schemes, includeLegacy: true);
        }
        JsonFile.Write(path, root);
        return true;
    }
}
