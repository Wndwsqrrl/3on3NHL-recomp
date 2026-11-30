namespace Nhl3on3Launcher;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--prepare"))
            return Prepare.Run(args);

        ApplicationConfiguration.Initialize();
        Application.Run(new LauncherForm());
        return 0;
    }
}
