using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using TerminalHacker.App.Controls;
using TerminalHacker.Core.Imaging;
using TerminalHacker.Core.Install;
using TerminalHacker.Core.Models;
using TerminalHacker.Core.Themes;

namespace TerminalHacker.App;

public partial class MainWindow : Window
{
    readonly ThemeStore store = new();
    readonly ThemeInstaller installer;
    readonly DispatcherTimer imageTimer = new() { Interval = TimeSpan.FromMilliseconds(120) };
    readonly Dictionary<string, BitmapSource?> thumbCache = new();

    Theme? selected;              // thème tel qu'enregistré
    Theme editing = new();        // copie en cours de modification
    byte[]? editingImage;         // image originale affichée
    string? editingImageExt;
    bool imageChanged, dirty, loading, busy;
    int imageVersion;

    public MainWindow(string? initialThemeId = null)
    {
        InitializeComponent();
        installer = new ThemeInstaller(InstallPaths.ForCurrentUser(), Log);
        imageTimer.Tick += (_, _) => { imageTimer.Stop(); RefreshImage(); };
        Loaded += (_, _) =>
        {
            LoadGallery(initialThemeId ?? installer.CurrentThemeId());
            Log("Prêt. Choisis un thème à gauche.");
        };
    }

    // =============================================================== galerie
    /// <param name="keepEditing">Vrai : on redessine seulement les cartes, sans toucher à l'éditeur.</param>
    void LoadGallery(string? selectId, bool keepEditing = false)
    {
        Gallery.Children.Clear();
        var current = installer.CurrentThemeId();
        var themes = store.AllThemes();
        bool userHeader = false;
        Gallery.Children.Add(new TextBlock { Text = "THÈMES INTÉGRÉS", Style = (Style)FindResource("Label"), Margin = new Thickness(2, 0, 0, 6) });
        foreach (var t in themes)
        {
            if (!t.BuiltIn && !userHeader)
            {
                userHeader = true;
                Gallery.Children.Add(new TextBlock { Text = "MES THÈMES", Style = (Style)FindResource("Label"), Margin = new Thickness(2, 12, 0, 6) });
            }
            Gallery.Children.Add(Card(t, t.Id == current));
        }
        if (keepEditing && selected != null) { HighlightCard(); return; }
        var toSelect = themes.FirstOrDefault(t => t.Id == selectId) ?? themes.FirstOrDefault(t => t.Id == selected?.Id) ?? themes[0];
        Select(toSelect, force: true);
    }

