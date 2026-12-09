namespace LpTTsSetup;

/// <summary>
/// A four-page setup wizard with the grey, beveled look of an installer from
/// 2000-2008. Welcome -> folder/options -> copying files -> finished.
/// </summary>
public sealed class SetupForm : Form
{
    private static readonly Color ErrorColor = Color.FromArgb(170, 0, 0);
    private static readonly Color OkColor = Color.FromArgb(0, 110, 0);

    private readonly InstallerEngine _engine = new();

    private readonly BannerPanel _banner;
    private readonly Panel[] _pages;
    private readonly ClassicButton _back;
    private readonly ClassicButton _next;
    private readonly ClassicButton _cancel;
    private readonly Label _statusBar;

    // Page 0 - welcome.
    private readonly Label _installedLabel;
    private readonly ClassicCheckBox _removeSettings;
    private readonly ClassicButton _remove;

    // Page 1 - folder and options.
    private readonly TextBox _gamePath;
    private readonly ClassicButton _browse;
    private readonly Label _hint;
    private readonly Label _desktopPath;
    private readonly ClassicCheckBox _launch;
    private readonly ClassicCheckBox _installUe4ss;
    private readonly Label _optionsNote;

    // Page 2 - progress.
    private readonly ClassicProgress _bar;
    private readonly Label _copyStatus;
    private readonly TextBox _log;

    // Page 3 - finished.
    private readonly Label _finishTitle;
    private readonly Label _finishSummary;
    private readonly ClassicCheckBox _launchFinish;

    private int _page;
    private bool _busy;
    private bool _uninstalling;
    private InstallState? _installedState;

