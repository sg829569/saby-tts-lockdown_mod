using System.Media;
using System.Runtime.InteropServices;

namespace LpTTs;

public sealed class MainForm : Form
{
    private readonly TtsController _controller;
    private readonly AppSettings _settings;
    private readonly object _settingsLock;

    private readonly TextBox _text;
    private readonly ComboBox _voices;
    private readonly TrackBar _rate;
    private readonly TrackBar _volume;
    private readonly Label _rateValue;
    private readonly Label _volumeValue;
    private readonly CheckBox _playLocally;
    private readonly CheckBox _monitor;
    private readonly ComboBox _output;
    private readonly Button _routeTest;
    private readonly List<OutputChoice> _outputChoices = new();
    private bool _loadingOutputs;
    private bool _loadingVoices;
    private readonly CheckBox _closeToTray;
    private readonly Button _speak;
    private readonly Button _stop;
    private readonly Button _clear;
    private readonly Button _refresh;
    private readonly StatusStrip _strip;
    private readonly ToolStripStatusLabel _statusLabel;
    private readonly ToolStripStatusLabel _queueLabel;
    private readonly ToolStripStatusLabel _hookLabel;
    private readonly System.Windows.Forms.Timer _timer;

    private readonly NotifyIcon _tray;
    private ToolStripMenuItem? _hideWindowItem;
    private ToolStripMenuItem? _hideOverlayItem;

    private SpeechService _service => _controller.Service;

    private bool _exitRequested;
    private bool _balloonShown;
    private bool _gameBalloonShown;
    private bool _autoHiddenForGame;

    /// <summary>Start hidden in the tray with only the overlay panel visible.</summary>
    public bool StartInOverlay { get; set; }

    public MainForm(TtsController controller)
    {
        _controller = controller;
        _settings = controller.Settings;
        _settingsLock = controller.SyncRoot;

        Text = "Lockdown Protocol TTS";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(640, 560);
        Size = new Size(760, 640);
        Font = new Font("Segoe UI", 9F);
        Icon = SystemIcons.Application;

        _text = new TextBox
        {
            Multiline = true,
            Dock = DockStyle.Fill,
            AcceptsReturn = true,
            ScrollBars = ScrollBars.Vertical,
            MaxLength = 4000,
            Font = new Font("Segoe UI", 11F),
            PlaceholderText = "Type what should be spoken...",
            Margin = new Padding(10, 10, 10, 0),
        };

        _voices = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(0, 5, 8, 3),
        };
        _voices.SelectedIndexChanged += (_, _) => OnVoiceChanged();

        _refresh = new Button
        {
            Text = "Refresh",
            AutoSize = true,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(0, 4, 0, 3),
        };
        _refresh.Click += (_, _) => LoadVoices();

