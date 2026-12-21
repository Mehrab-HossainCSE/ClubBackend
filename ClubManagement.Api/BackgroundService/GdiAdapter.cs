using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.Versioning;
using TheArtOfDev.HtmlRenderer.Adapters;
using TheArtOfDev.HtmlRenderer.Adapters.Entities;

namespace ClubManagement.Api.BackgroundService;

// Connects HtmlRenderer.Core to System.Drawing, after its WinForms adapter (BSD-3-Clause, github.com/ArthurHub/HTML-Renderer).
// The ready-made package HtmlRenderer.WinForms would need the .NET Desktop Runtime, which a web server doesn't have.
// Gradients, textures and rounded corners are left out: tickets don't use them.

[SupportedOSPlatform("windows")]
internal sealed class GdiAdapter : RAdapter
{
    public static readonly GdiAdapter Instance = new();

    private GdiAdapter()
    {
        foreach (var family in FontFamily.Families) AddFontFamily(new GdiFontFamily(family));
    }

    private static Color ToColor(RColor c) => Color.FromArgb(c.A, c.R, c.G, c.B);

    protected override RColor GetColorInt(string colorName)
    {
        var c = Color.FromName(colorName);
        return RColor.FromArgb(c.A, c.R, c.G, c.B);
    }

    protected override RPen CreatePen(RColor color) => new GdiPen(new Pen(ToColor(color)));
    protected override RBrush CreateSolidBrush(RColor color) => new GdiBrush(new SolidBrush(ToColor(color)));
    protected override RBrush CreateLinearGradientBrush(RRect rect, RColor color1, RColor color2, double angle) => CreateSolidBrush(color1);
    protected override RImage ConvertImageInt(object image) => new GdiImage((Image)image);
    protected override RImage ImageFromStreamInt(Stream memoryStream) => new GdiImage(Image.FromStream(memoryStream));
    protected override RFont CreateFontInt(string family, double size, RFontStyle style) => new GdiFont(new FontFamily(family), size, style);
    protected override RFont CreateFontInt(RFontFamily family, double size, RFontStyle style) => new GdiFont(((GdiFontFamily)family).Family, size, style);
}

[SupportedOSPlatform("windows")]
internal sealed class GdiFontFamily(FontFamily family) : RFontFamily
{
    public FontFamily Family => family;
    public override string Name => family.Name;
}

/// <summary>Sized in pixels instead of points, so text scales to the printer like everything else on the page.</summary>
[SupportedOSPlatform("windows")]
internal sealed class GdiFont : RFont
{
    private double _whitespaceWidth = -1;

    public GdiFont(FontFamily family, double points, RFontStyle style)
    {
        var fontStyle = (FontStyle)(int)style;
        var pixels = (float)(points * 96 / 72);
        var em = (double)family.GetEmHeight(fontStyle);
        Font = new Font(family, pixels, fontStyle, GraphicsUnit.Pixel);
        Size = points;
        Height = pixels * family.GetLineSpacing(fontStyle) / em;
        UnderlineOffset = pixels * family.GetCellAscent(fontStyle) / em + 1;
    }

    public Font Font { get; }
    public override double Size { get; }
    public override double Height { get; }
    public override double UnderlineOffset { get; }
    public override double LeftPadding => Height / 6;

    public override double GetWhitespaceWidth(RGraphics graphics)
    {
        if (_whitespaceWidth < 0) _whitespaceWidth = graphics.MeasureString(" ", this).Width;
        return _whitespaceWidth;
    }
}

[SupportedOSPlatform("windows")]
internal sealed class GdiBrush(Brush brush) : RBrush
{
    public Brush Brush => brush;
    public override void Dispose() { }   // shared: the adapter keeps one per colour
}

[SupportedOSPlatform("windows")]
internal sealed class GdiPen(Pen pen) : RPen
{
    public Pen Pen => pen;

    public override double Width
    {
        get => pen.Width;
        set => pen.Width = (float)value;
    }

    public override RDashStyle DashStyle
    {
        set => pen.DashStyle = value switch
        {
            RDashStyle.Dash => System.Drawing.Drawing2D.DashStyle.Dash,
            RDashStyle.Dot => System.Drawing.Drawing2D.DashStyle.Dot,
            _ => System.Drawing.Drawing2D.DashStyle.Solid
        };
    }
}

[SupportedOSPlatform("windows")]
internal sealed class GdiImage(Image image) : RImage
{
    public Image Image => image;
    public override double Width => image.Width;
    public override double Height => image.Height;
    public override void Dispose() => image.Dispose();
}

[SupportedOSPlatform("windows")]
internal sealed class GdiPath : RGraphicsPath
{
    private RPoint _last;

    public GraphicsPath Path { get; } = new();

