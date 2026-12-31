using BlackOrbital.Core;
using global::Windows.Win32;
using global::Windows.Win32.Foundation;
using global::Windows.Win32.Graphics.Direct2D;
using global::Windows.Win32.Graphics.Direct2D.Common;
using global::Windows.Win32.Graphics.DirectWrite;

namespace BlackOrbital.App;

internal enum TextStyle { Title, Search, Regular, Medium, Bold }

internal enum TextAlign { Left, Center, Right }

/// <summary>
/// Polices et mise en forme DirectWrite. Rien ici n'est sur la carte graphique : les polices restent prêtes entre deux ouvertures.
/// </summary>
internal sealed unsafe class TextPainter : IDisposable
{
    private const int MaxLayouts = 96;
    private readonly Dictionary<(string Text, TextStyle Style, float Size), (nint Layout, float Width, float Height)> _layouts = [];
    private IDWriteFactory5* _factory;
    private IDWriteInMemoryFontFileLoader* _loader;
    private IDWriteFontCollection1* _fonts;
    private ID2D1DeviceContext* _target;
    private ID2D1SolidColorBrush* _brush;

    public TextPainter()
    {
        IDWriteFactory5* factory = null;
        fixed (Guid* id = &IDWriteFactory5.IID_Guid)
            PInvoke.DWriteCreateFactory(DWRITE_FACTORY_TYPE.DWRITE_FACTORY_TYPE_ISOLATED, id, (void**)&factory).ThrowOnFailure();
        _factory = factory;

        IDWriteInMemoryFontFileLoader* loader = null;
        _factory->CreateInMemoryFontFileLoader(&loader);
        _loader = loader;
        _factory->RegisterFontFileLoader((IDWriteFontFileLoader*)_loader);

        IDWriteFontSetBuilder1* builder = null;
        IDWriteFontSet* set = null;
        IDWriteFontCollection1* fonts = null;
        try
        {
            _factory->CreateFontSetBuilder(&builder);
            AddFont(builder, "KronaOne.ttf");
            AddFont(builder, "HankenGrotesk.ttf");
            builder->CreateFontSet(&set);
            _factory->CreateFontCollectionFromFontSet(set, &fonts);
            _fonts = fonts;
        }
        finally
        {
            Com.Release(ref set);
            Com.Release(ref builder);
        }
    }

    /// <summary>Choisit où dessiner pour l'image en cours.</summary>
    public void Attach(ID2D1DeviceContext* target, ID2D1SolidColorBrush* brush)
    {
        _target = target;
        _brush = brush;
    }

    public float Measure(string text, TextStyle style, float size) => text.Length == 0 ? 0 : Layout(text, style, size).Width;

    /// <summary>
    /// Écrit une ligne, centrée en hauteur dans la zone. Un texte trop large est réduit pour tenir,
    /// ou terminé par des points de suspension si <paramref name="shorten"/> est vrai.
    /// </summary>
    public void Write(string text, TextStyle style, float size, RectF area, TextAlign align, Rgb color, float opacity, float zoom = 1, bool shorten = false)
    {
        if (text.Length == 0 || opacity <= 0.002f) return;
        var (layout, width, height) = Layout(text, style, size);
        if (shorten)
        {
            ((IDWriteTextLayout*)layout)->SetMaxWidth(Math.Max(1, area.Width / zoom));
            width = Math.Min(width, area.Width / zoom);
        }
        else if (width * zoom > area.Width) zoom = area.Width / width;
        var free = area.Width - width * zoom;
        var x = area.X + align switch { TextAlign.Center => free / 2, TextAlign.Right => free, _ => 0 };
        var y = area.Y + (area.Height - height * zoom) / 2;
        SetColor(color, opacity);

        var transform = default(D2D_MATRIX_3X2_F);
        var values = (float*)&transform;
        (values[0], values[3], values[4], values[5]) = (zoom, zoom, x, y);
        _target->SetTransform(&transform);
        _target->DrawTextLayout(default, (IDWriteTextLayout*)layout, (ID2D1Brush*)_brush, D2D1_DRAW_TEXT_OPTIONS.D2D1_DRAW_TEXT_OPTIONS_ENABLE_COLOR_FONT);
        (values[0], values[3], values[4], values[5]) = (1, 1, 0, 0);
        _target->SetTransform(&transform);
    }