        _rate = new TrackBar
        {
            Minimum = -10,
            Maximum = 10,
            TickFrequency = 1,
            SmallChange = 1,
            LargeChange = 5,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 2, 8, 2),
        };
        _rate.Value = Math.Clamp(_settings.Rate, _rate.Minimum, _rate.Maximum);
        _rate.Scroll += (_, _) => OnRateChanged();

        _rateValue = ValueLabel();

        _volume = new TrackBar
        {
            Minimum = 0,
            Maximum = 100,
            TickFrequency = 10,
            SmallChange = 5,
            LargeChange = 10,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 2, 8, 2),
        };
        _volume.Value = Math.Clamp(_settings.Volume, _volume.Minimum, _volume.Maximum);
        _volume.Scroll += (_, _) => OnVolumeChanged();

        _volumeValue = ValueLabel();

        _playLocally = new CheckBox
        {
            Text = "Play audio",
            Checked = _settings.PlayLocally,
            AutoSize = true,
            Margin = new Padding(0, 4, 18, 0),
        };
        _playLocally.CheckedChanged += (_, _) => OnPlayLocallyChanged();

        _output = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(0, 5, 8, 3),
        };
        _output.SelectedIndexChanged += (_, _) => OnOutputChanged();

        _monitor = new CheckBox
        {
            Text = "Also hear it on speakers",
            AutoSize = true,
            Margin = new Padding(0, 4, 18, 0),
        };
        _monitor.CheckedChanged += (_, _) => OnMonitorChanged();

        var outputTip = new ToolTip();
        outputTip.SetToolTip(
            _output,
            "Pick the voice changer's virtual playback device (for example 'Dummy Output (Voicemod)'). " +
            "Anything played there is heard as microphone input by the game.");
        outputTip.SetToolTip(
            _monitor,
            "Play the speech on the normal speakers as well, so you can hear what the game hears.");
        outputTip.SetToolTip(
            _playLocally,
            "Master switch. When off, no audio is produced at all - neither into the virtual mic nor on the speakers.");

        _routeTest = new Button
        {
            Text = "Test route",
            Size = new Size(96, 34),
            Margin = new Padding(0, 8, 8, 0),
        };
        _routeTest.Click += (_, _) => RunRouteTest();

        _speak = new Button
        {
            Text = "Speak",
            Size = new Size(110, 34),
            Margin = new Padding(0, 8, 8, 0),
        };
        _speak.Click += (_, _) => Speak();

        _stop = new Button
        {
            Text = "Stop",
            Size = new Size(90, 34),
            Margin = new Padding(0, 8, 8, 0),
        };
        _stop.Click += (_, _) => _service!.Stop();

        _clear = new Button
        {
            Text = "Clear",
            Size = new Size(90, 34),
            Margin = new Padding(0, 8, 8, 0),
        };
        _clear.Click += (_, _) => _text.Clear();

        _closeToTray = new CheckBox
        {
            Text = "Close to tray",
            Checked = _settings.CloseToTray,
            AutoSize = true,
            Margin = new Padding(8, 14, 0, 0),
        };
        _closeToTray.CheckedChanged += (_, _) =>
        {
            lock (_settingsLock)
            {
                _settings.CloseToTray = _closeToTray.Checked;
            }
        };

        _statusLabel = new ToolStripStatusLabel("Idle")
        {
            AutoSize = false,
            Width = 160,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        _queueLabel = new ToolStripStatusLabel("Queue: 0")
        {
            AutoSize = false,
            Width = 100,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        _hookLabel = new ToolStripStatusLabel("Out: automatic")
        {
            Spring = true,
            TextAlign = ContentAlignment.MiddleRight,
        };

        _strip = new StatusStrip
        {
            SizingGrip = false,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Control,
        };
        _strip.Items.AddRange(new ToolStripItem[] { _statusLabel, _queueLabel, _hookLabel });

        var grid = BuildOptionsGrid();
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(0),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 280));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(_text, 0, 0);
        root.Controls.Add(grid, 0, 1);
        root.Controls.Add(_strip, 0, 2);

        Controls.Add(root);

        _tray = BuildTrayIcon();

        _timer = new System.Windows.Forms.Timer { Interval = 250 };
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();

        LoadVoices();
        LoadOutputs();
        UpdateRateLabel();
        UpdateVolumeLabel();

        // Persist once so stale settings (for example the old
        // "Microsoft David Desktop" voice name) are rewritten on startup.
        PersistSettings();

        _text.KeyDown += OnTextKeyDown;

        FormClosing += OnFormClosing;
        FormClosed += OnFormClosed;
        Resize += OnResized;
        _controller.GameChanged += OnGameChanged;
        Shown += (_, _) =>
        {
            if (StartInOverlay)
            {
                HideToTray();
            }
            else
            {
                _text.Focus();
            }
        };
    }

    private static Label ValueLabel() => new()
    {
        AutoSize = false,
        Width = 56,
        Height = 24,
        TextAlign = ContentAlignment.MiddleLeft,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 10, 0, 0),
    };

    private static Label Caption(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 10, 8, 0),
    };

    private TableLayoutPanel BuildOptionsGrid()
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 7,
            Margin = new Padding(10, 0, 10, 0),
            Padding = new Padding(0),
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64));
        for (int i = 0; i < 7; i++)
        {
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        grid.Controls.Add(Caption("Voice"), 0, 0);
        grid.Controls.Add(_voices, 1, 0);
        grid.Controls.Add(_refresh, 2, 0);

        grid.Controls.Add(Caption("Rate"), 0, 1);
        grid.Controls.Add(_rate, 1, 1);
        grid.Controls.Add(_rateValue, 2, 1);

        grid.Controls.Add(Caption("Volume"), 0, 2);
        grid.Controls.Add(_volume, 1, 2);
        grid.Controls.Add(_volumeValue, 2, 2);

        grid.Controls.Add(Caption("Output"), 0, 3);
        grid.Controls.Add(_output, 1, 3);
        grid.SetColumnSpan(_output, 2);

        var checks = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 2, 0, 0),
        };
        checks.Controls.Add(_playLocally);
        checks.Controls.Add(_monitor);
        grid.Controls.Add(checks, 0, 4);
        grid.SetColumnSpan(checks, 3);

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
        };
        buttons.Controls.Add(_speak);
        buttons.Controls.Add(_stop);
        buttons.Controls.Add(_clear);
        buttons.Controls.Add(_routeTest);
        buttons.Controls.Add(_closeToTray);
        grid.Controls.Add(buttons, 0, 5);
        grid.SetColumnSpan(buttons, 3);

        var hint = new Label
        {
            Text = "Tip: a voice-changer output feeds the game mic. Ctrl+Enter speaks; F8 in game or Ctrl+Alt+T toggles the panel.",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 6, 0, 0),
        };
        grid.Controls.Add(hint, 0, 6);
        grid.SetColumnSpan(hint, 3);

        return grid;
    }

    private NotifyIcon BuildTrayIcon()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open", null, (_, _) => RestoreFromTray());
        menu.Items.Add("Show TTS overlay", null, (_, _) => _controller.RequestOverlayToggle());
        menu.Items.Add(new ToolStripSeparator());

        _hideWindowItem = new ToolStripMenuItem("Hide window when game starts")
        {
            Checked = _settings.HideWindowOnGame,
            CheckOnClick = true,
        };
        _hideWindowItem.CheckedChanged += (_, _) =>
        {
            lock (_settingsLock)
            {
                _settings.HideWindowOnGame = _hideWindowItem.Checked;
                _settings.Save();
            }
        };
        menu.Items.Add(_hideWindowItem);

        _hideOverlayItem = new ToolStripMenuItem("Hide panel when game starts")
        {
            Checked = _settings.HideOverlayOnGame,
            CheckOnClick = true,
        };
        _hideOverlayItem.CheckedChanged += (_, _) =>
        {
            lock (_settingsLock)
            {
                _settings.HideOverlayOnGame = _hideOverlayItem.Checked;
                _settings.Save();
            }
        };
        menu.Items.Add(_hideOverlayItem);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) =>
        {
            _exitRequested = true;
            Close();
        });

        var tray = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "Lockdown Protocol TTS",
            Visible = true,
            ContextMenuStrip = menu,
        };
        tray.DoubleClick += (_, _) => RestoreFromTray();
        return tray;
    }

    private void LoadVoices()
    {
        _loadingVoices = true;
        try
        {
            var voices = TtsEngine.GetVoices();
            _voices.BeginUpdate();
            _voices.Items.Clear();
            foreach (var voice in voices)
            {
                _voices.Items.Add(voice);
            }
            _voices.EndUpdate();

            string? wanted;
            lock (_settingsLock)
            {
                wanted = _settings.Voice;
            }

            // ResolveVoice falls back to Katja, so an unknown saved name still
            // lands on the preferred default instead of the first list entry.
            var target = TtsEngine.ResolveVoice(wanted);
            int index = target is null ? -1 : _voices.FindStringExact(target);

            if (index < 0 && !string.IsNullOrWhiteSpace(wanted))
            {
                index = _voices.FindString(wanted);
            }

            if (index < 0 && target is not null)
            {
                index = _voices.FindStringExact(target);
            }

            if (index >= 0)
            {
                _voices.SelectedIndex = index;
            }

            if (_voices.SelectedIndex < 0 && _voices.Items.Count > 0)
            {
                _voices.SelectedIndex = 0;
            }

            if (_voices.Items.Count == 0)
            {
                _statusLabel.Text = "No speech voices found";
            }
        }
        finally
        {
            _loadingVoices = false;
        }
    }

    private void OnVoiceChanged()
    {
        if (_loadingVoices || _voices.SelectedItem is not string voice)
        {
            return;
        }

        lock (_settingsLock)
        {
            _settings.Voice = voice;
        }
    }

    private void LoadOutputs()
    {
        _loadingOutputs = true;
        try
        {
            _outputChoices.Clear();
            _outputChoices.Add(new OutputChoice("Automatic (voice changer if detected)", null));
            _outputChoices.Add(new OutputChoice("Speakers (system default)", string.Empty));

            foreach (var endpoint in AudioRoute.RenderEndpoints())
            {
                var label = endpoint.Name;
                if (endpoint.IsDefault)
                {
                    label += "  [default]";
                }
                else if (endpoint.IsDefaultComms)
                {
                    label += "  [default comms]";
                }

                if (AudioRoute.IsVirtualFeeder(endpoint.Name))
                {
                    label += "  [virtual mic]";
                }

                _outputChoices.Add(new OutputChoice(label, endpoint.Id));
            }

            _output.BeginUpdate();
            _output.Items.Clear();
            foreach (var choice in _outputChoices)
            {
                _output.Items.Add(choice);
            }
            _output.EndUpdate();

            string? saved;
            lock (_settingsLock)
            {
                saved = _settings.OutputDeviceId;
            }

            int index = _outputChoices.FindIndex(
                c => string.Equals(c.Id, saved, StringComparison.OrdinalIgnoreCase));

            if (index < 0)
            {
                // Saved endpoint is gone: fall back to plain speakers rather
                // than silently routing into some other device.
                index = saved is null ? 0 : 1;
            }

            _output.SelectedIndex = index;

            lock (_settingsLock)
            {
                _monitor.Checked = _settings.MonitorLocally;
            }
        }
        finally
        {
            _loadingOutputs = false;
        }

        UpdateMonitorEnabled();
    }

    private void OnOutputChanged()
    {
        if (_loadingOutputs || _output.SelectedItem is not OutputChoice choice)
        {
            return;
        }

        lock (_settingsLock)
        {
            _settings.OutputDeviceId = choice.Id;
            _settings.OutputDeviceName = string.IsNullOrEmpty(choice.Id) ? null : choice.Label;
        }

        UpdateMonitorEnabled();
        _controller.InvalidateRoute();
        PersistSettings();
    }

    private void OnMonitorChanged()
    {
        if (_loadingOutputs)
        {
            return;
        }

        lock (_settingsLock)
        {
            _settings.MonitorLocally = _monitor.Checked;
        }

        PersistSettings();
    }

    private void UpdateMonitorEnabled()
    {
        // Automatic may resolve to a virtual mic, so monitoring is meaningful
        // there too; only plain "Speakers" has nothing to monitor.
        _monitor.Enabled = _output.SelectedItem is OutputChoice { Id: not "" };
    }

    private void OnRateChanged()
    {
        lock (_settingsLock)
        {
            _settings.Rate = _rate.Value;
        }
        UpdateRateLabel();
    }

    private void OnVolumeChanged()
    {
        lock (_settingsLock)
        {
            _settings.Volume = _volume.Value;
        }
        UpdateVolumeLabel();
    }

    private void UpdateRateLabel() => _rateValue.Text = _rate.Value.ToString();

    private void UpdateVolumeLabel() => _volumeValue.Text = _volume.Value + "%";

    private void OnPlayLocallyChanged()
    {
        lock (_settingsLock)
        {
            _settings.PlayLocally = _playLocally.Checked;
        }
    }

    private void RunRouteTest()
    {
        _routeTest.Enabled = false;
        _statusLabel.Text = "Testing output route...";

        Task.Run(AudioRoute.SelfTest).ContinueWith(task =>
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            BeginInvoke(new Action(() =>
            {
                _routeTest.Enabled = true;

                var report = task.IsFaulted
                    ? "Route test failed: " + task.Exception?.GetBaseException().Message
                    : task.Result;

                _statusLabel.Text = report.Split('\n')[0].Trim();
                MessageBox.Show(this, report, "Audio route test", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }));
        });
    }

    private void Speak()
    {
        var text = _text.Text.Trim();
        if (text.Length == 0)
        {
            SystemSounds.Beep.Play();
            return;
        }

        _service.Enqueue(Snapshot(text));
        PersistSettings();
    }

    private SpeakRequest Snapshot(string text) => _controller.Snapshot(text);

    private void PersistSettings()
    {
        lock (_settingsLock)
        {
            _settings.Save();
        }
    }

    private void OnTextKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            Speak();
        }
    }

    private void OnTick()
    {
        if (!string.IsNullOrEmpty(_service.LastError))
        {
            _statusLabel.Text = "Error: " + OneLine(_service.LastError);
        }
        else if (_service.IsSpeaking)
        {
            _statusLabel.Text = "Speaking...";
        }
        else if (_service.QueuedCount > 0)
        {
            _statusLabel.Text = "Starting...";
        }
        else
        {
            _statusLabel.Text = "Idle";
        }

        _queueLabel.Text = "Queue: " + _service.QueuedCount;

        var route = _controller.RouteDescription;
        _hookLabel.Text = "Out: " + route;

        // The controller publishes status.txt on its own timer, so it keeps
        // updating while this window is hidden in the tray.
    }

    private static string OneLine(string value) =>
        value.Replace('\r', ' ').Replace('\n', ' ');

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_exitRequested &&
            _closeToTray.Checked &&
            e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        PersistSettings();
    }

    private void OnFormClosed(object? sender, FormClosedEventArgs e)
    {
        _timer.Stop();

        // The controller owns the queue, watcher and audio sink; Program
        // disposes it after both windows have closed.

        _tray.Visible = false;
        _tray.Dispose();
    }

    private void OnResized(object? sender, EventArgs e)
    {
        if (WindowState == FormWindowState.Minimized && _closeToTray.Checked)
        {
            HideToTray();
        }
    }

    private void HideToTray(bool balloon = true)
    {
        bool wasVisible = Visible;
        Hide();
        ShowInTaskbar = false;

        // No UI is visible, so stop redrawing labels. The controller keeps the
        // queue and status.txt alive on its own.
        _timer.Stop();
        MemoryTrim.Trim();

        if (balloon && wasVisible && !_balloonShown)
        {
            _balloonShown = true;
            _tray.ShowBalloonTip(
                1500,
                "Lockdown Protocol TTS",
                "Still running in the tray. The in-game panel queues text here.",
                ToolTipIcon.Info);
        }
    }

    /// <summary>
    /// Hides the windows the user asked to hide while the game is running.
    /// Called from the controller's process poll, so it hops to the UI thread.
    /// </summary>
    private void OnGameChanged(bool running)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        if (InvokeRequired)
        {
            try
            {
                BeginInvoke(new Action<bool>(OnGameChanged), running);
            }
            catch (InvalidOperationException)
            {
                // Window is shutting down.
            }

            return;
        }

        if (!running)
        {
            // Only reopen a window that this feature hid; a window the user
            // closed to the tray on purpose stays there.
            if (_autoHiddenForGame)
            {
                RestoreFromTray();
            }

            return;
        }

        bool hideWindow, hideOverlay;
        lock (_settingsLock)
        {
            hideWindow = _settings.HideWindowOnGame;
            hideOverlay = _settings.HideOverlayOnGame;
        }

        if (!hideWindow && !hideOverlay)
        {
            return;
        }

        if (hideWindow && Visible)
        {
            HideToTray(balloon: false);
            _autoHiddenForGame = true;
        }

        if (hideOverlay)
        {
            _controller.RequestOverlayHide();
        }

        if (!_gameBalloonShown)
        {
            _gameBalloonShown = true;
            _tray.ShowBalloonTip(
                2000,
                "Lockdown Protocol TTS",
                "Game detected. Press F8 in game or Ctrl+Alt+T anywhere to show the TTS panel.",
                ToolTipIcon.Info);
        }
    }

    private void RestoreFromTray()
    {
        _autoHiddenForGame = false;
        ShowInTaskbar = true;
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        _timer.Start();
        _text.Focus();
    }

    // ---- overlay toggle hotkey (Ctrl+Alt+T) -------------------------------

    private const int HotkeyId = 0x4C50;
    private const int WmHotkey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModNoRepeat = 0x4000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        RegisterHotKey(Handle, HotkeyId, ModControl | ModAlt | ModNoRepeat, (uint)Keys.T);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        UnregisterHotKey(Handle, HotkeyId);
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey && m.WParam.ToInt32() == HotkeyId)
        {
            _controller.RequestOverlayToggle();
            return;
        }

        base.WndProc(ref m);
    }

    private sealed class OutputChoice
    {
        public OutputChoice(string label, string? id)
        {
            Label = label;
            Id = id;
        }

        public string Label { get; }

        /// <summary>null = automatic, "" = system default, otherwise endpoint id.</summary>
        public string? Id { get; }

        public override string ToString() => Label;
    }
}
