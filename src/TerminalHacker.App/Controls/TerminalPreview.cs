using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using TerminalHacker.Core.Models;

namespace TerminalHacker.App.Controls;

/// <summary>Imitation de Windows Terminal : fond, image calée à droite, texte coloré et prompt Oh My Posh.</summary>
public sealed class TerminalPreview : Border
{
    static readonly FontFamily Mono = new("CaskaydiaCove NF, CaskaydiaCove Nerd Font, Cascadia Mono, Consolas");
    readonly Rectangle windowFill = new();
    readonly Image image = new()
    {
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Stretch,
        Stretch = Stretch.Uniform,
    };
    readonly StackPanel lines = new() { Margin = new Thickness(14, 10, 14, 10) };
    readonly Border tabBar = new() { Height = 34 };
    readonly TextBlock tabTitle = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
    readonly bool compact;

    public TerminalPreview() : this(false) { }

    public TerminalPreview(bool compact)
    {
        this.compact = compact;
        CornerRadius = new CornerRadius(compact ? 8 : 12);
        ClipToBounds = true;
        // « Bureau » derrière la fenêtre translucide
        Background = new LinearGradientBrush(Color.FromRgb(40, 30, 60), Color.FromRgb(10, 20, 40), 35);

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition());

        var fillHost = new Grid();
        fillHost.Children.Add(windowFill);
        Grid.SetRowSpan(fillHost, 2);
        grid.Children.Add(fillHost);

        if (!compact)
        {
            var tab = new Border
            {
                CornerRadius = new CornerRadius(6, 6, 0, 0),
                Margin = new Thickness(10, 6, 0, 0),
                Padding = new Thickness(12, 0, 16, 0),
                Background = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
                Child = tabTitle,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            tabBar.Child = tab;
            tabBar.Background = new SolidColorBrush(Color.FromArgb(90, 0, 0, 0));
            grid.Children.Add(tabBar);
        }

        var content = new Grid { ClipToBounds = true };
        content.Children.Add(image);
        content.Children.Add(lines);
        Grid.SetRow(content, 1);
        grid.Children.Add(content);
        Child = grid;
    }

    public void SetImage(BitmapSource? bmp) => image.Source = bmp;

    public void Update(Theme t)
    {
        var bg = Parse(t.Palette.Background);
        windowFill.Fill = new SolidColorBrush(Color.FromArgb((byte)(255 * Math.Clamp(t.WindowOpacity, 20, 100) / 100.0), bg.R, bg.G, bg.B));
        image.Opacity = t.Image.Opacity;
        tabTitle.Text = "  Windows PowerShell";
        tabTitle.Foreground = B(t.Palette.Foreground);
        lines.Children.Clear();
        if (compact) BuildCompact(t);
        else BuildFull(t);
    }

    // ------------------------------------------------------------- contenu
    void BuildFull(Theme t)
    {
        var p = t.Palette;
        var c = t.Prompt;
        PromptLines(t, "projets", "git status");
        Line((p.Foreground, "On branch main"));
        Line((p.Foreground, "Changes not staged for commit:"));
        Line((p.Red, "        modified:   src/app.ts"));
        Line((p.Green, "        new file:   notes.md"));
        Line();
        PromptLines(t, "projets", "ls");
        Line((p.Blue, "src/   docs/   "), (p.Green, "build.ps1   "), (p.Cyan, "README.md   "), (p.Purple, "logo.svg   "), (p.BrightBlack, "# 5 éléments"));
        Line((p.BrightYellow, "AVERTISSEMENT : "), (p.Yellow, "le cache sera vidé"));
        Line((p.BrightRed, "Erreur : "), (p.Red, "accès refusé à C:\\Windows\\System32"));
        // Nuancier des 16 couleurs
        var normal = new[] { p.Black, p.Red, p.Green, p.Yellow, p.Blue, p.Purple, p.Cyan, p.White };
        var bright = new[] { p.BrightBlack, p.BrightRed, p.BrightGreen, p.BrightYellow, p.BrightBlue, p.BrightPurple, p.BrightCyan, p.BrightWhite };
        lines.Children.Add(Swatches(normal));
        lines.Children.Add(Swatches(bright));
        Line();
        var tb = PromptTop(t);
        lines.Children.Add(tb);
        var last = PromptBottom(t, "projets");
        last.Inlines.Add(new Run("cd ") { Foreground = B(p.Foreground) });
        last.Inlines.Add(new Run("terminal-hacker") { Foreground = B(p.Foreground), Background = B(p.SelectionBackground) });
        last.Inlines.Add(new Run(" ") { Background = B(p.CursorColor) });
        lines.Children.Add(last);
    }

