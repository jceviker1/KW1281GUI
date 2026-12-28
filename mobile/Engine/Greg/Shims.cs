global using static BitFab.KW1281Test.Program;
using System;
using System.Collections.Generic;
using System.IO;
using BitFab.KW1281Test.Logging;

namespace BitFab.KW1281Test;

/// <summary>
/// Stands in for the entry point of Greg's command-line program. His classes only need its log.
/// </summary>
internal static class Program
{
    public static ILog Log { get; set; } = new NullLog();

    /// <summary>Only used to print command-line hints, which the app does not show.</summary>
    public static List<string> CommandAndArgs { get; } = ["KW1281Test"];

    private sealed class NullLog : ILog
    {
        public void Write(string message, LogDest dest) { }
        public void WriteLine(LogDest dest) { }
        public void WriteLine(string message, LogDest dest) { }
        public void Close() { }
        public void Dispose() { }
    }
}

/// <summary>
/// A phone has no console. Because this class sits in the same namespace as Greg's code, his
/// Console calls land here. Any loop that waits for a key is told that Q (quit) was pressed, so
/// nothing can hang; the app uses his non-interactive methods instead.
/// </summary>
internal static class Console
{
    public static bool IsInputRedirected => true;
    public static bool KeyAvailable => true;
    public static TextReader In => TextReader.Null;
    public static ConsoleKeyInfo ReadKey(bool intercept = false) => new('q', ConsoleKey.Q, false, false, false);
    public static (int Left, int Top) GetCursorPosition() => (0, 0);
    public static void SetCursorPosition(int left, int top) { }
    public static void Write(string? message) { }
    public static void WriteLine(string? message = null) { }
}
