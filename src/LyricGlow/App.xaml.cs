global using System;
global using System.Collections.Generic;
global using System.Linq;
global using System.IO;
global using System.Threading.Tasks;
global using System.Windows;
using System.Threading;

namespace QQMusicLyricGlow;

internal static class App
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--check") || args.Contains("--offline-check"))
            return Checks.Run(args.Contains("--offline-check")).GetAwaiter().GetResult();
        if (args.Contains("--source-check"))
            return Checks.RunSources().GetAwaiter().GetResult();
        if (args.Contains("--sessions"))
            return Checks.RunSessions().GetAwaiter().GetResult();
        bool preview = args.Contains("--preview") || args.Contains("--ui-check");
        using var instance = new Mutex(true, @"Local\QQMusicLyricGlow-v1", out bool first);
        if (!first && !preview)
        {
            EventWaitHandle.TryOpenExisting(@"Local\LyricGlow.Show", out var show);
            show?.Set();
            show?.Dispose();
            return 0;
        }
        var app = new Application();
        int status=app.Run(new MainWindow(preview) { ShowInTaskbar = args.Contains("--taskbar") });
        return Environment.ExitCode!=0 ? Environment.ExitCode : status;
    }
}