    Border Card(Theme t, bool isCurrent)
    {
        var preview = new TerminalPreview(compact: true) { Height = 96, IsHitTestVisible = false };
        preview.Update(t);
        LoadThumbnail(t, preview);

        var name = new TextBlock { Text = t.Name, FontWeight = FontWeights.SemiBold, FontSize = 13, Margin = new Thickness(2, 6, 0, 0) };
        var badges = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 2, 0, 0) };
        if (isCurrent) badges.Children.Add(Badge("● appliqué", "#1AD69C"));
        if (!t.BuiltIn) badges.Children.Add(Badge("perso", "#9C90AE"));

        var card = new Border
        {
            Tag = t.Id,
            Padding = new Thickness(6),
            Margin = new Thickness(0, 0, 0, 10),
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(2),
            BorderBrush = Brushes.Transparent,
            Background = (Brush)FindResource("Panel2Brush"),
            Cursor = Cursors.Hand,
            Child = new StackPanel { Children = { preview, name, badges } },
        };
        card.MouseLeftButtonUp += (_, _) =>
        {
            if (busy) return;
            var fresh = store.Find(t.Id);
            if (fresh != null) Select(fresh);
        };
        return card;
    }

    static TextBlock Badge(string text, string color) => new()
    {
        Text = text, FontSize = 11, Margin = new Thickness(0, 0, 10, 0), Foreground = TerminalPreview.B(color),
    };

    void LoadThumbnail(Theme t, TerminalPreview target)
    {
        var key = t.Id + "|" + t.ToJson().GetHashCode();
        if (thumbCache.TryGetValue(key, out var cached)) { target.SetImage(cached); return; }
        var bytes = store.GetImage(t);
        if (bytes == null) { thumbCache[key] = null; return; }
        var settings = t.Clone().Image;
        Task.Run(() => BackgroundProcessor.Process(bytes, settings, maxHeight: 260)).ContinueWith(task =>
        {
            if (task.IsCompletedSuccessfully)
            {
                thumbCache[key] = task.Result;
                target.SetImage(task.Result);
            }
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    void HighlightCard()
    {
        foreach (var child in Gallery.Children.OfType<Border>())
            child.BorderBrush = (string?)child.Tag == selected?.Id ? (Brush)FindResource("PinkBrush") : Brushes.Transparent;
    }

    // ============================================================ sélection
    bool ConfirmDiscard()
    {
        if (!dirty) return true;
        return MessageBox.Show(this, "Tes changements sur ce thème ne sont pas enregistrés. Les abandonner ?",
            "Changements non enregistrés", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    }

    void Select(Theme t, bool force = false)
    {
        if (!force && t.Id == selected?.Id) return;
        if (!force && !ConfirmDiscard()) return;
        selected = t;
        editing = t.Clone();
        editingImage = store.GetImage(t);
        editingImageExt = t.Image.File != null ? Path.GetExtension(t.Image.File) : null;
        imageChanged = dirty = false;
        FillEditor();
        HighlightCard();
        Preview.SetImage(null);
        RefreshPreview(imageToo: true);
        UpdateHeader();
    }

    void UpdateHeader()
    {
        TitleText.Text = editing.Name + (dirty ? "  •" : "");
        SubtitleText.Text = string.IsNullOrWhiteSpace(editing.Description) ? " " : editing.Description;
        bool builtIn = selected?.BuiltIn ?? true;
        BuiltInHint.Visibility = builtIn ? Visibility.Visible : Visibility.Collapsed;
        SaveButton.IsEnabled = !busy && !builtIn && dirty;
        SaveButton.ToolTip = builtIn ? "Thème intégré : utilise « Enregistrer comme nouveau »" : null;
        DeleteButton.IsEnabled = !busy && !builtIn;
        ApplyButton.IsEnabled = RestoreButton.IsEnabled = SaveAsButton.IsEnabled = ExportButton.IsEnabled =
            NewButton.IsEnabled = ImportButton.IsEnabled = !busy;
        RemoveImageButton.IsEnabled = editingImage != null;
    }

    // ============================================================== éditeur
    void FillEditor()
    {
        loading = true;
        NameBox.Text = editing.Name;
        DescriptionBox.Text = editing.Description;

        ImageSliders.Children.Clear();
        var img = editing.Image;
        AddSlider(ImageSliders, "Zoom : rogner en haut", 0, 0.45, () => img.CropTop, v => img.CropTop = v, Pct, true);
        AddSlider(ImageSliders, "Zoom : rogner en bas", 0, 0.45, () => 1 - img.CropBottom, v => img.CropBottom = 1 - v, Pct, true);
        AddSlider(ImageSliders, "Décaler vers la gauche", 0, 0.8, () => img.PadRight, v => img.PadRight = v, Pct, true);
        AddSlider(ImageSliders, "Opacité de l'image", 0.1, 1, () => img.Opacity, v => img.Opacity = v, Pct, false);
        AddSlider(ImageSliders, "Détourage : seuil du noir", 0, 120, () => img.Threshold, v => img.Threshold = v, Int, true);
        AddSlider(ImageSliders, "Détourage : douceur", 30, 255, () => img.Softness, v => img.Softness = v, Int, true);
        AddSlider(ImageSliders, "Fondu du bord gauche", 0.02, 0.8, () => img.FadeLeft, v => img.FadeLeft = v, Pct, true);

        WindowSliders.Children.Clear();
        AddSlider(WindowSliders, "Opacité de la fenêtre", 30, 100, () => editing.WindowOpacity, v => editing.WindowOpacity = (int)Math.Round(v), v => $"{v:0} %", false);

        PaletteGrid.Children.Clear();
        foreach (var (key, label) in TerminalPalette.Entries)
            PaletteGrid.Children.Add(Swatch(label, () => editing.Palette.Get(key), v => editing.Palette.Set(key, v)));
        PromptGrid.Children.Clear();
        foreach (var (key, label) in PromptColors.Entries)
            PromptGrid.Children.Add(Swatch(label, () => editing.Prompt.Get(key), v => editing.Prompt.Set(key, v)));
        loading = false;
    }

    static string Pct(double v) => $"{v * 100:0} %";
    static string Int(double v) => $"{v:0}";

    void AddSlider(Panel panel, string label, double min, double max, Func<double> get, Action<double> set, Func<double, string> fmt, bool affectsImage)
    {
        var value = new TextBlock { Foreground = (Brush)FindResource("MutedBrush"), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right };
        var header = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        header.Children.Add(new TextBlock { Text = label, FontSize = 12 });
        header.Children.Add(value);
        var slider = new Slider { Minimum = min, Maximum = max, Value = get(), SmallChange = (max - min) / 100, LargeChange = (max - min) / 10 };
        value.Text = fmt(slider.Value);
        slider.ValueChanged += (_, e) =>
        {
            value.Text = fmt(e.NewValue);
            if (loading) return;
            set(e.NewValue);
            Changed(affectsImage);
        };
        panel.Children.Add(header);
        panel.Children.Add(slider);
    }

    FrameworkElement Swatch(string label, Func<string> get, Action<string> set)
    {
        var square = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), BorderBrush = TerminalPreview.B("#55FFFFFF") };
        var hex = new TextBlock { FontSize = 10, Foreground = (Brush)FindResource("MutedBrush") };
        void Refresh()
        {
            square.Background = TerminalPreview.B(get());
            hex.Text = get().ToUpperInvariant();
        }
        Refresh();
        var stack = new StackPanel { Orientation = Orientation.Horizontal, Children = { square, new StackPanel { Margin = new Thickness(8, 0, 0, 0), Children = { new TextBlock { Text = label, FontSize = 12 }, hex } } } };
        var btn = new Button
        {
            Content = stack,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(0, 0, 6, 6),
            ToolTip = "Changer la couleur",
        };
        btn.Click += (_, _) =>
        {
            var c = TerminalPreview.Parse(get());
            using var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true, AnyColor = true, Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B) };
            if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
            set($"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}");
            Refresh();
            Changed(false);
        };
        return btn;
    }

    void Name_Changed(object sender, TextChangedEventArgs e)
    {
        if (loading) return;
        editing.Name = NameBox.Text.Trim().Length == 0 ? "Sans nom" : NameBox.Text.Trim();
        Changed(false);
    }

    void Description_Changed(object sender, TextChangedEventArgs e)
    {
        if (loading) return;
        editing.Description = DescriptionBox.Text;
        Changed(false);
    }

    void Changed(bool affectsImage)
    {
        dirty = true;
        UpdateHeader();
        RefreshPreview(affectsImage);
    }

    // =============================================================== aperçu
    void RefreshPreview(bool imageToo)
    {
        Preview.Update(editing);
        if (imageToo) { imageTimer.Stop(); imageTimer.Start(); }
    }

    void RefreshImage()
    {
        var version = ++imageVersion;
        var bytes = editingImage;
        if (bytes == null) { Preview.SetImage(null); return; }
        var settings = editing.Clone().Image;
        Task.Run(() => BackgroundProcessor.Process(bytes, settings, maxHeight: 900)).ContinueWith(task =>
        {
            if (version != imageVersion) return;
            if (task.IsCompletedSuccessfully) Preview.SetImage(task.Result);
            else Log("Impossible de lire cette image : " + task.Exception?.InnerException?.Message);
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    // =============================================================== images
    static string DetectExtension(byte[] b)
    {
        if (b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8) return ".jpg";
        if (b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return ".png";
        if (b.Length > 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return ".webp";
        if (b.Length > 3 && b[0] == 'G' && b[1] == 'I' && b[2] == 'F') return ".gif";
        if (b.Length > 2 && b[0] == 'B' && b[1] == 'M') return ".bmp";
        return ".png";
    }

    void PickImage_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Choisir une image de fond",
            Filter = "Images|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.gif|Tous les fichiers (Pinterest sans extension…)|*.*",
        };
        if (dlg.ShowDialog(this) != true) return;
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(dlg.FileName);
            BackgroundProcessor.Decode(bytes);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Ce fichier n'est pas une image lisible.\n\n" + ex.Message, "Image", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        editingImage = bytes;
        editingImageExt = DetectExtension(bytes);
        editing.Image.File = "image" + editingImageExt;
        imageChanged = true;
        Log("Image chargée : " + Path.GetFileName(dlg.FileName));
        Changed(true);
    }

    void RemoveImage_Click(object sender, RoutedEventArgs e)
    {
        editingImage = null;
        editingImageExt = null;
        editing.Image.File = null;
        imageChanged = true;
        Changed(true);
    }

    // ============================================================== actions
    void Apply_Click(object sender, RoutedEventArgs e)
    {
        var theme = editing.Clone();
        var image = editingImage;
        if (dirty) Log("(Le thème est appliqué tel qu'affiché, même sans être enregistré.)");
        RunBusy(() => installer.Apply(theme, image), () => LoadGallery(selected?.Id, keepEditing: true));
    }

    void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Remettre Windows Terminal et PowerShell exactement comme avant la première application d'un thème ?",
                "Restaurer le terminal d'origine", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        RunBusy(installer.Restore, () => LoadGallery(selected?.Id, keepEditing: true));
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        if (selected == null || selected.BuiltIn) return;
        try
        {
            store.Save(editing, imageChanged ? editingImage : null, editingImageExt);
            dirty = false;
            Log($"Thème « {editing.Name} » enregistré.");
            LoadGallery(editing.Id);
        }
        catch (Exception ex) { Error(ex); }
    }

    void SaveAs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var created = store.SaveAsNew(editing, editing.Name, imageChanged ? editingImage : null, editingImageExt);
            dirty = false;
            Log($"Nouveau thème « {created.Name} » créé.");
            LoadGallery(created.Id);
        }
        catch (Exception ex) { Error(ex); }
    }

    void New_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscard()) return;
        try
        {
            var source = selected ?? editing;
            var created = store.SaveAsNew(source, "Mon thème");
            created.Description = "Mon thème perso.";
            store.Save(created);
            dirty = false;
            Log($"Thème « {created.Name} » créé à partir de « {source.Name} ». Modifie-le à droite.");
            LoadGallery(created.Id);
        }
        catch (Exception ex) { Error(ex); }
    }

    void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (selected == null || selected.BuiltIn) return;
        if (MessageBox.Show(this, $"Supprimer le thème « {selected.Name} » ?", "Supprimer", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            store.Delete(selected);
            Log($"Thème « {selected.Name} » supprimé.");
            dirty = false;
            selected = null;
            LoadGallery(null);
        }
        catch (Exception ex) { Error(ex); }
    }

    void Export_Click(object sender, RoutedEventArgs e)
    {
        if (dirty)
        {
            MessageBox.Show(this, "Enregistre d'abord tes changements (ou « Enregistrer comme nouveau »), puis exporte.", "Exporter", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (selected == null) return;
        var dlg = new SaveFileDialog
        {
            Title = "Exporter le thème",
            FileName = selected.Name + ThemeStore.ExportExtension,
            Filter = $"Thème Terminal Hacker|*{ThemeStore.ExportExtension}",
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            store.Export(selected, dlg.FileName);
            Log("Thème exporté : " + dlg.FileName);
        }
        catch (Exception ex) { Error(ex); }
    }

    void Import_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscard()) return;
        var dlg = new OpenFileDialog { Title = "Importer un thème", Filter = $"Thème Terminal Hacker|*{ThemeStore.ExportExtension}" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var t = store.Import(dlg.FileName);
            dirty = false;
            Log($"Thème « {t.Name} » importé.");
            LoadGallery(t.Id);
        }
        catch (Exception ex) { Error(ex); }
    }

    void RunBusy(Action work, Action after)
    {
        busy = true;
        UpdateHeader();
        LogBox.Clear();
        Task.Run(work).ContinueWith(task =>
        {
            busy = false;
            if (task.Exception != null) Error(task.Exception.InnerException ?? task.Exception);
            after();
            UpdateHeader();
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    // ============================================================== journal
    void Log(string message)
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(() => Log(message)); return; }
        LogBox.AppendText(message + Environment.NewLine);
        LogBox.ScrollToEnd();
    }

    void Error(Exception ex)
    {
        Log("Erreur : " + ex.Message);
        MessageBox.Show(this, ex.Message, "Terminal Hacker", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (busy)
        {
            MessageBox.Show(this, "Une opération est en cours, patiente quelques secondes.", "Terminal Hacker");
            e.Cancel = true;
            return;
        }
        if (!ConfirmDiscard()) e.Cancel = true;
        base.OnClosing(e);
    }
}
