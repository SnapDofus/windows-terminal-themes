using System.IO.Compression;
using System.Reflection;
using System.Text;
using TerminalHacker.Core.Models;

namespace TerminalHacker.Core.Themes;

/// <summary>
/// Thèmes intégrés (ressources de l'assembly) et thèmes personnels
/// (%LOCALAPPDATA%\TerminalHacker\themes\&lt;id&gt;\theme.json + image).
/// </summary>
public sealed class ThemeStore
{
    public const string ExportExtension = ".ththeme";
    readonly string userDir;
    static readonly Assembly Asm = typeof(ThemeStore).Assembly;

    public ThemeStore(string? userThemesDir = null)
    {
        userDir = userThemesDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TerminalHacker", "themes");
    }

    public string UserThemesDir => userDir;

    // ------------------------------------------------------------- lecture
    static string? ResourceName(string id, string file)
    {
        string wanted = $"themes/{id}/{file}";
        return Asm.GetManifestResourceNames()
            .FirstOrDefault(n => n.Replace('\\', '/').Equals(wanted, StringComparison.OrdinalIgnoreCase));
    }

    static byte[]? ReadResource(string? name)
    {
        if (name == null) return null;
        using var s = Asm.GetManifestResourceStream(name)!;
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }

    public IReadOnlyList<Theme> BuiltInThemes()
    {
        var list = new List<Theme>();
        foreach (var name in Asm.GetManifestResourceNames())
        {
            var n = name.Replace('\\', '/');
            if (!n.StartsWith("themes/") || !n.EndsWith("/theme.json")) continue;
            var t = Theme.FromJson(Encoding.UTF8.GetString(ReadResource(name)!));
            t.BuiltIn = true;
            list.Add(t);
        }
        // Le thème d'origine en premier
        return list.OrderBy(t => t.Id == "hacker-violet" ? 0 : 1).ThenBy(t => t.Name).ToList();
    }

    public IReadOnlyList<Theme> UserThemes()
    {
        var list = new List<Theme>();
        if (!Directory.Exists(userDir)) return list;
        foreach (var dir in Directory.GetDirectories(userDir))
        {
            var file = Path.Combine(dir, "theme.json");
            if (!File.Exists(file)) continue;
            try
            {
                var t = Theme.FromJson(File.ReadAllText(file));
                t.Id = Path.GetFileName(dir);
                list.Add(t);
            }
            catch { /* thème abîmé : ignoré */ }
        }
        return list.OrderBy(t => t.Name).ToList();
    }

    public IReadOnlyList<Theme> AllThemes() => BuiltInThemes().Concat(UserThemes()).ToList();

