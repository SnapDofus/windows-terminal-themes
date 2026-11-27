using System.Windows.Media;
using System.Windows.Media.Imaging;
using TerminalHacker.Core.Models;

namespace TerminalHacker.Core.Imaging;

/// <summary>
/// Détoure une image sur fond sombre pour qu'elle se fonde dans le terminal :
/// alpha selon la luminosité, fondus sur les bords, rognage (zoom) et marge transparente à droite (position).
/// </summary>
public static class BackgroundProcessor
{
    public static BitmapSource Decode(byte[] data)
    {
        using var ms = new MemoryStream(data);
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.StreamSource = ms;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    /// <summary>Traite l'image et renvoie une image BGRA (gelée, utilisable depuis n'importe quel thread).</summary>
    public static BitmapSource Process(byte[] data, ImageSettings s, int maxHeight = 0)
    {
        BitmapSource src = Decode(data);
        if (maxHeight > 0 && src.PixelHeight > maxHeight)
        {
            double k = (double)maxHeight / src.PixelHeight;
            src = new TransformedBitmap(src, new ScaleTransform(k, k));
        }
        var conv = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int W = conv.PixelWidth, H0 = conv.PixelHeight;
        var all = new byte[W * H0 * 4];
        conv.CopyPixels(all, W * 4, 0);

        double top = Math.Clamp(s.CropTop, 0, 0.9);
        double bottom = Math.Clamp(s.CropBottom, top + 0.05, 1);
        int y0 = (int)(H0 * top);
        int y1 = Math.Max(y0 + 1, (int)(H0 * bottom));
        int h = y1 - y0;
        int pad = (int)(W * Math.Max(0, s.PadRight));
        int outW = W + pad;

        double lo = s.Threshold;
        double hi = Math.Max(lo + 1, s.Softness);
        double fadeLeftW = W * Math.Max(0.001, s.FadeLeft);
        double fadeRightW = W * 0.08, fadeTopH = h * 0.12, fadeBottomH = h * 0.18;

        var outPx = new byte[outW * h * 4];
        for (int y = 0; y < h; y++)
        {
            double ey = Math.Clamp(y / fadeTopH, 0, 1) * Math.Clamp((h - 1 - y) / fadeBottomH, 0, 1);
            int srcRow = (y + y0) * W * 4;
            int dstRow = y * outW * 4;
            for (int x = 0; x < W; x++)
            {
                int i = srcRow + x * 4;
                byte b = all[i], g = all[i + 1], r = all[i + 2];
                double lum = Math.Max(0.299 * r + 0.587 * g + 0.114 * b, Math.Max(r, Math.Max(g, b)) * 0.6);
                double a = Math.Pow(Math.Clamp((lum - lo) / (hi - lo), 0, 1), 0.8);
                double left = Math.Pow(Math.Clamp(x / fadeLeftW, 0, 1), 1.5);
                double right = Math.Clamp((W - 1 - x) / fadeRightW, 0, 1);
                a *= ey * left * right;
                int o = dstRow + x * 4;
                outPx[o] = b;
                outPx[o + 1] = g;
                outPx[o + 2] = r;
                outPx[o + 3] = (byte)Math.Round(a * 255);
            }
        }
        var result = BitmapSource.Create(outW, h, 96, 96, PixelFormats.Bgra32, null, outPx, outW * 4);
        result.Freeze();
        return result;
    }

    public static byte[] ToPng(BitmapSource bmp)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    public static byte[] ProcessToPng(byte[] data, ImageSettings s) => ToPng(Process(data, s));
}
