using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace TerminalHacker.Core.Install;

/// <summary>Dépendances (winget, Oh My Posh, police, Windows Terminal) et politique d'exécution PowerShell.</summary>
internal sealed class SystemSetup(Action<string> log)
{
    const string PolicyKey = @"Software\Microsoft\PowerShell\1\ShellIds\Microsoft.PowerShell";
    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    public int Run(string exe, string args)
    {
        log($"> {Path.GetFileName(exe)} {args}");
        try
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            using var p = Process.Start(psi)!;
            p.ErrorDataReceived += (_, _) => { };
            p.BeginErrorReadLine();
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            foreach (var line in output.Split('\n'))
            {
                var t = Regex.Replace(line, @"\x1b\[[0-9;?]*[A-Za-z]", "").Trim();
                if (t.Length > 3 && !t.StartsWith('-') && !t.Contains('█') && !t.Contains('▒')) log("  " + t);
            }
            return p.ExitCode;
        }
        catch (Exception ex)
        {
            log("  Échec : " + ex.Message);
            return -1;
        }
    }

    public static string? FindWinget()
    {
        var p = Path.Combine(Local, "Microsoft", "WindowsApps", "winget.exe");
        return File.Exists(p) ? p : null;
    }

    public static string? FindOhMyPosh()
    {
        string[] candidates =
        {
            Path.Combine(Local, "Microsoft", "WindowsApps", "oh-my-posh.exe"),
            Path.Combine(Local, "Programs", "oh-my-posh", "bin", "oh-my-posh.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "oh-my-posh", "bin", "oh-my-posh.exe"),
        };
        foreach (var c in candidates) if (File.Exists(c)) return c;
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            try { var f = Path.Combine(dir.Trim(), "oh-my-posh.exe"); if (File.Exists(f)) return f; } catch { }
        }
        return null;
    }

    public static bool NerdFontInstalled()
    {
        string[] dirs =
        {
            Path.Combine(Local, "Microsoft", "Windows", "Fonts"),
            Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
        };
        return dirs.Any(d => Directory.Exists(d) && Directory.GetFiles(d, "CaskaydiaCove*").Length > 0);
    }

    public void EnsureWindowsTerminal(InstallPaths paths)
    {
        if (paths.FindSettingsFiles().Count > 0) return;
        log("Windows Terminal n'est pas installé : installation…");
        var winget = FindWinget() ?? throw new InvalidOperationException(
            "Windows Terminal est absent et winget n'est pas disponible. Installe « Terminal » depuis le Microsoft Store puis relance l'application.");
        Run(winget, "install --id Microsoft.WindowsTerminal -e -s winget --accept-package-agreements --accept-source-agreements --silent");
        log("Premier lancement de Windows Terminal pour créer sa configuration…");
        try { Process.Start(new ProcessStartInfo("wt.exe") { UseShellExecute = true }); } catch { }
        for (int i = 0; i < 40; i++)
        {
            Thread.Sleep(500);
            var files = paths.FindSettingsFiles();
            if (files.Count > 0 && File.Exists(files[0])) return;
        }
        if (paths.FindSettingsFiles().Count == 0)
            throw new InvalidOperationException("Configuration de Windows Terminal introuvable. Ouvre Terminal une fois puis relance l'application.");
    }

    /// <summary>Installe Oh My Posh et la police si besoin. Renvoie vrai si Oh My Posh a été installé ici.</summary>
    public bool EnsurePromptTools()
    {
        bool installed = false;
        var omp = FindOhMyPosh();
        if (omp == null)
        {
            log("Installation d'Oh My Posh…");
            var winget = FindWinget() ?? throw new InvalidOperationException(
                "winget est introuvable : installe « App Installer » depuis le Microsoft Store puis relance.");
            Run(winget, "install --id JanDeDobbeleer.OhMyPosh -e -s winget --accept-package-agreements --accept-source-agreements --silent");
            omp = FindOhMyPosh() ?? throw new InvalidOperationException("Oh My Posh n'a pas pu être installé (connexion Internet ?).");
            installed = true;
        }
        else log("Oh My Posh déjà présent.");

        if (!NerdFontInstalled())
        {
            log("Installation de la police CaskaydiaCove Nerd Font…");
            Run(omp, "font install CascadiaCode");
            if (!NerdFontInstalled()) log("  Attention : la police ne semble pas installée, les icônes du prompt risquent de mal s'afficher.");
        }
        else log("Police CaskaydiaCove Nerd Font déjà présente.");
        return installed;
    }

    public void UninstallOhMyPosh()
    {
        var winget = FindWinget();
        if (winget == null) return;
        log("Désinstallation d'Oh My Posh…");
        Run(winget, "uninstall --id JanDeDobbeleer.OhMyPosh -e --silent");
    }

    static bool Permissive(string? v) => v is "RemoteSigned" or "Unrestricted" or "Bypass";

    public void EnsureExecutionPolicy(JsonObject state)
    {
        string? user, machine;
        using (var k = Registry.CurrentUser.OpenSubKey(PolicyKey)) user = k?.GetValue("ExecutionPolicy") as string;
        using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\PowerShell\1\ShellIds\Microsoft.PowerShell"))
            machine = k?.GetValue("ExecutionPolicy") as string;
        bool userUndefined = user is null or "Undefined";
        if (Permissive(user) || (userUndefined && Permissive(machine))) return;
        if (state["policyChanged"] == null)
        {
            state["policyChanged"] = true;
            state["policyBefore"] = user;
        }
        using (var k = Registry.CurrentUser.CreateSubKey(PolicyKey)) k.SetValue("ExecutionPolicy", "RemoteSigned");
        log("PowerShell autorisé à lancer le profil (politique RemoteSigned pour ton utilisateur).");
    }

    public void RestoreExecutionPolicy(JsonObject state)
    {
        if (!JsonFile.Flag(state, "policyChanged")) return;
        var before = state["policyBefore"] is JsonValue v && v.TryGetValue(out string? s) ? s : null;
        using (var k = Registry.CurrentUser.CreateSubKey(PolicyKey))
        {
            if (before != null) k.SetValue("ExecutionPolicy", before);
            else k.DeleteValue("ExecutionPolicy", false);
        }
        log("Politique d'exécution PowerShell remise comme avant.");
    }
}
