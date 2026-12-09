using System.Runtime.InteropServices;

namespace LpTTsSetup;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var cli = SetupArgs.Parse(args);

        if (cli.IsHeadless)
        {
            AttachConsole(-1);
            return RunHeadless(cli);
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new SetupForm());
        return 0;
    }

    private static int RunHeadless(SetupArgs cli)
    {
        if (cli.Help || cli.Error is not null)
        {
            if (cli.Error is not null)
            {
                Console.Error.WriteLine(cli.Error);
                Console.Error.WriteLine();
            }

            PrintUsage();
            return cli.Error is null ? 0 : 2;
        }

        if (cli.Detect)
        {
            var detected = GameLocator.Detect();
            if (detected is null)
            {
                Console.WriteLine("LOCKDOWN Protocol was not found in this user's Steam libraries.");
                return 1;
            }

            Console.WriteLine("Game:   " + detected.GameRoot);
            Console.WriteLine("Win64:  " + detected.Win64Directory);
            Console.WriteLine("Mods:   " + detected.ModsDirectory);
            Console.WriteLine("UE4SS:  " + (detected.Ue4ssInstalled ? "found" : "missing"));
            return detected.Ue4ssInstalled ? 0 : 1;
        }

        var engine = new InstallerEngine();
        var progress = new ConsoleProgress(cli.Quiet);

        try
        {
            if (cli.Install)
            {
                var game = cli.Game;
                if (string.IsNullOrWhiteSpace(game))
                {
                    game = GameLocator.Detect()?.GameRoot;
                    if (game is null)
                    {
                        Console.Error.WriteLine(
                            "Could not find LOCKDOWN Protocol automatically. Pass --game \"<path>\".");
                        return 1;
                    }
                }

                var desktop = cli.Desktop;
                if (string.IsNullOrWhiteSpace(desktop))
                {
                    desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                }

                var state = engine.Install(game, desktop, !cli.NoUe4ss, progress);
                if (!cli.Quiet)
                {
                    Console.WriteLine("Installed mod: " + state.ModPath);
                    Console.WriteLine("Installed app: " + state.ExePath);
                }

                if (cli.Launch)
                {
                    InstallerEngine.Launch(state);
                    if (!cli.Quiet)
                    {
                        Console.WriteLine("Launched LpTTs.");
                    }
                }

                return 0;
            }

            if (cli.Uninstall)
            {
                engine.Uninstall(cli.RemoveSettings, progress);
                if (!cli.Quiet)
                {
                    Console.WriteLine("Uninstalled.");
                }

                return 0;
            }
        }
        catch (InstallException ex)
        {
            Console.Error.WriteLine("Setup failed: " + ex.Message);
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Setup failed unexpectedly: " + ex.Message);
            return 1;
        }

        PrintUsage();
        return 2;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("""
            Lockdown Protocol TTS Setup

              LpTTs-Setup.exe                    open the installer window
              LpTTs-Setup.exe --detect           print the detected game/mod paths
              LpTTs-Setup.exe --install          install using the detected game path
              LpTTs-Setup.exe --uninstall        remove the app and mod
              LpTTs-Setup.exe --help             show this text

            Options:
              --game <path>       game root, Win64 folder or ue4ss\Mods folder
              --desktop <path>    where to put LpTTs.exe (default: this user's Desktop)
              --launch            start LpTTs after installing
              --no-ue4ss          do not install the bundled UE4SS when it is missing
              --settings          with --uninstall, also remove settings and backups
              --quiet             only print errors
            """);
    }

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int processId);
}

internal sealed class SetupArgs
{
    public bool Install { get; private set; }
    public bool Uninstall { get; private set; }
    public bool Detect { get; private set; }
    public bool Help { get; private set; }
    public bool Launch { get; private set; }
    public bool RemoveSettings { get; private set; }
    public bool NoUe4ss { get; private set; }
    public bool Quiet { get; private set; }
    public string? Game { get; private set; }
    public string? Desktop { get; private set; }
    public string? Error { get; private set; }

    public bool IsHeadless => Install || Uninstall || Detect || Help || Error is not null;

    public static SetupArgs Parse(string[] args)
    {
        var cli = new SetupArgs();

        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i].ToLowerInvariant();
            switch (arg)
            {
                case "--install":
                    cli.Install = true;
                    break;
                case "--uninstall":
                    cli.Uninstall = true;
                    break;
                case "--detect":
                    cli.Detect = true;
                    break;
                case "--help":
                case "-h":
                case "/?":
                    cli.Help = true;
                    break;
                case "--launch":
                    cli.Launch = true;
                    break;
                case "--settings":
                    cli.RemoveSettings = true;
                    break;
                case "--no-ue4ss":
                    cli.NoUe4ss = true;
                    break;
                case "--quiet":
                    cli.Quiet = true;
                    break;
                case "--game":
                    cli.Game = Next(args, ref i);
                    if (cli.Game is null)
                    {
                        cli.Error = "--game needs a path.";
                    }
                    break;
                case "--desktop":
                    cli.Desktop = Next(args, ref i);
                    if (cli.Desktop is null)
                    {
                        cli.Error = "--desktop needs a path.";
                    }
                    break;
                default:
                    cli.Error = "Unknown option: " + args[i];
                    break;
            }
        }

        if (cli.Install && cli.Uninstall)
        {
            cli.Error = "Use --install or --uninstall, not both.";
        }

        return cli;
    }

    private static string? Next(string[] args, ref int i) =>
        i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal)
            ? args[++i]
            : null;
}

internal sealed class ConsoleProgress : IProgress<string>
{
    private readonly bool _quiet;

    public ConsoleProgress(bool quiet) => _quiet = quiet;

    public void Report(string value)
    {
        if (!_quiet)
        {
            Console.WriteLine(value);
        }
    }
}
