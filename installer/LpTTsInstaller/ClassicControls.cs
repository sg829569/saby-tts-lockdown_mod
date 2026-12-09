using System.Drawing.Drawing2D;

namespace LpTTsSetup;

/// <summary>
/// The exact grey and bevel colours Windows 2000 used. Windows 11 reports a
/// near-white SystemColors.Control, which would make this look modern, so the
/// values are pinned.
/// </summary>
public static class ClassicColors
{
    public static readonly Color Face = Color.FromArgb(212, 208, 200);
    public static readonly Color Light = Color.White;
    public static readonly Color Shadow = Color.FromArgb(128, 128, 128);
    public static readonly Color DarkShadow = Color.FromArgb(64, 64, 64);
    public static readonly Color Text = Color.Black;
    public static readonly Color GrayText = Color.FromArgb(109, 109, 109);
    public static readonly Color Highlight = Color.FromArgb(0, 0, 128);
    public static readonly Color BannerStart = Color.FromArgb(0, 0, 128);
    public static readonly Color BannerEnd = Color.FromArgb(16, 132, 208);
}

/// <summary>
/// A button painted the way Windows 95/98/2000 did it: gray face, 3D bevel,
/// dotted focus rectangle. Visual styles are deliberately ignored so the
/// installer looks the same on every Windows version.
/// </summary>
public sealed class ClassicButton : Button
{
    private bool _pressed;

    public ClassicButton()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        BackColor = ClassicColors.Face;
        ForeColor = ClassicColors.Text;
        Font = new Font("MS Sans Serif", 8.25F);
        Size = new Size(75, 23);
        Cursor = Cursors.Default;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_pressed)
        {
            _pressed = false;
            Invalidate();
        }

        base.OnMouseUp(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (_pressed)
        {
            _pressed = false;
            Invalidate();
        }

        base.OnMouseLeave(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            _pressed = true;
            Invalidate();
        }

        base.OnKeyDown(e);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (_pressed)
        {
            _pressed = false;
            Invalidate();
        }

        base.OnKeyUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = ClientRectangle;
        bool pressed = _pressed && Enabled;

        using (var face = new SolidBrush(Enabled ? ClassicColors.Face : ClassicColors.Face))
        {
            g.FillRectangle(face, r);
        }

        var topLeft = pressed ? ClassicColors.DarkShadow : ClassicColors.Light;
        var bottomRight = pressed ? ClassicColors.Light : ClassicColors.DarkShadow;
        var innerTopLeft = pressed ? ClassicColors.Shadow : ClassicColors.Face;
        var innerBottomRight = pressed ? ClassicColors.Face : ClassicColors.Shadow;

        using (var pen = new Pen(topLeft))
        {
            g.DrawLine(pen, 0, 0, r.Width - 1, 0);
            g.DrawLine(pen, 0, 0, 0, r.Height - 1);
        }

        using (var pen = new Pen(bottomRight))
        {
            g.DrawLine(pen, r.Width - 1, 1, r.Width - 1, r.Height - 1);
            g.DrawLine(pen, 1, r.Height - 1, r.Width - 1, r.Height - 1);
        }

        using (var pen = new Pen(innerTopLeft))
        {
            g.DrawLine(pen, 1, 1, r.Width - 2, 1);
            g.DrawLine(pen, 1, 1, 1, r.Height - 2);
        }

        using (var pen = new Pen(innerBottomRight))
        {
            g.DrawLine(pen, r.Width - 2, 2, r.Width - 2, r.Height - 2);
            g.DrawLine(pen, 2, r.Height - 2, r.Width - 2, r.Height - 2);
        }

        if (Enabled && FindForm()?.AcceptButton == this)
        {
            using var pen = new Pen(ClassicColors.DarkShadow);
            g.DrawRectangle(pen, 3, 3, r.Width - 7, r.Height - 7);
        }

        var textRect = r;
        if (pressed)
        {
            textRect.Offset(1, 1);
        }

        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            Enabled ? ForeColor : ClassicColors.GrayText,
            TextFormatFlags.HorizontalCenter |
            TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis |
            TextFormatFlags.NoPrefix);

        if (Focused && ShowFocusCues)
        {
            ControlPaint.DrawFocusRectangle(
                g,
                new Rectangle(4, 4, r.Width - 9, r.Height - 9),
                ClassicColors.Text,
                ClassicColors.Face);
        }
    }
}