    /// <summary>Écrit un long texte sur plusieurs lignes, depuis le haut de la zone. Les lignes qui dépassent en bas ne sont pas écrites.</summary>
    public void WriteBlock(string text, TextStyle style, float size, RectF area, Rgb color, float opacity)
    {
        if (text.Length == 0 || opacity <= 0.002f) return;
        // Jamais une ligne coupée en deux.
        var line = Layout("A", style, size).Height;
        area = area with { Height = (float)Math.Floor(area.Height / line) * line };
        if (area.Height <= 0) return;
        var layout = (IDWriteTextLayout*)Layout(text, style, size).Layout;
        layout->SetWordWrapping(DWRITE_WORD_WRAPPING.DWRITE_WORD_WRAPPING_WRAP);
        layout->SetMaxWidth(area.Width);
        SetColor(color, opacity);
        Clip(area);
        _target->DrawTextLayout(new() { x = area.X, y = area.Y }, layout, (ID2D1Brush*)_brush, D2D1_DRAW_TEXT_OPTIONS.D2D1_DRAW_TEXT_OPTIONS_ENABLE_COLOR_FONT);
        Unclip();
    }

    public void FillPill(RectF area, Rgb color, float opacity)
    {
        if (opacity <= 0.002f) return;
        SetColor(color, opacity);
        var pill = Pill(area);
        _target->FillRoundedRectangle(&pill, (ID2D1Brush*)_brush);
    }

    public void StrokePill(RectF area, Rgb color, float opacity)
    {
        if (opacity <= 0.002f) return;
        SetColor(color, opacity);
        var pill = Pill(new(area.X + .5f, area.Y + .5f, area.Width - 1, area.Height - 1));
        _target->DrawRoundedRectangle(&pill, (ID2D1Brush*)_brush, 1, null);
    }

    public void Fill(RectF area, Rgb color, float opacity)
    {
        SetColor(color, opacity);
        var rect = ToRect(area);
        _target->FillRectangle(&rect, (ID2D1Brush*)_brush);
    }

    /// <summary>Dessine un QR code avec sa marge. Chaque carré couvre un nombre entier de pixels : des bords flous gêneraient la lecture.</summary>
    public void WriteCode(QrCode code, RectF area, Rgb paper, Rgb ink, float opacity)
    {
        const int margin = 4; // demandé par la norme
        if (opacity <= 0.002f) return;
        float dpi, dpiY;
        _target->GetDpi(&dpi, &dpiY);
        float scale = dpi / 96, count = code.Size + 2 * margin, module = MathF.Floor(area.Width * scale / count) / scale;
        if (module <= 0) return;
        float side = module * count, left = MathF.Round((area.X + (area.Width - side) / 2) * scale) / scale, top = MathF.Round(area.Y * scale) / scale;
        _target->SetAntialiasMode(D2D1_ANTIALIAS_MODE.D2D1_ANTIALIAS_MODE_ALIASED);
        Fill(new(left, top, side, side), paper, opacity);
        for (var y = 0; y < code.Size; y++)
            for (var x = 0; x < code.Size; x++)
            {
                if (!code[x, y]) continue;
                var from = x;
                while (x + 1 < code.Size && code[x + 1, y]) x++;
                Fill(new(left + (margin + from) * module, top + (margin + y) * module, (x - from + 1) * module, module), ink, opacity);
            }
        _target->SetAntialiasMode(D2D1_ANTIALIAS_MODE.D2D1_ANTIALIAS_MODE_PER_PRIMITIVE);
    }

    public void Clip(RectF area)
    {
        var rect = ToRect(area);
        _target->PushAxisAlignedClip(&rect, D2D1_ANTIALIAS_MODE.D2D1_ANTIALIAS_MODE_ALIASED);
    }

    public void Unclip() => _target->PopAxisAlignedClip();

    /// <summary>Oublie les textes déjà mis en forme.</summary>
    public void Trim()
    {
        foreach (var (layout, _, _) in _layouts.Values)
        {
            var pointer = (IDWriteTextLayout*)layout;
            Com.Release(ref pointer);
        }
        _layouts.Clear();
        Attach(null, null);
    }

    public void Dispose()
    {
        Trim();
        Com.Release(ref _fonts);
        if (_loader != null) _factory->UnregisterFontFileLoader((IDWriteFontFileLoader*)_loader);
        Com.Release(ref _loader);
        Com.Release(ref _factory);
    }

