namespace TerminalHacker.Core.Install;

/// <summary>Tous les emplacements touchés par l'installation. En mode test, tout vit dans un dossier jetable.</summary>
public sealed class InstallPaths
{
    public required string StateDir { get; init; }
    public required string PromptConfigPath { get; init; }
    /// <summary>Ancien fichier de prompt de la v1 (purple-man.omp.json).</summary>
    public required string LegacyPromptConfigPath { get; init; }
    public required IReadOnlyList<(string Path, string Shell)> PowerShellProfiles { get; init; }
    public required Func<IReadOnlyList<string>> FindSettingsFiles { get; init; }
    /// <summary>Faux : pas de winget, de police, de registre (tests).</summary>
    public bool TouchSystem { get; init; } = true;

    public string StateFile => Path.Combine(StateDir, "state.json");
    public string CurrentDir => Path.Combine(StateDir, "current");
    public string BackupDir => Path.Combine(StateDir, "sauvegardes");
    /// <summary>Image de fond de la v1.</summary>
    public string LegacyBackgroundPath => Path.Combine(StateDir, "hacker.png");

    public static InstallPaths ForCurrentUser()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new InstallPaths
        {
            StateDir = Path.Combine(local, "TerminalHacker"),
            PromptConfigPath = Path.Combine(home, ".config", "oh-my-posh", "terminal-hacker.omp.json"),
            LegacyPromptConfigPath = Path.Combine(home, ".config", "oh-my-posh", "purple-man.omp.json"),
            PowerShellProfiles = new[]
            {
                (Path.Combine(docs, "WindowsPowerShell", "Microsoft.PowerShell_profile.ps1"), "powershell"),
                (Path.Combine(docs, "PowerShell", "Microsoft.PowerShell_profile.ps1"), "pwsh"),
            },
            FindSettingsFiles = () => WindowsTerminalConfig.FindSettingsFiles(local),
        };
    }

    public static InstallPaths ForTest(string dir) => new()
    {
        StateDir = Path.Combine(dir, "state"),
        PromptConfigPath = Path.Combine(dir, "terminal-hacker.omp.json"),
        LegacyPromptConfigPath = Path.Combine(dir, "theme.omp.json"),
        PowerShellProfiles = new[]
        {
            (Path.Combine(dir, "profile-ps5.ps1"), "powershell"),
            (Path.Combine(dir, "profile-ps7.ps1"), "pwsh"),
        },
        FindSettingsFiles = () => new[] { Path.Combine(dir, "settings.json") },
        TouchSystem = false,
    };
}
