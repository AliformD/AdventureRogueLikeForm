using System;
using System.IO;
using System.Runtime.CompilerServices;

// ── DebugLogger ──────────────────────────────────────────────────────────────
// Placed in the global namespace so every file in the project can call
// DebugLogger.Log() without adding a using statement.
//
// Each time any instrumented method is entered it writes one line:
//   [HH:mm:ss.fff]  FileName  >>  MethodName
//
// The log is written to debug_log.txt next to the executable.
// A fresh file is created every time the game is launched.
// ─────────────────────────────────────────────────────────────────────────────
public static class DebugLogger
{
    private static readonly string _logPath;
    private static readonly object _fileLock = new object();

    static DebugLogger()
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        _logPath = Path.Combine(dir, "debug_log.txt");

        // Overwrite the log file fresh each run
        try
        {
            File.WriteAllText(_logPath,
                $"=== Debug Log Started: {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===\r\n");
        }
        catch { /* best-effort */ }
    }

    /// <summary>
    /// Call as the very first statement of any method.
    /// The compiler fills in the caller's method name and file path automatically.
    /// </summary>
    public static void Log(
        [CallerMemberName] string methodName = "",
        [CallerFilePath]   string filePath   = "")
    {
        string fileName = Path.GetFileNameWithoutExtension(filePath);
        string entry    = $"[{DateTime.Now:HH:mm:ss.fff}]  {fileName}  >>  {methodName}\r\n";

        lock (_fileLock)
        {
            try { File.AppendAllText(_logPath, entry); }
            catch { /* best-effort */ }
        }
    }
}
