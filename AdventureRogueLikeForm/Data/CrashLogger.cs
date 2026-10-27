using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// ── CrashLogger ──────────────────────────────────────────────────────────────
// Catches any error the game does not handle and writes the full message and
// stack trace to crash_log.txt next to the executable, so the real cause of a
// crash can be read instead of guessed.
//
// It also logs how many Windows handles the game is using (window handles and
// GDI handles such as fonts). Windows stops a program at 10,000 of each, so if
// these numbers keep going up after every fight, something is leaking.
// ─────────────────────────────────────────────────────────────────────────────
public static class CrashLogger
{
    private static readonly string _logPath =
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash_log.txt");
    private static readonly object _fileLock = new object();
    private static bool _showingError;

    [DllImport("user32.dll")]
    private static extern uint GetGuiResources(IntPtr hProcess, uint uiFlags);
    private const uint GR_GDIOBJECTS = 0;
    private const uint GR_USEROBJECTS = 1;

    /// <summary>Call once at the very start of Main, before any window is made.</summary>
    public static void Install()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) => Report(e.Exception, "UI thread");
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            Report(e.ExceptionObject as Exception, "background thread (game must close)");
        TaskScheduler.UnobservedTaskException += (s, e) =>
        {
            Report(e.Exception, "background task");
            e.SetObserved();
        };
        Write($"=== Game started {DateTime.Now:yyyy-MM-dd HH:mm:ss}  {HandleCounts()} ===");
    }

    /// <summary>Writes the full error to crash_log.txt and tells the player where it is.</summary>
    public static void Report(Exception? ex, string where)
    {
        Write($"\r\n!!! CRASH on {where} at {DateTime.Now:yyyy-MM-dd HH:mm:ss}\r\n" +
              $"{HandleCounts()}\r\n" +
              $"{ex?.ToString() ?? "(no exception details)"}\r\n");

        // Only one error box at a time, so a repeating error can't stack up hundreds of them.
        if (_showingError) return;
        _showingError = true;
        try
        {
            MessageBox.Show(
                $"Something went wrong:\n\n{ex?.Message}\n\nThe full details were saved to:\n{_logPath}",
                "Adventure Rogue-Like error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch { /* best-effort */ }
        finally { _showingError = false; }
    }

    // Old fight windows, watched without keeping them alive. Once a fight is over its
    // window should be freed; if this count keeps growing, fight windows are leaking.
    private static readonly List<WeakReference> _fightWindows = new();

    /// <summary>Remember a fight window so the log can tell if it is ever freed.</summary>
    public static void TrackFightWindow(object window)
    {
        _fightWindows.RemoveAll(w => !w.IsAlive);
        _fightWindows.Add(new WeakReference(window));
    }

    /// <summary>Adds a line with the current handle counts, e.g. after each fight.</summary>
    public static void LogHandles(string when) => Write($"[{DateTime.Now:HH:mm:ss}] {when}: {HandleCounts()}");

    /// <summary>"GDI handles 512, window handles 230, memory 4000 KB, ..." — how many Windows handles the game holds right now.</summary>
    public static string HandleCounts()
    {
        try
        {
            var me = Process.GetCurrentProcess().Handle;
            long memoryKb = GC.GetTotalMemory(true) / 1024;
            int oldFights = _fightWindows.Count(w => w.IsAlive);
            return $"GDI handles {GetGuiResources(me, GR_GDIOBJECTS)}, window handles {GetGuiResources(me, GR_USEROBJECTS)}, " +
                   $"memory {memoryKb} KB, fight windows still in memory {oldFights}";
        }
        catch { return "handle counts unavailable"; }
    }

    private static void Write(string text)
    {
        lock (_fileLock)
        {
            try { File.AppendAllText(_logPath, text + "\r\n"); }
            catch { /* best-effort */ }
        }
    }
}
