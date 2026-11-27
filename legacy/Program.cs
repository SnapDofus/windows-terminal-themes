// Terminal Hacker : installe / désinstalle le thème "hacker violet" de Windows Terminal.
// Compilé avec csc.exe (.NET Framework 4, C# 5).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TerminalHacker
{
    // ------------------------------------------------------------------ JSON
    static class Json
    {
        public static object Parse(string s)
        {
            var js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            js.RecursionLimit = 1000;
            string cleaned = Clean(s.TrimStart('﻿'));
            if (cleaned.Trim().Length == 0) return new Dictionary<string, object>();
            return js.DeserializeObject(cleaned);
        }

        // Enlève les commentaires // et /* */ et les virgules finales (format JSONC de Windows Terminal).
        static string Clean(string s)
        {
            var sb = new StringBuilder();
            bool inStr = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (inStr)
                {
                    sb.Append(c);
                    if (c == '\\' && i + 1 < s.Length) { sb.Append(s[++i]); }
                    else if (c == '"') inStr = false;
                    continue;
                }
                if (c == '"') { inStr = true; sb.Append(c); continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/')
                {
                    while (i < s.Length && s[i] != '\n') i++;
                    sb.Append('\n');
                    continue;
                }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < s.Length && !(s[i] == '*' && s[i + 1] == '/')) i++;
                    i++;
                    continue;
                }
                if (c == ',')
                {
                    int j = i + 1;
                    while (j < s.Length && char.IsWhiteSpace(s[j])) j++;
                    if (j < s.Length && (s[j] == '}' || s[j] == ']')) continue;
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        public static string Write(object o)
        {
            var sb = new StringBuilder();
            W(sb, o, 0);
            sb.Append('\n');
            return sb.ToString();
        }

        static string Ind(int n) { return new string(' ', n * 4); }

        static void W(StringBuilder sb, object o, int ind)
        {
            if (o == null) { sb.Append("null"); return; }
            var d = o as IDictionary<string, object>;
            if (d != null)
            {
                if (d.Count == 0) { sb.Append("{}"); return; }
                sb.Append("{\n");
                int k = 0;
                foreach (var kv in d)
                {
                    sb.Append(Ind(ind + 1));
                    Str(sb, kv.Key);
                    sb.Append(": ");
                    W(sb, kv.Value, ind + 1);
                    if (++k < d.Count) sb.Append(',');
                    sb.Append('\n');
                }
                sb.Append(Ind(ind)).Append('}');
                return;
            }
            if (o is string) { Str(sb, (string)o); return; }
            if (o is bool) { sb.Append((bool)o ? "true" : "false"); return; }
            var l = o as IList;
            if (l != null)
            {
                if (l.Count == 0) { sb.Append("[]"); return; }
                sb.Append("[\n");
                for (int i = 0; i < l.Count; i++)
                {
                    sb.Append(Ind(ind + 1));
                    W(sb, l[i], ind + 1);
                    if (i < l.Count - 1) sb.Append(',');
                    sb.Append('\n');
                }
                sb.Append(Ind(ind)).Append(']');
                return;
            }
            var f = o as IFormattable;
            if (f != null) { sb.Append(f.ToString(null, CultureInfo.InvariantCulture)); return; }
            Str(sb, o.ToString());
        }

        static void Str(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        public static object Clone(object o) { return Parse(Write(o)); }
    }

    // ------------------------------------------------------------ Installeur
    class Installer
    {
        const string SchemeName = "Aurelia";
        const string BlockStart = "# >>> terminal-hacker >>>";
        const string BlockEnd = "# <<< terminal-hacker <<<";
        static readonly string[] OurKeys = {
            "backgroundImage", "backgroundImageAlignment", "backgroundImageStretchMode",
            "backgroundImageOpacity", "colorScheme", "useAcrylic", "opacity", "font",
            "experimental.retroTerminalEffect"
        };

        readonly Action<string> log;
        readonly bool test;
        readonly string testDir;

        string StateDir, StateFile, BgPath, ThemePath;
        List<string> SettingsPaths = new List<string>();
        List<KeyValuePair<string, string>> ProfilePaths = new List<KeyValuePair<string, string>>(); // chemin, shell

        public Installer(Action<string> log, string testDir)
        {
            this.log = log;
            this.testDir = testDir;
            test = testDir != null;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (test)
            {
                StateDir = Path.Combine(testDir, "state");
                ThemePath = Path.Combine(testDir, "theme.omp.json");
                ProfilePaths.Add(new KeyValuePair<string, string>(Path.Combine(testDir, "profile-ps5.ps1"), "powershell"));
                ProfilePaths.Add(new KeyValuePair<string, string>(Path.Combine(testDir, "profile-ps7.ps1"), "pwsh"));
            }
            else
            {
                StateDir = Path.Combine(local, "TerminalHacker");
                ThemePath = Path.Combine(home, ".config", "oh-my-posh", "purple-man.omp.json");
                ProfilePaths.Add(new KeyValuePair<string, string>(Path.Combine(docs, "WindowsPowerShell", "Microsoft.PowerShell_profile.ps1"), "powershell"));
                ProfilePaths.Add(new KeyValuePair<string, string>(Path.Combine(docs, "PowerShell", "Microsoft.PowerShell_profile.ps1"), "pwsh"));
            }
            StateFile = Path.Combine(StateDir, "state.json");
            BgPath = Path.Combine(StateDir, "hacker.png");
        }

        void FindSettings()
        {
            SettingsPaths.Clear();
            if (test) { SettingsPaths.Add(Path.Combine(testDir, "settings.json")); return; }
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] packages = { "Microsoft.WindowsTerminal_8wekyb3d8bbwe", "Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe" };
            foreach (var p in packages)
            {
                string dir = Path.Combine(local, "Packages", p, "LocalState");
                if (Directory.Exists(dir)) SettingsPaths.Add(Path.Combine(dir, "settings.json"));
            }
            string unpackaged = Path.Combine(local, "Microsoft", "Windows Terminal", "settings.json");
            if (File.Exists(unpackaged)) SettingsPaths.Add(unpackaged);
        }

        // ----------------------------------------------------------- état
        Dictionary<string, object> LoadState()
        {
            if (File.Exists(StateFile))
            {
                var o = Json.Parse(File.ReadAllText(StateFile)) as Dictionary<string, object>;
                if (o != null) return o;
            }
            var s = new Dictionary<string, object>();
            s["settings"] = new Dictionary<string, object>();
            return s;
        }

        void SaveState(Dictionary<string, object> s)
        {
            Directory.CreateDirectory(StateDir);
            File.WriteAllText(StateFile, Json.Write(s), new UTF8Encoding(false));
        }

        static Dictionary<string, object> Dict(Dictionary<string, object> parent, string key)
        {
            object v;
            var d = parent.TryGetValue(key, out v) ? v as Dictionary<string, object> : null;
            if (d == null) { d = new Dictionary<string, object>(); parent[key] = d; }
            return d;
        }

        static bool Flag(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) && v is bool && (bool)v;
        }

        // ----------------------------------------------------------- outils
        static byte[] Resource(string name)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var m = new MemoryStream())
            {
                s.CopyTo(m);
                return m.ToArray();
            }
        }

        int Run(string exe, string args)
        {
            log("> " + Path.GetFileName(exe) + " " + args);
            try
            {
                var psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                using (var p = Process.Start(psi))
                {
                    p.ErrorDataReceived += (s, e) => { };
                    p.BeginErrorReadLine();
                    string outp = p.StandardOutput.ReadToEnd();
                    p.WaitForExit();
                    foreach (var line in outp.Split('\n'))
                    {
                        string t = StripAnsi(line).Trim();
                        if (t.Length > 3 && !t.StartsWith("-") && !t.Contains("█") && !t.Contains("▒")) log("  " + t);
                    }
                    return p.ExitCode;
                }
            }
            catch (Exception ex)
            {
                log("  Échec : " + ex.Message);
                return -1;
            }
        }

        static string StripAnsi(string s)
        {
            return System.Text.RegularExpressions.Regex.Replace(s, @"\x1b\[[0-9;?]*[A-Za-z]", "");
        }

        static string FindWinget()
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "winget.exe");
            return File.Exists(p) ? p : null;
        }

        static string FindOhMyPosh()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] candidates = {
                Path.Combine(local, "Microsoft", "WindowsApps", "oh-my-posh.exe"),
                Path.Combine(local, "Programs", "oh-my-posh", "bin", "oh-my-posh.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "oh-my-posh", "bin", "oh-my-posh.exe")
            };
            foreach (var c in candidates) if (File.Exists(c)) return c;
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var dir in path.Split(';'))
            {
                try { string f = Path.Combine(dir.Trim(), "oh-my-posh.exe"); if (File.Exists(f)) return f; } catch { }
            }
            return null;
        }

        static bool NerdFontInstalled()
        {
            string[] dirs = {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts"),
                Environment.GetFolderPath(Environment.SpecialFolder.Fonts)
            };
            foreach (var d in dirs)
            {
                if (Directory.Exists(d) && Directory.GetFiles(d, "CaskaydiaCove*").Length > 0) return true;
            }
            return false;
        }

        static string ReadText(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            try
            {
                string s = new UTF8Encoding(false, true).GetString(b);
                return s.TrimStart('﻿');
            }
            catch (DecoderFallbackException)
            {
                return Encoding.Default.GetString(b);
            }
        }

        // --------------------------------------------------- Windows Terminal
        static Dictionary<string, object> Scheme()
        {
            var s = new Dictionary<string, object>();
            s["name"] = SchemeName;
            s["background"] = "#1A1A1A";
            s["black"] = "#000000";
            s["blue"] = "#579BD5";
            s["brightBlack"] = "#797979";
            s["brightBlue"] = "#9CDCFE";
            s["brightCyan"] = "#2BC4E2";
            s["brightGreen"] = "#1AD69C";
            s["brightPurple"] = "#975EAB";
            s["brightRed"] = "#EB2A88";
            s["brightWhite"] = "#EAEAEA";
            s["brightYellow"] = "#E9AD95";
            s["cursorColor"] = "#EA549F";
            s["cyan"] = "#00B6D6";
            s["foreground"] = "#EA549F";
            s["green"] = "#4EC9B0";
            s["purple"] = "#714896";
            s["red"] = "#E92888";
            s["selectionBackground"] = "#714896";
            s["white"] = "#EAEAEA";
            s["yellow"] = "#CE9178";
            return s;
        }

        static Dictionary<string, object> GetDefaults(Dictionary<string, object> root)
        {
            object p;
            root.TryGetValue("profiles", out p);
            var pd = p as Dictionary<string, object>;
            if (pd == null)
            {
                pd = new Dictionary<string, object>();
                pd["defaults"] = new Dictionary<string, object>();
                if (p is IList) pd["list"] = p;
                root["profiles"] = pd;
            }
            return Dict(pd, "defaults");
        }

        static List<object> GetSchemes(Dictionary<string, object> root)
        {
            object s;
            var list = new List<object>();
            if (root.TryGetValue("schemes", out s) && s is IList) foreach (var x in (IList)s) list.Add(x);
            return list;
        }

        static bool IsOurScheme(object o)
        {
            var d = o as Dictionary<string, object>;
            object n;
            return d != null && d.TryGetValue("name", out n) && (n as string) == SchemeName;
        }

        static void WriteSettings(string path, Dictionary<string, object> root)
        {
            File.WriteAllText(path, Json.Write(root), new UTF8Encoding(false));
        }

        void EnsureWindowsTerminal()
        {
            FindSettings();
            if (SettingsPaths.Count > 0 || test) return;
            log("Windows Terminal n'est pas installé : installation…");
            string winget = FindWinget();
            if (winget == null) throw new Exception("Windows Terminal est absent et winget n'est pas disponible. Installe « Terminal » depuis le Microsoft Store puis relance ce programme.");
            Run(winget, "install --id Microsoft.WindowsTerminal -e -s winget --accept-package-agreements --accept-source-agreements --silent");
            log("Premier lancement de Windows Terminal pour créer sa configuration…");
            try { Process.Start("wt.exe"); } catch { }
            for (int i = 0; i < 40; i++)
            {
                Thread.Sleep(500);
                FindSettings();
                if (SettingsPaths.Count > 0 && File.Exists(SettingsPaths[0])) break;
            }
            if (SettingsPaths.Count == 0) throw new Exception("Impossible de trouver la configuration de Windows Terminal. Ouvre Terminal une fois puis relance ce programme.");
        }

        void InstallSettings(string path, Dictionary<string, object> state)
        {
            var root = File.Exists(path) ? Json.Parse(ReadText(path)) as Dictionary<string, object> : null;
            if (root == null) root = new Dictionary<string, object>();
            var defaults = GetDefaults(root);
            var schemes = GetSchemes(root);

            var saved = Dict(state, "settings");
            if (!saved.ContainsKey(path))
            {
                // Première installation sur ce fichier : on garde l'original pour la désinstallation.
                var entry = new Dictionary<string, object>();
                entry["defaults"] = Json.Clone(defaults);
                entry["hadScheme"] = schemes.Exists(IsOurScheme);
                entry["existed"] = File.Exists(path);
                saved[path] = entry;
                if (File.Exists(path))
                {
                    string bdir = Path.Combine(StateDir, "sauvegardes");
                    Directory.CreateDirectory(bdir);
                    string name = Path.GetFileName(Path.GetDirectoryName(path) ?? "wt").Replace(' ', '_') + "-" + Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(path)) ?? "") + "-settings.json";
                    File.Copy(path, Path.Combine(bdir, name), true);
                }
            }

            defaults["backgroundImage"] = BgPath;
            defaults["backgroundImageAlignment"] = "right";
            defaults["backgroundImageStretchMode"] = "uniform";
            defaults["backgroundImageOpacity"] = 0.8;
            defaults["colorScheme"] = SchemeName;
            defaults["useAcrylic"] = true;
            defaults["opacity"] = 85;
            var font = new Dictionary<string, object>();
            font["face"] = "CaskaydiaCove NF";
            defaults["font"] = font;
            defaults["experimental.retroTerminalEffect"] = false;

            schemes.RemoveAll(IsOurScheme);
            schemes.Add(Scheme());
            root["schemes"] = schemes;

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            WriteSettings(path, root);
            log("Windows Terminal configuré : " + path);
        }

        void UninstallSettings(string path, Dictionary<string, object> entry)
        {
            if (!File.Exists(path)) return;
            var root = Json.Parse(ReadText(path)) as Dictionary<string, object>;
            if (root == null) return;
            var defaults = GetDefaults(root);
            var schemes = GetSchemes(root);

            if (entry != null)
            {
                object orig;
                entry.TryGetValue("defaults", out orig);
                var pd = (Dictionary<string, object>)root["profiles"];
                pd["defaults"] = orig as Dictionary<string, object> ?? new Dictionary<string, object>();
                if (!Flag(entry, "hadScheme")) schemes.RemoveAll(IsOurScheme);
            }
            else
            {
                // Pas d'état enregistré : on enlève simplement nos réglages.
                object bg;
                if (!(defaults.TryGetValue("colorScheme", out bg) && (bg as string) == SchemeName)) return;
                foreach (var k in OurKeys) defaults.Remove(k);
                schemes.RemoveAll(IsOurScheme);
            }
            root["schemes"] = schemes;
            WriteSettings(path, root);
            log("Windows Terminal remis comme avant : " + path);
        }

        // ------------------------------------------------- profils PowerShell
        static string RemoveBlock(string text)
        {
            var lines = new List<string>(text.Replace("\r\n", "\n").Split('\n'));
            var result = new List<string>();
            bool skip = false;
            foreach (var l in lines)
            {
                string t = l.Trim();
                if (t == BlockStart) { skip = true; continue; }
                if (t == BlockEnd) { skip = false; continue; }
                if (skip) continue;
                // Ancienne ligne ajoutée à la main pour le même thème
                if (t.Contains("oh-my-posh init") && t.Contains("purple-man.omp.json")) continue;
                result.Add(l);
            }
            while (result.Count > 0 && result[result.Count - 1].Trim().Length == 0) result.RemoveAt(result.Count - 1);
            return string.Join("\r\n", result.ToArray());
        }

        void InstallProfiles()
        {
            foreach (var kv in ProfilePaths)
            {
                string path = kv.Key;
                string text = File.Exists(path) ? ReadText(path) : "";
                text = RemoveBlock(text);
                var sb = new StringBuilder(text);
                if (text.Length > 0) sb.Append("\r\n\r\n");
                sb.Append(BlockStart).Append("\r\n");
                sb.Append("if (Get-Command oh-my-posh -ErrorAction SilentlyContinue) {\r\n");
                sb.Append("    oh-my-posh init " + kv.Value + " --config \"" + ThemePath + "\" | Invoke-Expression\r\n");
                sb.Append("}\r\n");
                sb.Append(BlockEnd).Append("\r\n");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
                log("Profil PowerShell mis à jour : " + path);
            }
        }

        void UninstallProfiles()
        {
            foreach (var kv in ProfilePaths)
            {
                string path = kv.Key;
                if (!File.Exists(path)) continue;
                string before = ReadText(path);
                string after = RemoveBlock(before);
                if (after == before.Replace("\r\n", "\n").Replace("\n", "\r\n").TrimEnd()) continue;
                if (after.Trim().Length == 0) File.Delete(path);
                else File.WriteAllText(path, after + "\r\n", new UTF8Encoding(true));
                log("Profil PowerShell nettoyé : " + path);
            }
        }

        // ------------------------------------------------ politique d'exécution
        const string PolicyKeyUser = @"Software\Microsoft\PowerShell\1\ShellIds\Microsoft.PowerShell";

        static bool Permissive(string v)
        {
            return v == "RemoteSigned" || v == "Unrestricted" || v == "Bypass";
        }

        void EnsureExecutionPolicy(Dictionary<string, object> state)
        {
            if (test) return;
            string user = null, machine = null;
            using (var k = Registry.CurrentUser.OpenSubKey(PolicyKeyUser)) if (k != null) user = k.GetValue("ExecutionPolicy") as string;
            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\PowerShell\1\ShellIds\Microsoft.PowerShell")) if (k != null) machine = k.GetValue("ExecutionPolicy") as string;
            bool userUndefined = user == null || user == "Undefined";
            if (Permissive(user) || (userUndefined && Permissive(machine))) return;
            if (!state.ContainsKey("policyChanged"))
            {
                state["policyChanged"] = true;
                state["policyBefore"] = user;
            }
            using (var k = Registry.CurrentUser.CreateSubKey(PolicyKeyUser)) k.SetValue("ExecutionPolicy", "RemoteSigned");
            log("PowerShell autorisé à lancer le profil (politique RemoteSigned pour ton utilisateur).");
        }

        void RestoreExecutionPolicy(Dictionary<string, object> state)
        {
            if (test || !Flag(state, "policyChanged")) return;
            object before;
            state.TryGetValue("policyBefore", out before);
            using (var k = Registry.CurrentUser.CreateSubKey(PolicyKeyUser))
            {
                if (before is string) k.SetValue("ExecutionPolicy", (string)before);
                else k.DeleteValue("ExecutionPolicy", false);
            }
            log("Politique d'exécution PowerShell remise comme avant.");
        }

        // ------------------------------------------------------------ actions
        public void Install()
        {
            log("=== Installation du thème Terminal Hacker ===");
            var state = LoadState();
            EnsureWindowsTerminal();

            // Oh My Posh
            if (!test)
            {
                string omp = FindOhMyPosh();
                if (omp == null)
                {
                    log("Installation d'Oh My Posh…");
                    string winget = FindWinget();
                    if (winget == null) throw new Exception("winget est introuvable : installe « App Installer » depuis le Microsoft Store puis relance.");
                    Run(winget, "install --id JanDeDobbeleer.OhMyPosh -e -s winget --accept-package-agreements --accept-source-agreements --silent");
                    omp = FindOhMyPosh();
                    if (omp == null) throw new Exception("Oh My Posh n'a pas pu être installé (connexion Internet ?).");
                    state["ompInstalledByUs"] = true;
                }
                else log("Oh My Posh déjà présent.");

                if (!NerdFontInstalled())
                {
                    log("Installation de la police CaskaydiaCove Nerd Font…");
                    Run(omp, "font install CascadiaCode");
                    if (!NerdFontInstalled()) log("  Attention : la police ne semble pas installée, les icônes du prompt pourraient mal s'afficher.");
                }
                else log("Police CaskaydiaCove Nerd Font déjà présente.");
            }

            // Fichiers du thème
            Directory.CreateDirectory(StateDir);
            File.WriteAllBytes(BgPath, Resource("bg.png"));
            if (!state.ContainsKey("themeExisted")) state["themeExisted"] = File.Exists(ThemePath);
            Directory.CreateDirectory(Path.GetDirectoryName(ThemePath));
            File.WriteAllBytes(ThemePath, Resource("theme.omp.json"));
            log("Image de fond et thème du prompt copiés.");

            foreach (var p in SettingsPaths) InstallSettings(p, state);
            EnsureExecutionPolicy(state);
            InstallProfiles();
            SaveState(state);
            log("");
            log("Terminé ! Ferme et rouvre Windows Terminal pour voir le nouveau look.");
        }

        public void Uninstall()
        {
            log("=== Désinstallation du thème Terminal Hacker ===");
            var state = LoadState();
            FindSettings();
            var saved = Dict(state, "settings");
            var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in saved)
            {
                UninstallSettings(kv.Key, kv.Value as Dictionary<string, object>);
                done.Add(kv.Key);
            }
            foreach (var p in SettingsPaths) if (!done.Contains(p)) UninstallSettings(p, null);

            UninstallProfiles();
            RestoreExecutionPolicy(state);

            if (!Flag(state, "themeExisted") && File.Exists(ThemePath)) File.Delete(ThemePath);

            if (!test && Flag(state, "ompInstalledByUs"))
            {
                string winget = FindWinget();
                if (winget != null)
                {
                    log("Désinstallation d'Oh My Posh…");
                    Run(winget, "uninstall --id JanDeDobbeleer.OhMyPosh -e --silent");
                }
            }

            try { if (File.Exists(BgPath)) File.Delete(BgPath); } catch { }
            try { if (File.Exists(StateFile)) File.Delete(StateFile); } catch { }
            log("");
            log("Terminé ! Windows Terminal est revenu à son apparence d'avant.");
            log("(La police CaskaydiaCove reste installée : elle ne gêne rien.)");
        }
    }

    // ----------------------------------------------------------- Interface
    class MainForm : Form
    {
        readonly RichTextBox logBox;
        readonly Button installBtn, uninstallBtn;
        static readonly Color Bg = Color.FromArgb(18, 14, 24);
        static readonly Color Pink = Color.FromArgb(234, 84, 159);
        static readonly Color Violet = Color.FromArgb(127, 0, 255);

        public MainForm()
        {
            Text = "Terminal Hacker";
            ClientSize = new Size(760, 520);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Bg;
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 10f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var pic = new PictureBox();
            pic.Location = new Point(0, 0);
            pic.Size = new Size(280, 520);
            pic.SizeMode = PictureBoxSizeMode.Zoom;
            pic.BackColor = Bg;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("bg.png")) pic.Image = Image.FromStream(s);
            Controls.Add(pic);

            var title = new Label();
            title.Text = "Terminal Hacker";
            title.Font = new Font("Segoe UI Semibold", 22f);
            title.ForeColor = Pink;
            title.AutoSize = true;
            title.Location = new Point(290, 24);
            Controls.Add(title);

            var sub = new Label();
            sub.Text = "Thème violet pour Windows Terminal : couleurs Aurelia, image du hacker en fond,\nprompt Oh My Posh et police Nerd Font.";
            sub.ForeColor = Color.FromArgb(200, 190, 215);
            sub.AutoSize = true;
            sub.Location = new Point(293, 72);
            Controls.Add(sub);

            installBtn = MakeButton("Installer", Violet, new Point(296, 124));
            installBtn.Click += (s, e) => Start(true);
            Controls.Add(installBtn);

            uninstallBtn = MakeButton("Désinstaller", Color.FromArgb(70, 55, 85), new Point(520, 124));
            uninstallBtn.Click += (s, e) =>
            {
                if (MessageBox.Show(this, "Remettre Windows Terminal comme il était avant l'installation du thème ?", "Désinstaller", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    Start(false);
            };
            Controls.Add(uninstallBtn);

            logBox = new RichTextBox();
            logBox.Location = new Point(296, 190);
            logBox.Size = new Size(444, 310);
            logBox.ReadOnly = true;
            logBox.BorderStyle = BorderStyle.None;
            logBox.BackColor = Color.FromArgb(28, 22, 36);
            logBox.ForeColor = Color.FromArgb(220, 210, 235);
            logBox.Font = new Font("Consolas", 9f);
            Controls.Add(logBox);
            Log("Prêt. Clique sur « Installer » pour appliquer le thème,");
            Log("ou sur « Désinstaller » pour revenir à l'ancien terminal.");
        }

        static Button MakeButton(string text, Color color, Point loc)
        {
            var b = new Button();
            b.Text = text;
            b.Location = loc;
            b.Size = new Size(210, 46);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = color;
            b.ForeColor = Color.White;
            b.Font = new Font("Segoe UI Semibold", 11f);
            b.Cursor = Cursors.Hand;
            return b;
        }

        void Log(string msg)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(Log), msg); return; }
            logBox.AppendText(msg + "\n");
            logBox.ScrollToCaret();
        }

        void Start(bool install)
        {
            installBtn.Enabled = uninstallBtn.Enabled = false;
            logBox.Clear();
            var t = new Thread(() =>
            {
                try
                {
                    var inst = new Installer(Log, null);
                    if (install) inst.Install(); else inst.Uninstall();
                }
                catch (Exception ex)
                {
                    Log("");
                    Log("Erreur : " + ex.Message);
                }
                BeginInvoke(new Action(() => { installBtn.Enabled = uninstallBtn.Enabled = true; }));
            });
            t.IsBackground = true;
            t.Start();
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            // Mode sans fenêtre (tests) : --install|--uninstall [--test <dossier>]
            if (args.Length > 0)
            {
                string testDir = null;
                for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--test") testDir = args[i + 1];
                string logFile = Path.Combine(testDir ?? Path.GetTempPath(), "terminal-hacker.log");
                Action<string> log = m => File.AppendAllText(logFile, m + Environment.NewLine);
                try
                {
                    var inst = new Installer(log, testDir);
                    if (args[0] == "--install") inst.Install();
                    else if (args[0] == "--uninstall") inst.Uninstall();
                    return 0;
                }
                catch (Exception ex) { log("ERREUR : " + ex); return 1; }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }
    }
}
