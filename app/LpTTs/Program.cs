using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LpTTs;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var cli = CommandLine.Parse(args);

        if (cli.IsHeadless)
        {
            AttachConsole(-1);
            Environment.ExitCode = RunHeadless(cli);
            return;
        }

        ApplicationConfiguration.Initialize();

        using var controller = new TtsController();
        using var main = new MainForm(controller) { StartInOverlay = cli.Overlay };
        using var overlay = new OverlayForm(controller);

        // The game mod, tray menu and global hotkey all funnel through here.
        controller.OverlayToggleRequested += () =>
        {
            if (main.IsDisposed || !main.IsHandleCreated)
            {
                return;
            }

            try
            {
                main.BeginInvoke(overlay.Toggle);
            }
            catch (InvalidOperationException)
            {
                // Window is shutting down.
            }
        };

        // Hide the panel when the game starts, if the user enabled that.
        controller.OverlayHideRequested += () =>
        {
            if (main.IsDisposed || !main.IsHandleCreated)
            {
                return;
            }

            try
            {
                main.BeginInvoke(overlay.HideOverlay);
            }
            catch (InvalidOperationException)
            {
                // Window is shutting down.
            }
        };

        if (cli.Overlay)
        {
            overlay.ShowOverlay();
        }

        Application.Run(main);
    }

    private static int RunHeadless(CommandLine cli)
    {
        if (cli.Help)
        {
            PrintUsage();
            return 0;
        }

        if (cli.ListVoices)
        {
            var voices = TtsEngine.GetVoices();
            if (voices.Count == 0)
            {
                Console.WriteLine("No speech voices installed.");
                return 1;
            }

            var preferred = TtsEngine.ResolveVoice(null);
            foreach (var voice in voices)
            {
                Console.WriteLine(string.Equals(voice, preferred, StringComparison.OrdinalIgnoreCase)
                    ? voice + "   (default)"
                    : voice);
            }

            return 0;
        }

        if (cli.Devices)
        {
            Console.WriteLine(AudioRoute.DescribeDevices());
            return 0;
        }

        if (cli.RouteTest)
        {
            Console.WriteLine(AudioRoute.SelfTest());
            return 0;
        }

        if (string.IsNullOrWhiteSpace(cli.Say))
        {
            Console.Error.WriteLine("Nothing to say. Pass --say \"text\".");
            return 2;
        }

        var settings = AppSettings.Load();
        var voiceName = cli.Voice ?? settings.Voice;
        var rate = cli.Rate ?? settings.Rate;
        var volume = cli.Volume ?? settings.Volume;

        string? deviceId;
        if (cli.Speakers)
        {
            deviceId = string.Empty;
            Console.WriteLine("Output: speakers (system default)");
        }
        else if (!string.IsNullOrWhiteSpace(cli.Output))
        {
            var endpoint = AudioRoute.FindRender(cli.Output);
            if (endpoint is null)
            {
                Console.Error.WriteLine($"No playback device matches '{cli.Output}'. Try --devices.");
                return 2;
            }

            deviceId = endpoint.Id;
            Console.WriteLine($"Output: {endpoint.Name}");
        }
        else
        {
            deviceId = AudioRoute.ResolveOutputId(settings.OutputDeviceId);
            var endpoint = string.IsNullOrEmpty(deviceId) ? null : AudioRoute.FindRender(deviceId);
            Console.WriteLine("Output: " + (endpoint?.Name ?? "speakers (system default)"));
        }

        try
        {
            var resolvedVoice = TtsEngine.ResolveVoice(voiceName);
            if (resolvedVoice is not null)
            {
                Console.WriteLine($"Voice: {resolvedVoice}");
            }

            var pcm = TtsEngine.SynthesizePcm(cli.Say, voiceName, rate, volume);

            if (!string.IsNullOrWhiteSpace(cli.WavPath))
            {
                TtsEngine.SaveWav(cli.WavPath, pcm);
                Console.WriteLine($"Wrote {Path.GetFullPath(cli.WavPath)}");
            }

            if (!cli.NoPlay && (cli.WavPath is null || cli.Play))
            {
                SpeechService.PlayOnce(pcm, deviceId);
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"TTS failed: {ex.Message}");
            return 1;
        }
    }

    private static void PrintUsage()
    {
        Console.WriteLine("""
            Lockdown Protocol TTS

              LpTTs.exe                         open the GUI
              LpTTs.exe --overlay               start with only the overlay panel
              LpTTs.exe --say "text"            speak once and exit
              LpTTs.exe --wav out.wav --say ... render to a WAV file
              LpTTs.exe --list-voices           list voices (Katja is the default)
              LpTTs.exe --devices               list playback/recording devices
              LpTTs.exe --route-test            play a tone into the virtual mic and
                                                verify it comes back

            Options:
              --voice <name>    voice to use
              --output <name>   playback device, e.g. "Voicemod" or "Speakers"
              --speakers        force the system default speakers
              --rate <-10..10>  speaking rate
              --volume <0..100> volume
              --no-play         do not play audio (with --wav)
              --play            play even when --wav is given
            """);
    }

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int processId);
}

internal sealed class CommandLine
{
    public bool Help { get; private set; }
    public bool ListVoices { get; private set; }
    public bool Devices { get; private set; }
    public bool RouteTest { get; private set; }
    public bool Overlay { get; private set; }
    public bool NoPlay { get; private set; }
    public bool Play { get; private set; }
    public bool Speakers { get; private set; }
    public string? Say { get; private set; }
    public string? WavPath { get; private set; }
    public string? Voice { get; private set; }
    public string? Output { get; private set; }
    public int? Rate { get; private set; }
    public int? Volume { get; private set; }

    public bool IsHeadless =>
        Help || ListVoices || Devices || RouteTest || Say is not null || WavPath is not null;

    public static CommandLine Parse(string[] args)
    {
        var cli = new CommandLine();
        var positional = new List<string>();

        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg.ToLowerInvariant())
            {
                case "--help":
                case "-h":
                case "/?":
                    cli.Help = true;
                    break;
                case "--list-voices":
                    cli.ListVoices = true;
                    break;
                case "--devices":
                    cli.Devices = true;
                    break;
                case "--route-test":
                    cli.RouteTest = true;
                    break;
                case "--overlay":
                case "--panel":
                    cli.Overlay = true;
                    break;
                case "--no-play":
                    cli.NoPlay = true;
                    break;
                case "--play":
                    cli.Play = true;
                    break;
                case "--speakers":
                    cli.Speakers = true;
                    break;
                case "--say":
                case "-s":
                    cli.Say = Next(args, ref i);
                    break;
                case "--wav":
                case "-o":
                    cli.WavPath = Next(args, ref i);
                    break;
                case "--voice":
                case "-v":
                    cli.Voice = Next(args, ref i);
                    break;
                case "--output":
                case "-d":
                    cli.Output = Next(args, ref i);
                    break;
                case "--rate":
                    if (int.TryParse(Next(args, ref i), out var rate))
                    {
                        cli.Rate = Math.Clamp(rate, -10, 10);
                    }
                    break;
                case "--volume":
                    if (int.TryParse(Next(args, ref i), out var volume))
                    {
                        cli.Volume = Math.Clamp(volume, 0, 100);
                    }
                    break;
                default:
                    positional.Add(arg);
                    break;
            }
        }

        if (cli.Say is null && positional.Count > 0)
        {
            cli.Say = string.Join(' ', positional);
        }

        return cli;
    }

    private static string? Next(string[] args, ref int i) =>
        i + 1 < args.Length ? args[++i] : null;
}
