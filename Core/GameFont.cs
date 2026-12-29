using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GoldFever.Core;

/// <summary>
/// The ornate gold pixel font on sheet 3 of the art pack (rows for upper case, lower case
/// and digits/symbols). Each glyph is drawn as its own cropped bitmap.
///
/// The desktop build also offers <c>CreateText</c>, which wraps the glyphs in WPF canvases so the
/// XAML menus can show the same font. A phone has no XAML: Gold Fever's Android HUD and menus
/// paint the glyphs straight onto the game canvas with <see cref="Draw"/>, so that builder is
/// simply not part of this port.
/// </summary>
public static class GameFont
{
    private const int BaselineUpper = 95;
    private const int BaselineLower = 165;
    private const int BaselineNumeral = 248;

    private const string Upper =
        "A:35,38,46,57;B:88,38,40,56;C:135,38,40,57;D:183,38,43,56;E:233,38,37,57;F:279,38,36,56;" +
        "G:321,38,43,56;H:372,38,45,57;I:425,38,22,57;J:453,38,37,57;K:497,38,45,57;L:550,38,37,56;" +
        "M:594,38,56,57;N:657,38,45,57;O:707,38,46,57;P:759,38,40,56;Q:805,38,45,65;R:857,38,44,57;" +
        "S:908,38,36,57;T:951,38,41,56;U:999,38,44,56;V:1048,38,46,56;W:1100,38,62,57;X:1168,38,44,57;" +
        "Y:1218,38,45,56;Z:1269,38,38,56";

    private const string Lower =
        "a:36,126,34,40;b:79,112,36,53;c:126,126,31,39;d:168,112,36,53;e:215,126,32,39;f:259,111,28,54;" +
        "g:294,126,34,53;h:340,112,37,53;i:390,112,19,54;j:415,112,23,66;k:451,112,37,53;l:499,112,19,53;" +
        "m:530,126,54,40;n:595,126,36,39;o:642,126,35,39;p:687,126,36,51;q:735,126,36,51;r:783,126,29,38;" +
        "s:825,126,28,39;t:865,116,26,49;u:902,126,37,40;v:949,127,37,39;w:996,127,51,38;x:1057,127,35,39;" +
        "y:1103,127,37,51;z:1151,127,29,39";

    private const string Numerals =
        "0:35,191,42,57;1:87,191,28,57;2:126,191,37,57;3:174,191,38,57;4:221,191,40,57;5:271,191,38,57;" +
        "6:318,191,40,57;7:367,191,38,57;8:414,191,39,57;9:463,191,39,57;+:543,200,40,42;-:600,214,31,13;" +
        "x:649,202,37,38;/:704,191,33,57;!:766,191,20,58;?:807,191,35,57;%:861,191,54,57;::935,202,19,42;" +
        ",:971,228,19,30;.:1005,228,22,22";

    public const double SpaceAdvance = 26; // font pixels

    private sealed class Glyph
    {
        public required BitmapSource Bitmap { get; init; }
        public required int Width { get; init; }
        public required int Height { get; init; }
        public required int TopOffset { get; init; } // pixels from baseline up to the glyph top
    }

    private static readonly Dictionary<char, Glyph> Glyphs = new();
    private static bool _loaded;

    private static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        BitmapSource sheet = SpriteAtlas.SheetImage(3);
        AddGroup(sheet, Upper, BaselineUpper);
        AddGroup(sheet, Lower, BaselineLower);
        AddGroup(sheet, Numerals, BaselineNumeral);
        if (Glyphs.TryGetValue('x', out Glyph? x)) Glyphs['×'] = x;
        if (Glyphs.TryGetValue('S', out Glyph? s)) Glyphs['$'] = s;
        if (Glyphs.TryGetValue('o', out Glyph? o)) Glyphs['°'] = o;
    }

    private static void AddGroup(BitmapSource sheet, string table, int baseline)
    {
        foreach (string entry in table.Split(';'))
        {
            if (entry.Length < 4) continue;
            int colon = entry.IndexOf(':');
            if (colon != 1) continue;
            char ch = entry[0];
            string[] n = entry[(colon + 1)..].Split(',');
            int x = int.Parse(n[0]), y = int.Parse(n[1]), w = int.Parse(n[2]), h = int.Parse(n[3]);
            if (w <= 0 || h <= 0) continue;
            Glyphs[ch] = new Glyph { Bitmap = SpriteAtlas.BuildKeyed(3, new Int32Rect(x, y, w, h)), Width = w, Height = h, TopOffset = baseline - y };
        }
    }

    public static double Measure(string text, double scale, double tracking = 3)
    {
        EnsureLoaded();
        double w = 0;
        foreach (char c in text)
        {
            if (c == ' ') { w += (SpaceAdvance + tracking) * scale; continue; }
            if (Glyphs.TryGetValue(c, out Glyph? g)) w += (g.Width + tracking) * scale;
        }
        return w;
    }

    /// <summary>Draws text with its baseline at <paramref name="baselineY"/>.</summary>
    public static void Draw(DrawingContext dc, string text, double x, double baselineY, double scale,
        double tracking = 3)
    {
        EnsureLoaded();
        double penX = x;
        foreach (char c in text)
        {
            if (c == ' ') { penX += (SpaceAdvance + tracking) * scale; continue; }
            if (!Glyphs.TryGetValue(c, out Glyph? g)) continue;
            dc.DrawImage(g.Bitmap, new Rect(penX, baselineY - g.TopOffset * scale, g.Width * scale, g.Height * scale));
            penX += (g.Width + tracking) * scale;
        }
    }
}