    public SetupForm()
    {
        Text = "Lockdown Protocol TTS Setup";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(620, 452);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = ClassicColors.Face;
        Font = new Font("MS Sans Serif", 8.25F);
        Icon = LoadAppIcon();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Margin = new Padding(0),
            Padding = new Padding(0),
            BackColor = ClassicColors.Face,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));

        _banner = new BannerPanel
        {
            Dock = DockStyle.Fill,
            Title = "Lockdown Protocol TTS Setup",
            Subtitle = "Welcome to the LpTTs Setup Wizard",
            Margin = new Padding(0),
        };

        var body = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 12, 16, 8),
            BackColor = ClassicColors.Face,
            Margin = new Padding(0),
        };

        var footer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = ClassicColors.Face,
            Margin = new Padding(0),
        };

        var separator = new EtchedLine { Dock = DockStyle.Top, Margin = new Padding(0) };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 14, 6),
            BackColor = ClassicColors.Face,
            Margin = new Padding(0),
        };

        _cancel = new ClassicButton { Text = "Cancel", Size = new Size(78, 25) };
        _cancel.Click += (_, _) => CancelWizard();

        _next = new ClassicButton { Text = "Next >", Size = new Size(78, 25), Margin = new Padding(6, 0, 0, 0) };
        _next.Click += async (_, _) => await NextAsync();

        _back = new ClassicButton { Text = "< Back", Size = new Size(78, 25), Margin = new Padding(6, 0, 0, 0), Visible = false };
        _back.Click += (_, _) => SetPage(0);

        buttons.Controls.Add(_cancel);
        buttons.Controls.Add(_next);
        buttons.Controls.Add(_back);

        footer.Controls.Add(buttons);
        footer.Controls.Add(separator);

        _statusBar = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(6, 0, 0, 0),
            Text = "Ready",
            BackColor = ClassicColors.Face,
            ForeColor = ClassicColors.Text,
            Font = new Font("MS Sans Serif", 8.25F),
            Margin = new Padding(0),
        };

        var statusHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = ClassicColors.Face,
            Margin = new Padding(0),
        };
        statusHost.Paint += (_, e) =>
        {
            using var pen = new Pen(ClassicColors.Shadow);
            e.Graphics.DrawLine(pen, 0, 0, statusHost.Width, 0);
        };
        statusHost.Controls.Add(_statusBar);

        root.Controls.Add(_banner, 0, 0);
        root.Controls.Add(body, 0, 1);
        root.Controls.Add(footer, 0, 2);
        root.Controls.Add(statusHost, 0, 3);

        Controls.Add(root);

        // ---- Page 0: welcome -------------------------------------------------
        var welcome = NewPage();

        var welcomeTitle = NewTitle("Welcome to the Lockdown Protocol TTS Setup Wizard");
        var welcomeIntro = new Label
        {
            Text = "This wizard will install LpTTs 1.0 on your computer.\n\n" +
                   "It places the TTS program on your Desktop and the lp-tts mod into the game's " +
                   "UE4SS folder. If the game does not have UE4SS yet, the wizard installs it too.",
            AutoSize = false,
            Location = new Point(0, 30),
            Size = new Size(588, 46),
            ForeColor = ClassicColors.Text,
        };

        var readme = new SunkenPanel
        {
            Location = new Point(0, 84),
            Size = new Size(588, 142),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };

        var readmeTitle = new Label
        {
            Text = "Before you continue:",
            Font = new Font("MS Sans Serif", 8.25F, FontStyle.Bold),
            Location = new Point(10, 8),
            AutoSize = true,
        };

        var readmeBody = new Label
        {
            Text =
                "-  LOCKDOWN Protocol must be installed through Steam.\n" +
                "-  UE4SS 3.0.1 is included. The wizard installs it when the game\n" +
                "   does not already have it, and never replaces an existing UE4SS.\n" +
                "-  A virtual microphone is required so the game can hear the speech\n" +
                "   (Voicemod, Clownfish or VB-CABLE).\n\n" +
                "Setup does not modify any game file and does not write to the registry.\n" +
                "Only UE4SS (when missing), the lp-tts mod folder and LpTTs.exe are copied.",
            Location = new Point(10, 30),
            Size = new Size(560, 112),
            ForeColor = ClassicColors.Text,
        };

        readme.Controls.Add(readmeTitle);
        readme.Controls.Add(readmeBody);

        _installedLabel = new Label
        {
            Text = string.Empty,
            AutoSize = false,
            Location = new Point(0, 232),
            Size = new Size(588, 28),
            ForeColor = ClassicColors.Text,
            Visible = false,
        };

        _removeSettings = new ClassicCheckBox
        {
            Text = "Also delete settings, queues and backups",
            Location = new Point(0, 266),
            Visible = false,
        };

        _remove = new ClassicButton
        {
            Text = "Remove...",
            Location = new Point(456, 260),
            Size = new Size(132, 26),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Visible = false,
        };
        _remove.Click += async (_, _) => await UninstallAsync();

        welcome.Controls.Add(welcomeTitle);
        welcome.Controls.Add(welcomeIntro);
        welcome.Controls.Add(readme);
        welcome.Controls.Add(_installedLabel);
        welcome.Controls.Add(_removeSettings);
        welcome.Controls.Add(_remove);

        // ---- Page 1: folder and options -------------------------------------
        var options = NewPage();

        var optionsTitle = NewTitle("Select the game folder");
        var optionsIntro = new Label
        {
            Text = "Setup will install the LpTTs mod into the UE4SS folder of the game you select.",
            AutoSize = false,
            Location = new Point(0, 30),
            Size = new Size(588, 18),
            ForeColor = ClassicColors.Text,
        };

        var folderLabel = new Label
        {
            Text = "LOCKDOWN Protocol folder:",
            AutoSize = true,
            Location = new Point(0, 58),
            ForeColor = ClassicColors.Text,
        };

        _gamePath = new TextBox
        {
            Location = new Point(0, 78),
            Size = new Size(478, 22),
            BorderStyle = BorderStyle.Fixed3D,
            BackColor = Color.White,
            Font = new Font("MS Sans Serif", 8.25F),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            PlaceholderText = @"C:\...\steamapps\common\LOCKDOWN Protocol",
        };
        _gamePath.TextChanged += (_, _) => ValidatePath();

        _browse = new ClassicButton
        {
            Text = "Browse...",
            Location = new Point(488, 76),
            Size = new Size(100, 25),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };
        _browse.Click += (_, _) => Browse();

        _hint = new Label
        {
            Text = string.Empty,
            AutoSize = false,
            Location = new Point(0, 108),
            Size = new Size(588, 34),
            ForeColor = ClassicColors.Shadow,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };

        var optionsLine1 = new EtchedLine
        {
            Location = new Point(0, 150),
            Size = new Size(588, 2),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };

        var desktopLabel = new Label
        {
            Text = "The TTS program will be installed to:",
            AutoSize = true,
            Location = new Point(0, 160),
            ForeColor = ClassicColors.Text,
        };

        _desktopPath = new Label
        {
            Text = string.Empty,
            AutoSize = false,
            Location = new Point(0, 180),
            Size = new Size(588, 18),
            Font = new Font("MS Sans Serif", 8.25F, FontStyle.Bold),
            ForeColor = ClassicColors.Text,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };

        var optionsLine2 = new EtchedLine
        {
            Location = new Point(0, 208),
            Size = new Size(588, 2),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };

        _launch = new ClassicCheckBox
        {
            Text = "Launch LpTTs when the wizard closes",
            Checked = true,
            Location = new Point(0, 218),
        };

        _installUe4ss = new ClassicCheckBox
        {
            Text = "Install the included UE4SS 3.0.1 (the mod needs it)",
            Checked = true,
            Location = new Point(0, 246),
            Visible = false,
        };
        _installUe4ss.CheckedChanged += (_, _) => ValidatePath();

        _optionsNote = new Label
        {
            Text = string.Empty,
            AutoSize = false,
            Location = new Point(0, 274),
            Size = new Size(588, 30),
            ForeColor = ClassicColors.GrayText,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };

        options.Controls.Add(optionsTitle);
        options.Controls.Add(optionsIntro);
        options.Controls.Add(folderLabel);
        options.Controls.Add(_gamePath);
        options.Controls.Add(_browse);
        options.Controls.Add(_hint);
        options.Controls.Add(optionsLine1);
        options.Controls.Add(desktopLabel);
        options.Controls.Add(_desktopPath);
        options.Controls.Add(optionsLine2);
        options.Controls.Add(_launch);
        options.Controls.Add(_installUe4ss);
        options.Controls.Add(_optionsNote);

        // ---- Page 2: progress ------------------------------------------------
        var progress = NewPage();

        var progressTitle = NewTitle("Installing LpTTs");
        progressTitle.Name = "progressTitle";

        _copyStatus = new Label
        {
            Text = "Preparing...",
            AutoSize = false,
            Location = new Point(0, 30),
            Size = new Size(588, 18),
            ForeColor = ClassicColors.Text,
        };

        _bar = new ClassicProgress
        {
            Location = new Point(0, 54),
            Size = new Size(588, 18),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };

        var progressNote = new Label
        {
            Text = "Setup is copying files. This may take a minute.",
            AutoSize = false,
            Location = new Point(0, 80),
            Size = new Size(588, 18),
            ForeColor = ClassicColors.GrayText,
        };

        _log = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Location = new Point(0, 104),
            Size = new Size(588, 192),
            BorderStyle = BorderStyle.Fixed3D,
            BackColor = Color.White,
            Font = new Font("Courier New", 8F),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
        };

        progress.Controls.Add(progressTitle);
        progress.Controls.Add(_copyStatus);
        progress.Controls.Add(_bar);
        progress.Controls.Add(progressNote);
        progress.Controls.Add(_log);

        // ---- Page 3: finished ------------------------------------------------
        var finish = NewPage();

        var finishTitle = NewTitle("Completing the LpTTs Setup Wizard");
        _finishTitle = finishTitle;

        _finishSummary = new Label
        {
            Text = string.Empty,
            AutoSize = false,
            Location = new Point(0, 32),
            Size = new Size(588, 180),
            ForeColor = ClassicColors.Text,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };

        _launchFinish = new ClassicCheckBox
        {
            Text = "Launch LpTTs now",
            Checked = true,
            Location = new Point(0, 220),
        };

        var finishNote = new Label
        {
            Text = "To finish: open LpTTs, choose your virtual microphone's playback device and press " +
                   "\"Test route\". In game, press F8 to open the TTS panel.",
            AutoSize = false,
            Location = new Point(0, 250),
            Size = new Size(588, 34),
            ForeColor = ClassicColors.GrayText,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };

        finish.Controls.Add(finishTitle);
        finish.Controls.Add(_finishSummary);
        finish.Controls.Add(_launchFinish);
        finish.Controls.Add(finishNote);

        _pages = new[] { welcome, options, progress, finish };
        foreach (var page in _pages)
        {
            body.Controls.Add(page);
        }

        _desktopPath.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            InstallerEngine.AppExeName);

        Shown += (_, _) => Begin();
        FormClosing += OnFormClosing;
    }

    private static Panel NewPage() => new()
    {
        Dock = DockStyle.Fill,
        BackColor = ClassicColors.Face,
        Visible = false,
        Margin = new Padding(0),
    };

    /// <summary>The green-plus "jr" icon that the setup executable carries.</summary>
    private static Icon LoadAppIcon()
    {
        try
        {
            return Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        }
        catch
        {
            return SystemIcons.Application;
        }
    }

    private static Label NewTitle(string text) => new()
    {
        Text = text,
        AutoSize = false,
        Location = new Point(0, 0),
        Size = new Size(588, 24),
        Font = new Font("MS Sans Serif", 12F, FontStyle.Bold),
        ForeColor = ClassicColors.Highlight,
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
    };

    private void Begin()
    {
        AutoDetect();
        RefreshInstalledState();
        SetPage(0);
    }

    private void AutoDetect()
    {
        var game = GameLocator.Detect();
        if (game is null)
        {
            SetHint(
                "LOCKDOWN Protocol was not found in your Steam libraries. " +
                @"Click Browse and pick ...\steamapps\common\LOCKDOWN Protocol.",
                ErrorColor);
            return;
        }

        _gamePath.Text = game.GameRoot;
        ValidatePath();
    }

    private void RefreshInstalledState()
    {
        _installedState = InstallState.Load();
        bool installed = _installedState is not null;
        _installedLabel.Visible = installed;
        _installedLabel.Text = installed
            ? "LpTTs is already installed:\n" + _installedState!.ExePath
            : string.Empty;
        _remove.Visible = installed;
        _removeSettings.Visible = installed;
    }

    private void SetPage(int page)
    {
        _page = page;
        for (int i = 0; i < _pages.Length; i++)
        {
            _pages[i].Visible = i == page;
        }

        _banner.Subtitle = page switch
        {
            0 => "Welcome to the LpTTs Setup Wizard",
            1 => "Choose where the mod should be installed",
            2 => _uninstalling ? "Removing LpTTs from your computer" : "Copying files to your computer",
            _ => _uninstalling ? "LpTTs has been removed" : "Setup is complete",
        };

        if (!_busy)
        {
            _statusBar.Text = page switch
            {
                2 => "Working...",
                3 => "Completed",
                _ => "Ready",
            };
        }

        _back.Visible = page == 1;
        _cancel.Visible = page < 2;
        _next.Text = page == 3 ? "Finish" : "Next >";
        _next.Enabled = !_busy && page != 2;
        _back.Enabled = !_busy;
        _cancel.Enabled = !_busy;
        _remove.Enabled = !_busy;
        AcceptButton = _next.Enabled ? _next : null;

        if (page == 0)
        {
            RefreshInstalledState();
        }
    }

    private async Task NextAsync()
    {
        if (_busy)
        {
            return;
        }

        switch (_page)
        {
            case 0:
                SetPage(1);
                break;
            case 1:
                await InstallAsync();
                break;
            case 3:
                Close();
                break;
        }
    }

    private void Browse()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = @"Select the LOCKDOWN Protocol folder (containing LockdownProtocol\Binaries\Win64), or the Win64 folder itself.",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false,
        };

        if (Directory.Exists(_gamePath.Text))
        {
            dialog.SelectedPath = _gamePath.Text;
        }
        else
        {
            var detected = GameLocator.Detect();
            if (detected is not null)
            {
                dialog.SelectedPath = detected.GameRoot;
            }
        }

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _gamePath.Text = dialog.SelectedPath;
        }
    }

    private void ValidatePath()
    {
        var path = _gamePath.Text.Trim();
        if (path.Length == 0)
        {
            ShowUe4ssChoice(false);
            _optionsNote.Text = string.Empty;
            SetHint("Pick your LOCKDOWN Protocol folder.", ClassicColors.Shadow);
            return;
        }

        var game = GameLocator.TryCreate(path);
        if (game is null)
        {
            ShowUe4ssChoice(false);
            _optionsNote.Text = string.Empty;
            SetHint(GameLocator.Explain(path), ErrorColor);
            return;
        }

        if (game.Ue4ssInstalled)
        {
            ShowUe4ssChoice(false);
            _optionsNote.Text = "UE4SS is already installed; the wizard leaves it untouched.";
            SetHint("Ready. Mod goes to " + game.ModPath, OkColor);
            return;
        }

        ShowUe4ssChoice(true);
        if (_installUe4ss.Checked)
        {
            _optionsNote.Text = "UE4SS and its MIT license are inside this setup: no download needed.";
            SetHint("UE4SS is missing. The wizard will install the included UE4SS 3.0.1.", OkColor);
        }
        else
        {
            _optionsNote.Text = "The mod would be copied, but the game cannot load it without UE4SS.";
            SetHint("UE4SS is missing and will not be installed.", Color.FromArgb(150, 90, 0));
        }
    }

    private bool _ue4ssChoiceShown;

    private void ShowUe4ssChoice(bool show)
    {
        bool firstShow = show && !_ue4ssChoiceShown;
        _ue4ssChoiceShown = show;
        _installUe4ss.Visible = show;
        if (firstShow)
        {
            _installUe4ss.Checked = true;
        }
    }

    private async Task InstallAsync()
    {
        var path = _gamePath.Text.Trim();
        var game = GameLocator.TryCreate(path);
        if (game is null)
        {
            SetHint(GameLocator.Explain(path), ErrorColor);
            return;
        }

        bool needsUe4ss = !game.Ue4ssInstalled;
        bool installUe4ss = needsUe4ss && _installUe4ss.Checked;

        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var ue4ssLine = needsUe4ss
            ? (installUe4ss
                ? "UE4SS:  " + game.Win64Directory + "  (included 3.0.1)"
                : "UE4SS:  NOT installed")
            : "UE4SS:  already installed";

        var answer = MessageBox.Show(
            this,
            "Setup is ready to install LpTTs." + Environment.NewLine + Environment.NewLine +
            "App:  " + Path.Combine(desktop, InstallerEngine.AppExeName) + Environment.NewLine +
            "Mod:  " + game.ModPath + Environment.NewLine +
            ue4ssLine + Environment.NewLine + Environment.NewLine +
            "An existing lp-tts mod and app are backed up first." + Environment.NewLine + Environment.NewLine +
            "Do you want to continue?",
            "Ready to Install",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button1);

        if (answer != DialogResult.Yes)
        {
            return;
        }

        _uninstalling = false;
        _log.Clear();
        _copyStatus.Text = "Preparing...";
        SetPage(2);
        SetBusy(true);
        _bar.Value = 0;
        _bar.Start();

        try
        {
            var progress = new Progress<string>(line =>
            {
                AppendLog(line);
                _copyStatus.Text = line;
            });

            var state = await Task.Run(() => _engine.Install(path, desktop, installUe4ss, progress));

            _bar.Stop();
            _bar.Value = 100;
            _copyStatus.Text = "Installation complete.";
            _statusBar.Text = "Completed";

            bool ue4ssNow = GameLocator.TryCreate(path)?.Ue4ssInstalled ?? false;
            string ue4ssSummary = state.Ue4ssInstalledBySetup
                ? "UE4SS 3.0.1 was installed into:" + Environment.NewLine + game.Win64Directory
                : ue4ssNow
                    ? "UE4SS was already installed and was left untouched."
                    : "UE4SS is still missing. The mod is in place, but the game cannot load it.";

            _finishTitle.Text = "Completing the LpTTs Setup Wizard";
            _launchFinish.Visible = true;
            _launchFinish.Checked = _launch.Checked;
            _finishSummary.Text =
                "Setup has finished installing LpTTs on your computer." + Environment.NewLine + Environment.NewLine +
                "App:  " + state.ExePath + Environment.NewLine +
                "Mod:  " + state.ModPath + Environment.NewLine +
                Environment.NewLine + ue4ssSummary + Environment.NewLine + Environment.NewLine +
                "Install a voice changer with a virtual microphone (Voicemod, Clownfish " +
                "or VB-CABLE) and select its playback device in LpTTs.";

            SetPage(3);
        }
        catch (InstallException ex)
        {
            AppendLog("Failed: " + ex.Message);
            FailAndReturn(ex.Message);
        }
        catch (Exception ex)
        {
            AppendLog("Failed unexpectedly: " + ex);
            FailAndReturn("Setup failed: " + ex.Message);
        }
        finally
        {
            SetBusy(false);
            RefreshInstalledState();
        }
    }

    private async Task UninstallAsync()
    {
        var state = InstallState.Load();
        if (state is null)
        {
            MessageBox.Show(this, "No lp-tts install record was found.", "Nothing to uninstall",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var extra = _removeSettings.Checked
            ? Environment.NewLine + Environment.NewLine +
              @"Settings, queues and backups in %LOCALAPPDATA%\lp-tts will also be deleted."
            : Environment.NewLine + Environment.NewLine +
              @"Your settings and backups in %LOCALAPPDATA%\lp-tts will be kept.";

        var answer = MessageBox.Show(
            this,
            "Remove LpTTs from your computer?" + Environment.NewLine + Environment.NewLine +
            "App:  " + state.ExePath + Environment.NewLine +
            "Mod:  " + state.ModPath + extra,
            "Remove LpTTs",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);

        if (answer != DialogResult.Yes)
        {
            return;
        }

        _uninstalling = true;
        _log.Clear();
        _copyStatus.Text = "Preparing...";
        SetPage(2);
        SetBusy(true);
        _bar.Value = 0;
        _bar.Start();

        try
        {
            var progress = new Progress<string>(line =>
            {
                AppendLog(line);
                _copyStatus.Text = line;
            });

            await Task.Run(() => _engine.Uninstall(_removeSettings.Checked, progress));

            _bar.Stop();
            _bar.Value = 100;
            _copyStatus.Text = "LpTTs was removed.";
            _statusBar.Text = "Completed";

            _finishTitle.Text = "Completing the LpTTs Setup Wizard";
            _launchFinish.Visible = false;
            _finishSummary.Text =
                "LpTTs has been removed from your computer." + Environment.NewLine + Environment.NewLine +
                "The lp-tts mod was deleted from the game's UE4SS Mods folder and LpTTs.exe " +
                "was deleted from the Desktop." + Environment.NewLine +
                "UE4SS itself was left in place so your other mods keep working." + Environment.NewLine + Environment.NewLine +
                (_removeSettings.Checked
                    ? @"Settings and backups in %LOCALAPPDATA%\lp-tts were deleted."
                    : @"Settings and backups in %LOCALAPPDATA%\lp-tts were kept.");

            SetPage(3);
        }
        catch (InstallException ex)
        {
            AppendLog("Failed: " + ex.Message);
            FailAndReturn(ex.Message);
        }
        catch (Exception ex)
        {
            AppendLog("Failed unexpectedly: " + ex);
            FailAndReturn("Setup failed: " + ex.Message);
        }
        finally
        {
            SetBusy(false);
            RefreshInstalledState();
        }
    }

    private void FailAndReturn(string message)
    {
        _bar.Stop();
        _bar.Value = 0;
        _copyStatus.Text = "Setup failed.";
        MessageBox.Show(this, message, "Setup failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        SetPage(1);
        SetHint(message, ErrorColor);
    }

    private void CancelWizard()
    {
        if (_busy)
        {
            return;
        }

        if (_page == 0)
        {
            Close();
            return;
        }

        var answer = MessageBox.Show(
            this,
            "Setup is not complete. Do you want to quit?",
            "Exit Setup",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);

        if (answer == DialogResult.Yes)
        {
            Close();
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _browse.Enabled = !busy;
        _gamePath.Enabled = !busy;
        _launch.Enabled = !busy;
        _removeSettings.Enabled = !busy;
        _next.Enabled = !busy && _page != 2;
        _back.Enabled = !busy;
        _cancel.Enabled = !busy;
        _remove.Enabled = !busy;
        _statusBar.Text = busy ? "Working..." : _statusBar.Text;
        UseWaitCursor = busy;
        AcceptButton = _next.Enabled ? _next : null;
    }

    private void SetHint(string text, Color color)
    {
        _hint.Text = text;
        _hint.ForeColor = color;
    }

    private void AppendLog(string line)
    {
        _log.AppendText(line + Environment.NewLine);
        _log.SelectionStart = _log.TextLength;
        _log.ScrollToCaret();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_busy)
        {
            e.Cancel = true;
            MessageBox.Show(this, "Setup is still working. Wait for it to finish.",
                "Please wait", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (_page == 3 && !_uninstalling && _launchFinish.Checked && _installedState is not null)
        {
            try
            {
                InstallerEngine.Launch(InstallState.Load() ?? _installedState);
            }
            catch
            {
                // Never block closing because the app failed to start.
            }
        }
    }
}
