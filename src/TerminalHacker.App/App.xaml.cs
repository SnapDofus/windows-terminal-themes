using System.Windows;
using TerminalHacker.Core.Install;
using TerminalHacker.Core.Themes;

namespace TerminalHacker.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Length == 2 && e.Args[0] == "--show")
        {
            new MainWindow(e.Args[1]).Show();
            return;
        }
        if (e.Args.Length > 0)
        {
            Shutdown(RunCommandLine(e.Args));
            return;
        }
        new MainWindow().Show();
    }

    /// <summary>
    /// Mode sans fenêtre :
    ///   TerminalHacker.exe --list
    ///   TerminalHacker.exe --apply &lt;id&gt; [--test &lt;dossier&gt;]
    ///   TerminalHacker.exe --restore [--test &lt;dossier&gt;]
    /// Le journal est écrit dans &lt;dossier ou %TEMP%&gt;\terminal-hacker.log.
    /// </summary>
    static int RunCommandLine(string[] args)
    {
        string? testDir = null;
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--test") testDir = args[i + 1];
        var logFile = Path.Combine(testDir ?? Path.GetTempPath(), "terminal-hacker.log");
        void Log(string m) => File.AppendAllText(logFile, m + Environment.NewLine);
        try
        {
            var store = new ThemeStore();
            var paths = testDir != null ? InstallPaths.ForTest(testDir) : InstallPaths.ForCurrentUser();
            var installer = new ThemeInstaller(paths, Log);
            switch (args[0])
            {
                case "--list":
                    foreach (var t in store.AllThemes()) Log($"{t.Id}\t{t.Name}{(t.BuiltIn ? "" : " (perso)")}");
                    return 0;
                case "--apply" when args.Length > 1:
                    var theme = store.Find(args[1]) ?? throw new ArgumentException($"Thème inconnu : {args[1]}");
                    installer.Apply(theme, store.GetImage(theme));
                    return 0;
                case "--restore":
                    installer.Restore();
                    return 0;
                default:
                    Log("Usage : --list | --apply <id> | --restore  [--test <dossier>]");
                    return 2;
            }
        }
        catch (Exception ex)
        {
            Log("ERREUR : " + ex);
            return 1;
        }
    }
}
