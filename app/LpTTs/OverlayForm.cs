namespace LpTTs;

/// <summary>
/// Compact always-on-top TTS panel drawn by this app instead of by the game.
///
/// The in-game UE4SS mod only sends commands (F8 toggles this window, console
/// text is queued). Nothing inside the game process renders ImGui, so the mod
/// cannot collide with other overlays such as DexPatch or jrGUI.
/// </summary>
public sealed class OverlayForm : Form
{
    private const int DefaultWidth = 560;
    private const int DefaultHeight = 240;

    private static readonly Color Background = Color.FromArgb(24, 24, 28);
    private static readonly Color PanelColor = Color.FromArgb(36, 36, 42);
    private static readonly Color Accent = Color.FromArgb(88, 166, 255);
    private static readonly Color Subtle = Color.FromArgb(150, 150, 160);

    private readonly TtsController _controller;
    private readonly TextBox _text;
    private readonly Button _speak;
    private readonly Button _stop;
    private readonly Button _hide;
    private readonly Label _status;
    private readonly Label _hint;
    private readonly Panel _header;
    private readonly System.Windows.Forms.Timer _timer;
    private string _lastStatus = string.Empty;
    private string _lastHint = string.Empty;

    private bool _dragging;
    private Point _dragOrigin;

    public OverlayForm(TtsController controller)
    {
        _controller = controller;

        Text = "LP TTS";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        MinimizeBox = false;
        MaximizeBox = false;
        KeyPreview = true;
        BackColor = Background;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5F);
        Size = new Size(DefaultWidth, DefaultHeight);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

