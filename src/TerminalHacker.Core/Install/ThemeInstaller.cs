using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using TerminalHacker.Core.Imaging;
using TerminalHacker.Core.Models;
using TerminalHacker.Core.Prompt;

namespace TerminalHacker.Core.Install;

/// <summary>
/// Applique un thème au terminal, ou remet le terminal d'origine.
/// L'état (state.json) a le même format qu'en v1, pour pouvoir défaire une installation de la v1.
/// </summary>
public sealed class ThemeInstaller(InstallPaths paths, Action<string> log)
{
    readonly SystemSetup system = new(log);

    JsonObject LoadState()
    {
        var s = JsonFile.ReadObject(paths.StateFile);
        JsonFile.Obj(s, "settings");
        return s;
    }

    void SaveState(JsonObject s) => JsonFile.Write(paths.StateFile, s);

    /// <summary>Identifiant du thème actuellement appliqué (null si aucun).</summary>
    public string? CurrentThemeId()
    {
        var s = JsonFile.ReadObject(paths.StateFile);
        return s["currentTheme"] is JsonValue v && v.TryGetValue(out string? id) ? id : null;
    }

    /// <param name="image">Image originale du thème (null = pas d'image de fond).</param>
    public void Apply(Theme theme, byte[]? image)
    {
        log($"=== Application du thème « {theme.Name} » ===");
        var state = LoadState();

        if (paths.TouchSystem)
        {
            system.EnsureWindowsTerminal(paths);
            if (system.EnsurePromptTools()) state["ompInstalledByUs"] = true;
        }

        // Image de fond : nom unique pour que Windows Terminal recharge bien la nouvelle image.
        Directory.CreateDirectory(paths.CurrentDir);
        string bgPath = "";
        if (image != null)
        {
            var png = BackgroundProcessor.ProcessToPng(image, theme.Image);
            var hash = Convert.ToHexString(SHA256.HashData(png))[..10].ToLowerInvariant();
            bgPath = Path.Combine(paths.CurrentDir, $"bg-{hash}.png");
            File.WriteAllBytes(bgPath, png);
            log("Image de fond préparée.");
        }
        foreach (var old in Directory.GetFiles(paths.CurrentDir, "bg-*.png"))
            if (!old.Equals(bgPath, StringComparison.OrdinalIgnoreCase)) TryDelete(old);

        // Prompt Oh My Posh
        if (state["themeExisted"] == null) state["themeExisted"] = File.Exists(paths.LegacyPromptConfigPath);
        Directory.CreateDirectory(Path.GetDirectoryName(paths.PromptConfigPath)!);
        File.WriteAllText(paths.PromptConfigPath, PromptBuilder.Build(theme.Prompt), new UTF8Encoding(false));
        log("Prompt Oh My Posh généré.");

        // Windows Terminal
        var saved = JsonFile.Obj(state, "settings");
        foreach (var file in paths.FindSettingsFiles())
        {
            var entry = JsonFile.Obj(saved, file);
            WindowsTerminalConfig.Apply(file, theme, bgPath, entry, paths.BackupDir);
            log("Windows Terminal configuré : " + file);
        }

        if (paths.TouchSystem) system.EnsureExecutionPolicy(state);
        foreach (var (profile, shell) in paths.PowerShellProfiles)
        {
            PowerShellProfile.Install(profile, shell, paths.PromptConfigPath);
            log("Profil PowerShell à jour : " + profile);
        }

        TryDelete(paths.LegacyBackgroundPath); // image de la v1, remplacée par current\bg-*.png
        state["currentTheme"] = theme.Id;
        SaveState(state);
        log("");
        log("Terminé ! Le thème est appliqué. Ouvre un nouvel onglet PowerShell pour voir le nouveau prompt.");
    }

    public void Restore()
    {
        log("=== Retour au terminal d'origine ===");
        var state = LoadState();
        var saved = JsonFile.Obj(state, "settings");
        var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (file, entry) in saved.ToList())
        {
            if (WindowsTerminalConfig.Restore(file, entry as JsonObject)) log("Windows Terminal remis comme avant : " + file);
            done.Add(file);
        }
        foreach (var file in paths.FindSettingsFiles())
            if (!done.Contains(file) && WindowsTerminalConfig.Restore(file, null)) log("Windows Terminal remis comme avant : " + file);

        foreach (var (profile, _) in paths.PowerShellProfiles)
            if (PowerShellProfile.Uninstall(profile)) log("Profil PowerShell nettoyé : " + profile);

        if (paths.TouchSystem) system.RestoreExecutionPolicy(state);

        TryDelete(paths.PromptConfigPath);
        if (state["themeExisted"] is JsonValue te && te.TryGetValue(out bool existed) && !existed)
            TryDelete(paths.LegacyPromptConfigPath);

        if (paths.TouchSystem && JsonFile.Flag(state, "ompInstalledByUs")) system.UninstallOhMyPosh();

        if (Directory.Exists(paths.CurrentDir))
            foreach (var f in Directory.GetFiles(paths.CurrentDir)) TryDelete(f);
        TryDelete(paths.LegacyBackgroundPath);
        TryDelete(paths.StateFile);
        log("");
        log("Terminé ! Windows Terminal est revenu à son apparence d'avant.");
        log("(La police CaskaydiaCove reste installée : elle ne gêne rien.)");
    }

    static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { /* fichier utilisé : tant pis */ }
    }
}