/// <summary>Owner-drawn 13x13 checkbox so it does not pick up Windows 11 styling.</summary>
public sealed class ClassicCheckBox : CheckBox
{
    public ClassicCheckBox()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        AutoSize = true;
        BackColor = ClassicColors.Face;
        ForeColor = ClassicColors.Text;
        Font = new Font("MS Sans Serif", 8.25F);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font);
        return new Size(text.Width + 22, Math.Max(17, text.Height));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int box = 13;
        int top = Math.Max(0, (Height - box) / 2);

        using (var white = new SolidBrush(Enabled ? Color.White : ClassicColors.Face))
        {
            g.FillRectangle(white, 0, top, box, box);
        }

        using (var pen = new Pen(ClassicColors.Shadow))
        {
            g.DrawLine(pen, 0, top, box - 1, top);
            g.DrawLine(pen, 0, top, 0, top + box - 1);
        }

        using (var pen = new Pen(ClassicColors.Light))
        {
            g.DrawLine(pen, box - 1, top + 1, box - 1, top + box - 1);
            g.DrawLine(pen, 1, top + box - 1, box - 1, top + box - 1);
        }

        using (var pen = new Pen(ClassicColors.DarkShadow))
        {
            g.DrawLine(pen, 1, top + 1, box - 2, top + 1);
            g.DrawLine(pen, 1, top + 1, 1, top + box - 2);
        }

        if (Checked)
        {
            using var pen = new Pen(Enabled ? ClassicColors.Text : ClassicColors.GrayText, 2f);
            g.DrawLine(pen, 3, top + 7, 6, top + 10);
            g.DrawLine(pen, 6, top + 10, 10, top + 3);
        }

        var textRect = new Rectangle(box + 6, 0, Width - box - 6, Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            Enabled ? ForeColor : ClassicColors.GrayText,
            TextFormatFlags.Left |
            TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis |
            TextFormatFlags.NoPrefix);

        if (Focused && ShowFocusCues)
        {
            ControlPaint.DrawFocusRectangle(
                g,
                new Rectangle(textRect.X, 1, Math.Min(textRect.Width, TextRenderer.MeasureText(Text, Font).Width + 2), Height - 2),
                ClassicColors.Text,
                ClassicColors.Face);
        }
    }
}

/// <summary>
/// The blue segmented progress bar of Windows 95/2000. Marquee mode moves a
/// block of filled cells the way old installers did while copying files.
/// </summary>
public sealed class ClassicProgress : Control
{
    private readonly System.Windows.Forms.Timer _timer;
    private int _value;
    private int _offset;
    private bool _marquee;

    public ClassicProgress()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        Height = 18;
        BackColor = Color.White;