    void BuildCompact(Theme t)
    {
        var p = t.Palette;
        PromptLines(t, "~", "ls");
        Line((p.Blue, "src/ "), (p.Green, "app.ps1 "), (p.Red, "err"));
    }

    void PromptLines(Theme t, string folder, string command)
    {
        lines.Children.Add(PromptTop(t));
        var b = PromptBottom(t, folder);
        b.Inlines.Add(new Run(command) { Foreground = B(t.Palette.Foreground) });
        lines.Children.Add(b);
    }

    FrameworkElement PromptTop(Theme t)
    {
        var c = t.Prompt;
        var left = Text();
        left.Inlines.Add(new Run("╭[") { Foreground = B(c.Brackets) });
        Segments(left, c, (c.Segment1, " \ue70f "), (c.Segment2, " user@PC "), (c.Segment3, " \ue77f 10.0 "), (c.Segment4, " \ue718 22.1 "));
        left.Inlines.Add(new Run("[x] ") { Foreground = B(c.Brackets) });
        if (compact) return left;

        var right = Text();
        right.HorizontalAlignment = HorizontalAlignment.Right;
        right.Inlines.Add(new Run("[🕒") { Foreground = B(c.Brackets) });
        right.Inlines.Add(new Run("10:42:07") { Foreground = B(c.Time) });
        right.Inlines.Add(new Run("]") { Foreground = B(c.Brackets) });
        var g = new Grid();
        g.Children.Add(left);
        g.Children.Add(right);
        return g;
    }

    TextBlock PromptBottom(Theme t, string folder)
    {
        var c = t.Prompt;
        var tb = Text();
        tb.Inlines.Add(new Run("╰[") { Foreground = B(c.Brackets) });
        Segments(tb, c, (c.Segment1, $" 📁 {folder} "), (c.Segment2, " \ue0a0 main "));
        tb.Inlines.Add(new Run(" "));
        return tb;
    }

    /// <summary>Segments powerline : texte sur fond coloré, séparés par des flèches.</summary>
    static void Segments(TextBlock tb, PromptColors c, params (string Bg, string Text)[] segs)
    {
        for (int i = 0; i < segs.Length; i++)
        {
            tb.Inlines.Add(new Run(segs[i].Text) { Background = B(segs[i].Bg), Foreground = B(c.Text) });
            var arrow = new Run("\ue0b0") { Foreground = B(segs[i].Bg) };
            if (i + 1 < segs.Length) arrow.Background = B(segs[i + 1].Bg);
            tb.Inlines.Add(arrow);
        }
    }

    void Line(params (string Color, string Text)[] parts)
    {
        var tb = Text();
        if (parts.Length == 0) tb.Text = " ";
        foreach (var (color, text) in parts) tb.Inlines.Add(new Run(text) { Foreground = B(color) });
        lines.Children.Add(tb);
    }

    static FrameworkElement Swatches(string[] colors)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
        foreach (var col in colors)
            sp.Children.Add(new Border { Width = 34, Height = 13, Background = B(col), Margin = new Thickness(0, 0, 3, 0), CornerRadius = new CornerRadius(2) });
        return sp;
    }

    TextBlock Text() => new()
    {
        FontFamily = Mono,
        FontSize = compact ? 9.5 : 13,
        TextWrapping = TextWrapping.NoWrap,
        Margin = new Thickness(0, 0, 0, compact ? 0 : 1),
    };

    // ------------------------------------------------------------- couleurs
    public static Color Parse(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); }
        catch { return Colors.Magenta; }
    }

    static readonly Dictionary<string, SolidColorBrush> Brushes = new();

    public static SolidColorBrush B(string hex)
    {
        if (Brushes.TryGetValue(hex, out var b)) return b;
        b = new SolidColorBrush(Parse(hex));
        b.Freeze();
        Brushes[hex] = b;
        return b;
    }
}