        _header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 28,
            BackColor = PanelColor,
            Cursor = Cursors.SizeAll,
        };
        _header.MouseDown += OnHeaderMouseDown;
        _header.MouseMove += OnHeaderMouseMove;
        _header.MouseUp += (_, _) => EndDrag();

        var title = new Label
        {
            Text = "Lockdown Protocol TTS",
            AutoSize = true,
            ForeColor = Accent,
            BackColor = Color.Transparent,
            Location = new Point(10, 5),
        };
        title.MouseDown += OnHeaderMouseDown;
        title.MouseMove += OnHeaderMouseMove;
        title.MouseUp += (_, _) => EndDrag();
        _header.Controls.Add(title);

        _text = new TextBox
        {
            Multiline = true,
            AcceptsReturn = true,
            ScrollBars = ScrollBars.Vertical,
            MaxLength = 4000,
            BackColor = Color.FromArgb(44, 44, 52),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 10.5F),
            Location = new Point(12, 38),
            Size = new Size(DefaultWidth - 24, 96),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        _text.KeyDown += OnTextKeyDown;

        _speak = MakeButton("Speak", Accent, Color.Black);
        _speak.Location = new Point(12, 144);
        _speak.Click += (_, _) => Speak();

        _stop = MakeButton("Stop", PanelColor, Color.White);
        _stop.Location = new Point(112, 144);
        _stop.Click += (_, _) => _controller.Stop();

        _hide = MakeButton("Hide", PanelColor, Color.White);
        _hide.Location = new Point(202, 144);
        _hide.Click += (_, _) => HideOverlay();

        _status = new Label
        {
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Subtle,
            BackColor = Color.Transparent,
            Location = new Point(292, 144),
            Size = new Size(DefaultWidth - 304, 30),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Text = "Idle",
        };

        _hint = new Label
        {
            AutoSize = false,
            ForeColor = Subtle,
            BackColor = Color.Transparent,
            Location = new Point(12, 184),
            Size = new Size(DefaultWidth - 24, 22),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Text = "Ctrl+Enter speaks.  Ctrl+Alt+T or the game's F8 shows/hides this panel.",
        };

        Controls.AddRange(new Control[] { _header, _text, _speak, _stop, _hide, _status, _hint });

        _timer = new System.Windows.Forms.Timer { Interval = 500 };
        _timer.Tick += (_, _) => RefreshStatus();

        Load += (_, _) => RestorePosition();
        FormClosing += OnFormClosing;
        KeyDown += OnFormKeyDown;
    }

    /// <summary>Set while the app is shutting down so Close() actually closes.</summary>
    public bool AllowClose { get; set; }

    public void Toggle()
    {
        if (Visible)
        {
            HideOverlay();
        }
        else
        {
            ShowOverlay();
        }
    }

    public void ShowOverlay()
    {
        if (!Visible)
        {
            RestorePosition();
            Show();
            _timer.Start();
        }

        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        TopMost = true;
        BringToFront();
        Activate();
        _text.Focus();
        RefreshStatus();
    }

    public void HideOverlay()
    {
        _timer.Stop();
        SavePosition();
        Hide();

        // The panel is idle in the background while the game runs; give the
        // working set back instead of holding pages the speech runtime touched.
        MemoryTrim.Trim();
    }

    private static Button MakeButton(string text, Color back, Color fore) => new()
    {
        Text = text,
        Size = new Size(92, 30),
        FlatStyle = FlatStyle.Flat,
        BackColor = back,
        ForeColor = fore,
        FlatAppearance = { BorderColor = Color.FromArgb(70, 70, 80) },
        TabStop = false,
    };

    private void Speak()
    {
        var text = _text.Text.Trim();
        if (text.Length == 0)
        {
            return;
        }

        _controller.Speak(text);
        _text.Clear();
        RefreshStatus();
    }

    private void OnTextKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            Speak();
        }
    }

    private void OnFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            e.SuppressKeyPress = true;
            HideOverlay();
        }
    }

    private void RefreshStatus()
    {
        var service = _controller.Service;
        string state;

        if (!string.IsNullOrEmpty(service.LastError))
        {
            state = "Error: " + OneLine(service.LastError);
        }
        else if (service.IsSpeaking)
        {
            state = "Speaking...";
        }
        else if (service.QueuedCount > 0)
        {
            state = "Queued: " + service.QueuedCount;
        }
        else
        {
            state = "Idle";
        }

        if (!string.Equals(state, _lastStatus, StringComparison.Ordinal))
        {
            _lastStatus = state;
            _status.Text = state;
            _status.ForeColor = service.LastError.Length > 0 ? Color.FromArgb(255, 140, 140) : Subtle;
        }

        var route = _controller.RouteDescription;
        var hint = $"Out: {route}   |   Ctrl+Enter speaks, F8 toggles this panel";
        if (!string.Equals(hint, _lastHint, StringComparison.Ordinal))
        {
            _lastHint = hint;
            _hint.Text = hint;
        }
    }

    private static string OneLine(string value) =>
        value.Replace('\r', ' ').Replace('\n', ' ').Trim();

    private void OnHeaderMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        _dragging = true;
        _dragOrigin = new Point(e.X, e.Y);
    }

    private void OnHeaderMouseMove(object? sender, MouseEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        var screen = PointToScreen(new Point(e.X, e.Y));
        Location = new Point(screen.X - _dragOrigin.X, screen.Y - _dragOrigin.Y);
    }

    private void EndDrag()
    {
        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        SavePosition();
    }

    private void RestorePosition()
    {
        int? savedX, savedY;
        lock (_controller.SyncRoot)
        {
            savedX = _controller.Settings.OverlayX;
            savedY = _controller.Settings.OverlayY;
        }

        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);

        if (savedX.HasValue && savedY.HasValue)
        {
            var candidate = new Rectangle(savedX.Value, savedY.Value, Width, Height);
            if (Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(candidate)))
            {
                Location = candidate.Location;
                return;
            }
        }

        Location = new Point(
            area.Left + (area.Width - Width) / 2,
            area.Bottom - Height - 80);
    }

    private void SavePosition()
    {
        lock (_controller.SyncRoot)
        {
            _controller.Settings.OverlayX = Location.X;
            _controller.Settings.OverlayY = Location.Y;
        }

        _controller.Save();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (AllowClose)
        {
            return;
        }

        e.Cancel = true;
        HideOverlay();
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
