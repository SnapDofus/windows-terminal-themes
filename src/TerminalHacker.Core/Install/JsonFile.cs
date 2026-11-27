using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TerminalHacker.Core.Install;

/// <summary>Lecture/écriture JSON tolérante (commentaires, virgules finales) comme Windows Terminal.</summary>
internal static class JsonFile
{
    static readonly JsonDocumentOptions ReadOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        IndentSize = 4,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static JsonObject ParseObject(string text)
    {
        text = text.TrimStart('﻿');
        if (string.IsNullOrWhiteSpace(text)) return new JsonObject();
        return JsonNode.Parse(text, documentOptions: ReadOptions) as JsonObject ?? new JsonObject();
    }

    public static JsonObject ReadObject(string path) =>
        File.Exists(path) ? ParseObject(ReadText(path)) : new JsonObject();

    public static string Serialize(JsonNode node) => node.ToJsonString(WriteOptions) + "\n";

    public static void Write(string path, JsonNode node)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Serialize(node), new UTF8Encoding(false));
    }

    /// <summary>Lit un fichier texte en UTF-8, ou en ANSI s'il n'est pas de l'UTF-8 valide.</summary>
    public static string ReadText(string path)
    {
        byte[] b = File.ReadAllBytes(path);
        try
        {
            return new UTF8Encoding(false, true).GetString(b).TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(1252).GetString(b);
        }
    }

    public static JsonObject Obj(JsonObject parent, string key)
    {
        if (parent[key] is JsonObject o) return o;
        o = new JsonObject();
        parent[key] = o;
        return o;
    }

    public static bool Flag(JsonObject o, string key) =>
        o[key] is JsonValue v && v.TryGetValue(out bool b) && b;
}
