using System.Text.Json;
using System.Text.Json.Serialization;

namespace TerminalHacker.Core.Models;

/// <summary>Un thème complet : couleurs du terminal, couleurs du prompt et image de fond.</summary>
public sealed class Theme
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";

    /// <summary>Opacité de la fenêtre Windows Terminal (0 à 100).</summary>
    public int WindowOpacity { get; set; } = 85;

    public TerminalPalette Palette { get; set; } = new();
    public PromptColors Prompt { get; set; } = new();
    public ImageSettings Image { get; set; } = new();

    /// <summary>Vrai pour les thèmes livrés avec l'application (non modifiables directement).</summary>
    [JsonIgnore] public bool BuiltIn { get; set; }

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public Theme Clone()
    {
        var copy = JsonSerializer.Deserialize<Theme>(JsonSerializer.Serialize(this, JsonOptions), JsonOptions)!;
        copy.BuiltIn = BuiltIn;
        return copy;
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static Theme FromJson(string json) =>
        JsonSerializer.Deserialize<Theme>(json, JsonOptions) ?? throw new InvalidDataException("Thème illisible.");
}

/// <summary>Jeu de couleurs Windows Terminal (mêmes noms que dans settings.json).</summary>
public sealed class TerminalPalette
{
    public string Background { get; set; } = "#1A1A1A";
    public string Foreground { get; set; } = "#EAEAEA";
    public string CursorColor { get; set; } = "#FFFFFF";
    public string SelectionBackground { get; set; } = "#444444";
    public string Black { get; set; } = "#000000";
    public string Red { get; set; } = "#CD3131";
    public string Green { get; set; } = "#0DBC79";
    public string Yellow { get; set; } = "#E5E510";
    public string Blue { get; set; } = "#2472C8";
    public string Purple { get; set; } = "#BC3FBC";
    public string Cyan { get; set; } = "#11A8CD";
    public string White { get; set; } = "#E5E5E5";
    public string BrightBlack { get; set; } = "#666666";
    public string BrightRed { get; set; } = "#F14C4C";
    public string BrightGreen { get; set; } = "#23D18B";
    public string BrightYellow { get; set; } = "#F5F543";
    public string BrightBlue { get; set; } = "#3B8EEA";
    public string BrightPurple { get; set; } = "#D670D6";
    public string BrightCyan { get; set; } = "#29B8DB";
    public string BrightWhite { get; set; } = "#FFFFFF";

    /// <summary>Toutes les couleurs avec leur nom JSON et leur libellé français, dans l'ordre d'affichage.</summary>
    public static readonly (string Key, string Label)[] Entries =
    {
        ("background", "Fond"), ("foreground", "Texte"), ("cursorColor", "Curseur"), ("selectionBackground", "Sélection"),
        ("black", "Noir"), ("red", "Rouge"), ("green", "Vert"), ("yellow", "Jaune"),
        ("blue", "Bleu"), ("purple", "Violet"), ("cyan", "Cyan"), ("white", "Blanc"),
        ("brightBlack", "Noir clair"), ("brightRed", "Rouge clair"), ("brightGreen", "Vert clair"), ("brightYellow", "Jaune clair"),
        ("brightBlue", "Bleu clair"), ("brightPurple", "Violet clair"), ("brightCyan", "Cyan clair"), ("brightWhite", "Blanc vif"),
    };

    public string Get(string key) => key switch
    {
        "background" => Background, "foreground" => Foreground, "cursorColor" => CursorColor,
        "selectionBackground" => SelectionBackground, "black" => Black, "red" => Red, "green" => Green,
        "yellow" => Yellow, "blue" => Blue, "purple" => Purple, "cyan" => Cyan, "white" => White,
        "brightBlack" => BrightBlack, "brightRed" => BrightRed, "brightGreen" => BrightGreen,
        "brightYellow" => BrightYellow, "brightBlue" => BrightBlue, "brightPurple" => BrightPurple,
        "brightCyan" => BrightCyan, "brightWhite" => BrightWhite,
        _ => throw new ArgumentException(key),
    };