        _timer = new System.Windows.Forms.Timer { Interval = 110 };
        _timer.Tick += (_, _) =>
        {
            _offset++;
            Invalidate();
        };
    }

    public int Value
    {
        get => _value;
        set
        {
            _value = Math.Clamp(value, 0, 100);
            Invalidate();
        }
    }

    public void Start()
    {
        _marquee = true;
        _timer.Start();
        Invalidate();
    }

    public void Stop()
    {
        _timer.Stop();
        _marquee = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = ClientRectangle;

        // Sunken 3D frame.
        using (var pen = new Pen(ClassicColors.DarkShadow))
        {
            g.DrawLine(pen, 0, 0, r.Width - 1, 0);
            g.DrawLine(pen, 0, 0, 0, r.Height - 1);
        }

        using (var pen = new Pen(ClassicColors.Light))
        {
            g.DrawLine(pen, r.Width - 1, 1, r.Width - 1, r.Height - 1);
            g.DrawLine(pen, 1, r.Height - 1, r.Width - 1, r.Height - 1);
        }

        using (var pen = new Pen(ClassicColors.Shadow))
        {
            g.DrawLine(pen, 1, 1, r.Width - 2, 1);
            g.DrawLine(pen, 1, 1, 1, r.Height - 2);
        }

        using (var pen = new Pen(ClassicColors.Face))
        {
            g.DrawLine(pen, r.Width - 2, 2, r.Width - 2, r.Height - 2);
            g.DrawLine(pen, 2, r.Height - 2, r.Width - 2, r.Height - 2);
        }

        var inner = new Rectangle(3, 3, r.Width - 6, r.Height - 6);
        if (inner.Width <= 0 || inner.Height <= 0)
        {
            return;
        }

        using (var white = new SolidBrush(Color.White))
        {
            g.FillRectangle(white, inner);
        }

        int blocks = Math.Max(8, inner.Width / 9);
        int gap = 1;
        int blockWidth = Math.Max(2, (inner.Width - (blocks - 1) * gap) / blocks);
        int filled;
        int start = 0;

        if (_marquee)
        {
            filled = Math.Max(3, blocks / 6);
            start = _offset % Math.Max(1, blocks - filled);
        }
        else
        {
            filled = _value * blocks / 100;
        }

        using var blue = new SolidBrush(ClassicColors.Highlight);
        for (int i = 0; i < filled; i++)
        {
            int x = inner.X + (start + i) * (blockWidth + gap);
            if (x + blockWidth > inner.Right)
            {
                break;
            }

            g.FillRectangle(blue, x, inner.Y, blockWidth, inner.Height);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Stop();
            _timer.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>A white panel with a sunken 3D border, used for the readme box.</summary>
public sealed class SunkenPanel : Panel
{
    public SunkenPanel()
    {
        BackColor = Color.White;
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        var g = e.Graphics;
        var r = ClientRectangle;

        using (var pen = new Pen(ClassicColors.Shadow))
        {
            g.DrawLine(pen, 0, 0, r.Width - 1, 0);
            g.DrawLine(pen, 0, 0, 0, r.Height - 1);
        }

        using (var pen = new Pen(ClassicColors.Light))
        {
            g.DrawLine(pen, r.Width - 1, 1, r.Width - 1, r.Height - 1);
            g.DrawLine(pen, 1, r.Height - 1, r.Width - 1, r.Height - 1);
        }

        using (var pen = new Pen(ClassicColors.DarkShadow))
        {
            g.DrawLine(pen, 1, 1, r.Width - 2, 1);
            g.DrawLine(pen, 1, 1, 1, r.Height - 2);
        }
    }
}

/// <summary>Etched separator line, like the ones between installer sections.</summary>
public sealed class EtchedLine : Control
{
    public EtchedLine()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = 2;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var r = ClientRectangle;
        using var dark = new Pen(ClassicColors.Shadow);
        using var light = new Pen(ClassicColors.Light);
        e.Graphics.DrawLine(dark, 0, 0, r.Width, 0);
        e.Graphics.DrawLine(light, 0, 1, r.Width, 1);
    }
}

/// <summary>
/// The blue setup banner: a navy-to-teal gradient, a small beveled logo tile
/// and two lines of white text, exactly the layout of a 2000-era wizard.
/// </summary>
public sealed class BannerPanel : Panel
{
    private readonly Font _titleFont = new("MS Sans Serif", 12F, FontStyle.Bold);
    private readonly Font _subtitleFont = new("MS Sans Serif", 8.25F);

    public BannerPanel()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        BackColor = ClassicColors.BannerStart;
    }

    public string Title { get; set; } = string.Empty;

    public string Subtitle
    {
        get => _subtitle;
        set
        {
            _subtitle = value;
            Invalidate();
        }
    }

    private string _subtitle = string.Empty;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = ClientRectangle;

        using (var brush = new LinearGradientBrush(
                   r, ClassicColors.BannerStart, ClassicColors.BannerEnd, LinearGradientMode.Horizontal))
        {
            g.FillRectangle(brush, r);
        }

        // Small white logo tile with a bevel, the classic setup look.
        var logo = new Rectangle(14, (r.Height - 34) / 2, 34, 34);
        using (var white = new SolidBrush(Color.White))
        {
            g.FillRectangle(white, logo);
        }

        using (var pen = new Pen(ClassicColors.Light))
        {
            g.DrawLine(pen, logo.Left, logo.Top, logo.Right - 1, logo.Top);
            g.DrawLine(pen, logo.Left, logo.Top, logo.Left, logo.Bottom - 1);
        }

        using (var pen = new Pen(ClassicColors.DarkShadow))
        {
            g.DrawLine(pen, logo.Right - 1, logo.Top + 1, logo.Right - 1, logo.Bottom - 1);
            g.DrawLine(pen, logo.Left + 1, logo.Bottom - 1, logo.Right - 1, logo.Bottom - 1);
        }

        TextRenderer.DrawText(
            g,
            "jr",
            new Font("MS Sans Serif", 14F, FontStyle.Bold),
            logo,
            ClassicColors.Highlight,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        var textLeft = logo.Right + 12;
        TextRenderer.DrawText(
            g,
            Title,
            _titleFont,
            new Rectangle(textLeft, 9, r.Width - textLeft - 10, 22),
            Color.White,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

        TextRenderer.DrawText(
            g,
            _subtitle,
            _subtitleFont,
            new Rectangle(textLeft, 32, r.Width - textLeft - 10, 18),
            Color.FromArgb(215, 228, 245),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
            _subtitleFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
