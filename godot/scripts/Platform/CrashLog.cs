using System;
using System.IO;
using System.Threading.Tasks;
using AdventureRogueLikeForm.Logic;
using Godot;

namespace AdventureRogueLikeGodot.Platform;

/// <summary>
/// Writes any error the game doesn't handle to crash_log.txt in the game's user folder
/// (on Windows: %APPDATA%\Godot\app_userdata\Adventure Rogue-Like\), with the full stack trace,
/// so a crash can be fixed instead of guessed at. Godot's own log is in the "logs" folder next to it.
/// </summary>
public static class CrashLog
{
    private static readonly object Gate = new();
    public static string FilePath => Path.Combine(GamePaths.UserDir, "crash_log.txt");

    public static void Install()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Write(e.ExceptionObject as Exception, "unhandled (game must close)");
        TaskScheduler.UnobservedTaskException += (_, e) => { Write(e.Exception, "background task"); e.SetObserved(); };
    }

    public static void Write(Exception? ex, string where)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(GamePaths.UserDir);
                File.AppendAllText(FilePath,
                    $"==== {DateTime.Now:yyyy-MM-dd HH:mm:ss}  ({where})  Godot {Engine.GetVersionInfo()["string"]} ====\n{ex}\n\n");
            }
            GD.PrintErr($"[CrashLog] {where}: {ex?.Message}");
        }
        catch { /* never crash while reporting a crash */ }
    }
}