    public void Set(string key, string value)
    {
        switch (key)
        {
            case "background": Background = value; break;
            case "foreground": Foreground = value; break;
            case "cursorColor": CursorColor = value; break;
            case "selectionBackground": SelectionBackground = value; break;
            case "black": Black = value; break;
            case "red": Red = value; break;
            case "green": Green = value; break;
            case "yellow": Yellow = value; break;
            case "blue": Blue = value; break;
            case "purple": Purple = value; break;
            case "cyan": Cyan = value; break;
            case "white": White = value; break;
            case "brightBlack": BrightBlack = value; break;
            case "brightRed": BrightRed = value; break;
            case "brightGreen": BrightGreen = value; break;
            case "brightYellow": BrightYellow = value; break;
            case "brightBlue": BrightBlue = value; break;
            case "brightPurple": BrightPurple = value; break;
            case "brightCyan": BrightCyan = value; break;
            case "brightWhite": BrightWhite = value; break;
            default: throw new ArgumentException(key);
        }
    }
}

/// <summary>Couleurs du prompt Oh My Posh.</summary>
public sealed class PromptColors
{
    /// <summary>Crochets ╭[ ╰[ et séparateurs.</summary>
    public string Brackets { get; set; } = "#FF23FF";
    /// <summary>Système et dossier courant.</summary>
    public string Segment1 { get; set; } = "#7F00FF";
    /// <summary>Utilisateur@machine et git.</summary>
    public string Segment2 { get; set; } = "#9F33FF";
    /// <summary>Version .NET.</summary>
    public string Segment3 { get; set; } = "#C1137B";
    /// <summary>Version Node.</summary>
    public string Segment4 { get; set; } = "#E92887";
    /// <summary>Texte dans les segments.</summary>
    public string Text { get; set; } = "#FFFFFF";
    public string Time { get; set; } = "#007ACC";
    /// <summary>Indicateur administrateur.</summary>
    public string Root { get; set; } = "#B5B50D";

    public static readonly (string Key, string Label)[] Entries =
    {
        ("brackets", "Crochets"), ("segment1", "Système / dossier"), ("segment2", "Utilisateur / git"),
        ("segment3", ".NET"), ("segment4", "Node"), ("text", "Texte des segments"), ("time", "Heure"), ("root", "Admin"),
    };

    public string Get(string key) => key switch
    {
        "brackets" => Brackets, "segment1" => Segment1, "segment2" => Segment2, "segment3" => Segment3,
        "segment4" => Segment4, "text" => Text, "time" => Time, "root" => Root,
        _ => throw new ArgumentException(key),
    };

    public void Set(string key, string value)
    {
        switch (key)
        {
            case "brackets": Brackets = value; break;
            case "segment1": Segment1 = value; break;
            case "segment2": Segment2 = value; break;
            case "segment3": Segment3 = value; break;
            case "segment4": Segment4 = value; break;
            case "text": Text = value; break;
            case "time": Time = value; break;
            case "root": Root = value; break;
            default: throw new ArgumentException(key);
        }
    }
}

/// <summary>Réglages de l'image de fond (appliqués par BackgroundProcessor).</summary>
public sealed class ImageSettings
{
    /// <summary>Nom du fichier image dans le dossier du thème (null = pas d'image).</summary>
    public string? File { get; set; }
    /// <summary>Part de la hauteur coupée en haut (0 à 0.5).</summary>
    public double CropTop { get; set; } = 0.05;
    /// <summary>Limite basse gardée (0.5 à 1).</summary>
    public double CropBottom { get; set; } = 0.90;
    /// <summary>Marge transparente à droite, en part de la largeur (pousse l'image vers la gauche).</summary>
    public double PadRight { get; set; } = 0.15;
    /// <summary>Opacité de l'image dans Windows Terminal (0 à 1).</summary>
    public double Opacity { get; set; } = 0.8;
    /// <summary>Luminosité en dessous de laquelle un pixel devient transparent (0 à 255).</summary>
    public double Threshold { get; set; } = 22;
    /// <summary>Luminosité à partir de laquelle un pixel est totalement opaque.</summary>
    public double Softness { get; set; } = 110;
    /// <summary>Largeur du fondu sur le bord gauche (part de la largeur).</summary>
    public double FadeLeft { get; set; } = 0.35;
}