    public Theme? Find(string id) =>
        AllThemes().FirstOrDefault(t => t.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Octets de l'image originale du thème (null s'il n'en a pas).</summary>
    public byte[]? GetImage(Theme theme)
    {
        if (string.IsNullOrEmpty(theme.Image.File)) return null;
        if (theme.BuiltIn) return ReadResource(ResourceName(theme.Id, theme.Image.File));
        var path = Path.Combine(userDir, theme.Id, theme.Image.File);
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    // ------------------------------------------------------------ écriture
    static string Slug(string name)
    {
        var norm = name.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in norm)
        {
            if (char.IsLetterOrDigit(c) && c < 128) sb.Append(char.ToLowerInvariant(c));
            else if (sb.Length > 0 && sb[^1] != '-' && (c == ' ' || c == '-' || c == '_')) sb.Append('-');
        }
        var s = sb.ToString().Trim('-');
        return s.Length == 0 ? "theme" : s;
    }

    /// <summary>Identifiant libre, dérivé du nom (« Mon thème » → « mon-theme », « mon-theme-2 »…).</summary>
    public string NewId(string name)
    {
        var used = new HashSet<string>(AllThemes().Select(t => t.Id), StringComparer.OrdinalIgnoreCase);
        var baseId = Slug(name);
        var id = baseId;
        for (int i = 2; used.Contains(id); i++) id = $"{baseId}-{i}";
        return id;
    }

    /// <summary>Nom libre (« Hacker violet (copie) », « … (copie 2) »).</summary>
    public string NewName(string name)
    {
        var used = new HashSet<string>(AllThemes().Select(t => t.Name), StringComparer.OrdinalIgnoreCase);
        if (!used.Contains(name)) return name;
        var candidate = $"{name} (copie)";
        for (int i = 2; used.Contains(candidate); i++) candidate = $"{name} (copie {i})";
        return candidate;
    }

    /// <summary>
    /// Enregistre un thème personnel. <paramref name="image"/> : nouvelle image (null = garder l'actuelle).
    /// <paramref name="imageExtension"/> : extension de la nouvelle image (".jpg", ".png"…).
    /// </summary>
    public Theme Save(Theme theme, byte[]? image = null, string? imageExtension = null)
    {
        if (theme.BuiltIn) throw new InvalidOperationException("Un thème intégré ne peut pas être modifié : enregistre-le comme nouveau thème.");
        if (string.IsNullOrWhiteSpace(theme.Id)) theme.Id = NewId(theme.Name);
        var dir = Path.Combine(userDir, theme.Id);
        Directory.CreateDirectory(dir);
        if (image != null)
        {
            foreach (var old in Directory.GetFiles(dir, "image.*")) File.Delete(old);
            var ext = string.IsNullOrEmpty(imageExtension) ? ".png" : imageExtension.ToLowerInvariant();
            theme.Image.File = "image" + ext;
            File.WriteAllBytes(Path.Combine(dir, theme.Image.File), image);
        }
        else if (theme.Image.File == null)
        {
            foreach (var old in Directory.GetFiles(dir, "image.*")) File.Delete(old);
        }
        File.WriteAllText(Path.Combine(dir, "theme.json"), theme.ToJson(), new UTF8Encoding(false));
        return theme;
    }

    /// <summary>Crée un nouveau thème personnel à partir d'un autre (intégré ou non), avec son image.</summary>
    public Theme SaveAsNew(Theme source, string name, byte[]? newImage = null, string? newImageExt = null)
    {
        var copy = source.Clone();
        copy.BuiltIn = false;
        copy.Name = NewName(name);
        copy.Id = NewId(copy.Name);
        byte[]? image = newImage;
        string? ext = newImageExt;
        if (image == null && !string.IsNullOrEmpty(source.Image.File))
        {
            image = GetImage(source);
            ext = Path.GetExtension(source.Image.File);
        }
        if (image == null) copy.Image.File = null;
        return Save(copy, image, ext);
    }

    public void Delete(Theme theme)
    {
        if (theme.BuiltIn) throw new InvalidOperationException("Les thèmes intégrés ne peuvent pas être supprimés.");
        var dir = Path.Combine(userDir, theme.Id);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
    }

    // ----------------------------------------------------- import / export
    public void Export(Theme theme, string zipPath)
    {
        if (File.Exists(zipPath)) File.Delete(zipPath);
        using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        var e = zip.CreateEntry("theme.json");
        using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(theme.ToJson());
        var img = GetImage(theme);
        if (img != null && theme.Image.File != null)
        {
            using var s = zip.CreateEntry(theme.Image.File).Open();
            s.Write(img);
        }
    }

    public Theme Import(string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        var entry = zip.GetEntry("theme.json") ?? throw new InvalidDataException("Ce fichier ne contient pas de thème.");
        Theme theme;
        using (var r = new StreamReader(entry.Open(), Encoding.UTF8)) theme = Theme.FromJson(r.ReadToEnd());
        byte[]? image = null;
        if (theme.Image.File != null)
        {
            var ie = zip.GetEntry(theme.Image.File);
            if (ie != null)
            {
                using var s = ie.Open();
                using var m = new MemoryStream();
                s.CopyTo(m);
                image = m.ToArray();
            }
        }
        var ext = theme.Image.File != null ? Path.GetExtension(theme.Image.File) : null;
        theme.BuiltIn = false;
        theme.Name = NewName(string.IsNullOrWhiteSpace(theme.Name) ? "Thème importé" : theme.Name);
        theme.Id = NewId(theme.Name);
        if (image == null) theme.Image.File = null;
        return Save(theme, image, ext);
    }
}
