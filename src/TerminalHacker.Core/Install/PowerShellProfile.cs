using System.Text;

namespace TerminalHacker.Core.Install;

/// <summary>Ajoute / retire le bloc qui lance Oh My Posh dans les profils PowerShell.</summary>
public static class PowerShellProfile
{
    public const string BlockStart = "# >>> terminal-hacker >>>";
    public const string BlockEnd = "# <<< terminal-hacker <<<";

    /// <summary>Retire notre bloc et les anciennes lignes posées à la main pour ce thème.</summary>
    public static string RemoveBlock(string text)
    {
        var result = new List<string>();
        bool skip = false;
        foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
        {
            var t = line.Trim();
            if (t == BlockStart) { skip = true; continue; }
            if (t == BlockEnd) { skip = false; continue; }
            if (skip) continue;
            if (t.Contains("oh-my-posh init") && (t.Contains("purple-man.omp.json") || t.Contains("terminal-hacker.omp.json"))) continue;
            result.Add(line);
        }
        while (result.Count > 0 && result[^1].Trim().Length == 0) result.RemoveAt(result.Count - 1);
        return string.Join("\r\n", result);
    }

    public static string Block(string shell, string configPath) =>
        BlockStart + "\r\n" +
        "if (Get-Command oh-my-posh -ErrorAction SilentlyContinue) {\r\n" +
        $"    oh-my-posh init {shell} --config \"{configPath}\" | Invoke-Expression\r\n" +
        "}\r\n" +
        BlockEnd + "\r\n";

    public static void Install(string path, string shell, string configPath)
    {
        var text = File.Exists(path) ? RemoveBlock(JsonFile.ReadText(path)) : "";
        var content = (text.Length > 0 ? text + "\r\n\r\n" : "") + Block(shell, configPath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(true));
    }

    /// <summary>Renvoie vrai si le fichier a été modifié.</summary>
    public static bool Uninstall(string path)
    {
        if (!File.Exists(path)) return false;
        var before = JsonFile.ReadText(path);
        var after = RemoveBlock(before);
        if (after == before.Replace("\r\n", "\n").Replace("\n", "\r\n").TrimEnd()) return false;
        if (after.Trim().Length == 0) File.Delete(path);
        else File.WriteAllText(path, after + "\r\n", new UTF8Encoding(true));
        return true;
    }
}