    public override void Start(double x, double y) => _last = new RPoint(x, y);

    public override void LineTo(double x, double y)
    {
        Path.AddLine((float)_last.X, (float)_last.Y, (float)x, (float)y);
        _last = new RPoint(x, y);
    }

    public override void ArcTo(double x, double y, double size, Corner corner) => LineTo(x, y);
    public override void Dispose() => Path.Dispose();
}

/// <summary>Draws in CSS pixels on a printer page (or its measuring twin), scaled to the printer's resolution.</summary>
[SupportedOSPlatform("windows")]
internal sealed class GdiGraphics : RGraphics
{
    private readonly Graphics _g;
    private readonly StringFormat _format = new(StringFormat.GenericTypographic)
    {
        FormatFlags = StringFormatFlags.NoClip | StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces
    };

    public GdiGraphics(Graphics g, double width, double height) : base(GdiAdapter.Instance, new RRect(0, 0, width, height))
    {
        _g = g;
        g.PageUnit = GraphicsUnit.Pixel;
        g.ResetTransform();
        g.ScaleTransform(g.DpiX / 96, g.DpiY / 96);
    }

    private static RectangleF ToRectangle(RRect r) => new((float)r.X, (float)r.Y, (float)r.Width, (float)r.Height);

    public override void PushClip(RRect rect)
    {
        _clipStack.Push(rect);
        _g.SetClip(ToRectangle(rect), CombineMode.Replace);
    }

    public override void PopClip()
    {
        _clipStack.Pop();
        _g.SetClip(ToRectangle(_clipStack.Peek()), CombineMode.Replace);
    }

    public override void PushClipExclude(RRect rect)
    {
        _clipStack.Push(_clipStack.Peek());
        _g.SetClip(ToRectangle(rect), CombineMode.Exclude);
    }

    // Receipt printers print black or nothing: no smoothed (grey) edges.
    public override object SetAntiAliasSmoothingMode() => _g.SmoothingMode;
    public override void ReturnPreviousSmoothingMode(object prevMode) { }

    public override RSize MeasureString(string str, RFont font) =>
        new(_g.MeasureString(str, ((GdiFont)font).Font, PointF.Empty, _format).Width, font.Height);

    public override void MeasureString(string str, RFont font, double maxWidth, out int charFit, out double charFitWidth)
    {
        charFit = 0;
        charFitWidth = 0;
        for (var i = 1; i <= str.Length; i++)
        {
            var width = MeasureString(str[..i], font).Width;
            if (width > maxWidth) return;
            charFit = i;
            charFitWidth = width;
        }
    }

    public override void DrawString(string str, RFont font, RColor color, RPoint point, RSize size, bool rtl) =>
        _g.DrawString(str, ((GdiFont)font).Font, ((GdiBrush)_adapter.GetSolidBrush(color)).Brush, (float)point.X, (float)point.Y, _format);

    public override void DrawLine(RPen pen, double x1, double y1, double x2, double y2) =>
        _g.DrawLine(((GdiPen)pen).Pen, (float)x1, (float)y1, (float)x2, (float)y2);

    public override void DrawRectangle(RPen pen, double x, double y, double width, double height) =>
        _g.DrawRectangle(((GdiPen)pen).Pen, (float)x, (float)y, (float)width, (float)height);

    public override void DrawRectangle(RBrush brush, double x, double y, double width, double height) =>
        _g.FillRectangle(((GdiBrush)brush).Brush, (float)x, (float)y, (float)width, (float)height);

    public override void DrawImage(RImage image, RRect destRect, RRect srcRect) =>
        _g.DrawImage(((GdiImage)image).Image, ToRectangle(destRect), ToRectangle(srcRect), GraphicsUnit.Pixel);

    public override void DrawImage(RImage image, RRect destRect) => _g.DrawImage(((GdiImage)image).Image, ToRectangle(destRect));

    public override RGraphicsPath GetGraphicsPath() => new GdiPath();
    public override void DrawPath(RPen pen, RGraphicsPath path) => _g.DrawPath(((GdiPen)pen).Pen, ((GdiPath)path).Path);
    public override void DrawPath(RBrush brush, RGraphicsPath path) => _g.FillPath(((GdiBrush)brush).Brush, ((GdiPath)path).Path);

    public override void DrawPolygon(RBrush brush, RPoint[] points)
    {
        if (points is { Length: > 2 })
            _g.FillPolygon(((GdiBrush)brush).Brush, points.Select(p => new PointF((float)p.X, (float)p.Y)).ToArray());
    }

    public override RBrush GetTextureBrush(RImage image, RRect dstRect, RPoint translateTransformLocation) => _adapter.GetSolidBrush(RColor.White);

    public override void Dispose() { }   // the page's Graphics belongs to the PrintDocument
}
