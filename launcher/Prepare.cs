namespace Nhl3on3Launcher;

/// <summary>
/// Windowless setup: "--prepare --game=&lt;package or folder&gt;" unpacks the XBLA package (or copies
/// an already extracted folder) into the "game" folder next to the launcher, the same as
/// "Set up game". It prints "progress &lt;0..1&gt; &lt;text&gt;" lines and exits with 0 on success.
/// </summary>
static class Prepare
{
    public static int Run(string[] args)
    {
        string? input = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith("--game=")) input = args[i]["--game=".Length..];
            else if (args[i] == "--game" && i + 1 < args.Length) input = args[++i];
        }
        if (string.IsNullOrEmpty(input))
            return Fail(2, "No game given. Pass --game=<your XBLA package or its folder>.");

        string baseDir = AppContext.BaseDirectory;
        string gameDir = Path.Combine(baseDir, "game");
        string staging = gameDir + ".partial";
        // Which copy "game" was made from; written last, so a setup that stops part way never matches.
        string stamp = gameDir + ".source";
        try
        {
            Progress(0, "Checking your copy");
            string source = SourceId(input);
            if (File.Exists(Path.Combine(gameDir, "default.xex")) && File.Exists(stamp) && File.ReadAllText(stamp) == source)
            {
                Progress(1, "Already built");
                return 0;
            }
            if (File.Exists(stamp)) File.Delete(stamp);
            if (Directory.Exists(staging)) Directory.Delete(staging, true);

            if (Directory.Exists(input) && File.Exists(Path.Combine(input, "default.xex")))
            {
                CopyFolder(input, staging);
            }
            else
            {
                string? package = Directory.Exists(input) ? LauncherForm.FindPackage(input) : input;
                if (package == null)
                    return Fail(3, "No 3 on 3 NHL Arcade package was found in that folder.");
                using var pkg = StfsPackage.TryOpen(package);
                if (pkg == null)
                    return Fail(3, "That file is not an Xbox 360 package.");
                if (pkg.TitleId != LauncherForm.TitleId)
                    return Fail(3, $"That package is \"{pkg.DisplayName}\" (title {pkg.TitleId:X8}), not 3 on 3 NHL Arcade.");
                long last = -1;
                pkg.ExtractAll(staging, new SyncProgress(p =>
                {
                    long step = p.Total == 0 ? 0 : p.Done * 50 / p.Total;
                    if (step == last) return;
                    last = step;
                    Progress(0.05 + 0.9 * step / 50, $"Unpacking {p.Done / (1 << 20)} / {p.Total / (1 << 20)} MB");
                }), CancellationToken.None);
            }

            string xex = Path.Combine(staging, "default.xex");
            if (!File.Exists(xex) || !File.ReadAllBytes(xex).AsSpan(0, 4).SequenceEqual("XEX2"u8))
                return Fail(4, "The game unpacked, but default.xex is missing or invalid.");
            if (Directory.Exists(gameDir)) Directory.Delete(gameDir, true);
            Directory.Move(staging, gameDir);
            File.WriteAllText(stamp, source);
            Progress(1, "Game set up");
            return 0;
        }
        catch (Exception ex)
        {
            try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch { }
            return Fail(1, "Setup failed: " + ex.Message);
        }
    }

    /// <summary>The picked copy's full path, size and time; a different copy, or a changed one, differs.</summary>
    static string SourceId(string input)
    {
        string full = Path.GetFullPath(input);
        if (File.Exists(full))
        {
            var info = new FileInfo(full);
            return FormattableString.Invariant($"{full}|{info.Length}|{info.LastWriteTimeUtc.Ticks}");
        }
        var xex = new FileInfo(Path.Combine(full, "default.xex"));
        return xex.Exists ? FormattableString.Invariant($"{full}|{xex.Length}|{xex.LastWriteTimeUtc.Ticks}") : full;
    }

    static void CopyFolder(string from, string to)
    {
        var files = Directory.GetFiles(from, "*", SearchOption.AllDirectories);
        for (int i = 0; i < files.Length; i++)
        {
            string target = Path.Combine(to, Path.GetRelativePath(from, files[i]));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(files[i], target);
            Progress(0.05 + 0.9 * (i + 1) / files.Length, $"Copying {i + 1} / {files.Length} files");
        }
    }

    static void Progress(double fraction, string text) =>
        Console.WriteLine(FormattableString.Invariant($"progress {fraction:0.00} {text}"));

    static int Fail(int code, string message)
    {
        Console.Error.WriteLine(message);
        return code;
    }

    /// <summary>Reports on the calling thread; Progress&lt;T&gt; would post to the thread pool.</summary>
    sealed class SyncProgress(Action<(long Done, long Total)> report) : IProgress<(long Done, long Total)>
    {
        public void Report((long Done, long Total) value) => report(value);
    }
}