    private void AddFont(IDWriteFontSetBuilder1* builder, string resource)
    {
        var data = Resources.Get(resource);
        IDWriteFontFile* file = null;
        try
        {
            // Sans propriétaire indiqué, DirectWrite garde sa propre copie des octets.
            fixed (byte* bytes = data)
                _loader->CreateInMemoryFontFileReference((IDWriteFactory*)_factory, bytes, (uint)data.Length, null, &file);
            builder->AddFontFile(file);
        }
        finally
        {
            Com.Release(ref file);
        }
    }

    private (nint Layout, float Width, float Height) Layout(string text, TextStyle style, float size)
    {
        if (_layouts.TryGetValue((text, style, size), out var known)) return known;
        if (_layouts.Count >= MaxLayouts)
        {
            var target = _target;
            var brush = _brush;
            Trim();
            Attach(target, brush);
        }

        var (family, weight, spacing) = style switch
        {
            TextStyle.Title => ("Krona One", DWRITE_FONT_WEIGHT.DWRITE_FONT_WEIGHT_NORMAL, -.04f),
            TextStyle.Search => ("Hanken Grotesk", DWRITE_FONT_WEIGHT.DWRITE_FONT_WEIGHT_LIGHT, -.02f),
            TextStyle.Medium => ("Hanken Grotesk", DWRITE_FONT_WEIGHT.DWRITE_FONT_WEIGHT_MEDIUM, 0f),
            TextStyle.Bold => ("Hanken Grotesk", DWRITE_FONT_WEIGHT.DWRITE_FONT_WEIGHT_SEMI_BOLD, 0f),
            _ => ("Hanken Grotesk", DWRITE_FONT_WEIGHT.DWRITE_FONT_WEIGHT_NORMAL, 0f)
        };

        IDWriteTextFormat* format = null;
        IDWriteTextLayout* layout = null;
        IDWriteTextLayout1* spaced = null;
        IDWriteInlineObject* ellipsis = null;
        try
        {
            fixed (char* name = family, locale = "fr-FR", characters = text)
            {
                _factory->CreateTextFormat(name, (IDWriteFontCollection*)_fonts, weight, DWRITE_FONT_STYLE.DWRITE_FONT_STYLE_NORMAL,
                    DWRITE_FONT_STRETCH.DWRITE_FONT_STRETCH_NORMAL, size, locale, &format);
                format->SetWordWrapping(DWRITE_WORD_WRAPPING.DWRITE_WORD_WRAPPING_NO_WRAP);
                _factory->CreateTextLayout(characters, (uint)text.Length, format, 100_000, 1_000, &layout);
            }
            _factory->CreateEllipsisTrimmingSign(format, &ellipsis);
            var trimming = new DWRITE_TRIMMING { granularity = DWRITE_TRIMMING_GRANULARITY.DWRITE_TRIMMING_GRANULARITY_CHARACTER };
            layout->SetTrimming(&trimming, ellipsis);
            if (spacing != 0)
            {
                fixed (Guid* id = &IDWriteTextLayout1.IID_Guid) layout->QueryInterface(id, (void**)&spaced).ThrowOnFailure();
                spaced->SetCharacterSpacing(0, spacing * size, 0, new() { startPosition = 0, length = (uint)text.Length });
            }
            DWRITE_TEXT_METRICS metrics;
            layout->GetMetrics(&metrics);
            var entry = ((nint)layout, metrics.widthIncludingTrailingWhitespace, metrics.height);
            _layouts[(text, style, size)] = entry;
            layout = null;
            return entry;
        }
        finally
        {
            Com.Release(ref ellipsis);
            Com.Release(ref spaced);
            Com.Release(ref layout);
            Com.Release(ref format);
        }
    }

    private void SetColor(Rgb color, float opacity)
    {
        var value = new D2D1_COLOR_F { r = color.R, g = color.G, b = color.B, a = Math.Clamp(opacity, 0, 1) };
        _brush->SetColor(&value);
    }

    private static D2D_RECT_F ToRect(RectF area) => new() { left = area.X, top = area.Y, right = area.Right, bottom = area.Bottom };

    private static D2D1_ROUNDED_RECT Pill(RectF area) =>
        new() { rect = ToRect(area), radiusX = area.Height / 2, radiusY = area.Height / 2 };
}
