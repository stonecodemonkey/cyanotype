using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// The game's GUI pictures (<c>__core__/graphics/gui-new.png</c>), read from the user's install at run time and cut
/// into nine-slice pieces as the game's styles name them: a position and a corner size; the piece is
/// 2 × corner + 1 square, its middle row and column stretched (docs/toolbar-design.md §1).
/// </summary>
public sealed class GuiSprites
{
    private readonly BitmapSource? _sheet;
    private readonly Dictionary<(int X, int Y), BitmapSource[]> _pieces = [];

    public GuiSprites(FactorioInstall install)
    {
        try
        {
            using var stream = install.Open("__core__/graphics/gui-new.png");
            if (stream is null) return;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            _sheet = image;
        }
        catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException or UnauthorizedAccessException)
        {
            _sheet = null;
        }
    }

    /// <summary>The nine pieces at a position (top-left, top, top-right, left, middle, ...), or null without the file.</summary>
    public BitmapSource[]? NineSlice(int x, int y, int corner = 8)
    {
        if (_sheet is null) return null;
        if (_pieces.TryGetValue((x, y), out var cached)) return cached;
        int[] at = [0, corner, corner + 1];
        int[] size = [corner, 1, corner];
        var pieces = new BitmapSource[9];
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
            {
                var piece = new CroppedBitmap(_sheet, new Int32Rect(x + at[col], y + at[row], size[col], size[row]));
                piece.Freeze();
                pieces[row * 3 + col] = piece;
            }
        return _pieces[(x, y)] = pieces;
    }

    /// <summary>Draws nine pieces to fill a rectangle: the corners as they are, the edges and middle stretched.</summary>
    public static void Draw(DrawingContext dc, BitmapSource[] pieces, Rect r, double corner = 8)
    {
        double[] xs = [r.Left, r.Left + corner, r.Right - corner];
        double[] ws = [corner, Math.Max(0, r.Width - 2 * corner), corner];
        double[] ys = [r.Top, r.Top + corner, r.Bottom - corner];
        double[] hs = [corner, Math.Max(0, r.Height - 2 * corner), corner];
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
                if (ws[col] > 0 && hs[row] > 0)
                    dc.DrawImage(pieces[row * 3 + col], new Rect(xs[col], ys[row], ws[col], hs[row]));
    }
}

/// <summary>
/// One button of the shortcut bar, drawn as the game's <c>shortcut_bar_button</c> (docs/toolbar-design.md §1 and §2.1):
/// a 40 DIP slot (<c>slot_sized_button</c>) and its 36 DIP picture (padding 2). Grey, or blue, red or green by the
/// prototype's <c>style</c>; hovered, clicked, lit (the style's <c>selected_graphical_set</c>, the game's orange) and
/// faint (<c>disabled_graphical_set</c>, its picture's colours inverted, as <c>invert_colors_of_picture_when_disabled</c>).
/// It never takes the keyboard focus, so a click leaves it on the canvas.
/// </summary>
public sealed class ShortcutButton : FrameworkElement
{
    public const double Slot = 40, Padding = 2;

    private readonly GuiSprites? _gui;
    private readonly int _row;           // the style's row in gui-new.png: 744 grey, 760 blue, 776 red, 792 green
    private bool _pressed;
    private ImageSource? _inverted;
    private ImageSource? _invertedOf;

    public ShortcutButton(GuiSprites? gui, string? style)
    {
        _gui = gui;
        _row = style switch { "blue" => 760, "red" => 776, "green" => 792, _ => 744 };
        Width = Height = Slot;
        Focusable = false;
        Cursor = Cursors.Arrow;
        System.Windows.Controls.ToolTipService.SetShowOnDisabled(this, true);
    }

    /// <summary>Its picture, or null while it loads.</summary>
    public Func<double, ImageSource?>? Picture { get; set; }

    /// <summary>A glyph drawn in place of a picture (the designer's own buttons, which the game has no icon for).</summary>
    public string? Glyph { get; set; }

    public event Action? Click;

    public bool Lit
    {
        get => _lit;
        set { if (_lit != value) { _lit = value; InvalidateVisual(); } }
    }
    private bool _lit;

    public bool Faint
    {
        get => _faint;
        set { if (_faint != value) { _faint = value; InvalidateVisual(); } }
    }
    private bool _faint;

    protected override void OnMouseEnter(MouseEventArgs e) => InvalidateVisual();

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        _pressed = false;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_faint) return;
        _pressed = true;
        CaptureMouse();
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        e.Handled = true;
        bool click = _pressed && IsMouseOver;
        _pressed = false;
        ReleaseMouseCapture();
        InvalidateVisual();
        if (click) Click?.Invoke();
    }

    /// <summary>A right click: a planner's button opens its window, as a right click on a planner in the game's quickbar does.</summary>
    public event Action? RightClick;

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        if (RightClick is null || _faint) return;
        e.Handled = true;
        RightClick.Invoke();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var r = new Rect(0, 0, Slot, Slot);
        // The style's columns: default, disabled, hovered, clicked (selected is the clicked picture; hovered while selected, hovered).
        int column = _faint ? 329 : _pressed ? 363 : IsMouseOver ? 346 : _lit ? 363 : 312;
        if (_gui?.NineSlice(column, _row) is { } pieces) GuiSprites.Draw(dc, pieces, r);
        else dc.DrawRectangle(_lit ? Brushes.Orange : Brushes.Gray, null, r);

        double size = Slot - 2 * Padding;
        var inner = new Rect(Padding, Padding, size, size);
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        if (Picture?.Invoke(size * dpi) is { } picture)
        {
            // Faint: inverted, and dimmed to the game's grey (its faint redo in toolbar.png).
            if (_faint) dc.PushOpacity(0.45);
            dc.DrawImage(_faint ? Inverted(picture) : picture, inner);
            if (_faint) dc.Pop();
        }
        else if (Glyph is { } glyph)
        {
            var text = new FormattedText(glyph, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe MDL2 Assets"), 18, _faint ? Brushes.DimGray : Brushes.Black, dpi);
            dc.DrawText(text, new Point((Slot - text.Width) / 2, (Slot - text.Height) / 2));
        }
    }

    /// <summary>The picture with its colours inverted, as the game draws a faint shortcut's.</summary>
    private ImageSource Inverted(ImageSource picture)
    {
        if (ReferenceEquals(_invertedOf, picture) && _inverted is not null) return _inverted;
        _invertedOf = picture;
        if (picture is not BitmapSource source) return _inverted = picture;
        var bgra = new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
        int w = bgra.PixelWidth, h = bgra.PixelHeight, stride = w * 4;
        var pixels = new byte[stride * h];
        bgra.CopyPixels(pixels, stride, 0);
        for (int i = 0; i < pixels.Length; i += 4)
        {
            byte a = pixels[i + 3]; // premultiplied: the inverse of c is a - c
            pixels[i] = (byte)(a - pixels[i]);
            pixels[i + 1] = (byte)(a - pixels[i + 1]);
            pixels[i + 2] = (byte)(a - pixels[i + 2]);
        }
        var result = BitmapSource.Create(w, h, source.DpiX, source.DpiY, PixelFormats.Pbgra32, null, pixels, stride);
        result.Freeze();
        return _inverted = result;
    }
}
