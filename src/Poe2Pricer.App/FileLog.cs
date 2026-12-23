using System.IO;
using Poe2Pricer.Core;

namespace Poe2Pricer.App;

// %LOCALAPPDATA%\poe2pricer\log.txt: what the overlay saw and did, one line per event with the
// time. Written from the overlay control and image work threads. A log grown over the limit is
// put aside at the first line and looked at again while the program runs (LogFile) — a copy in
// the tray for weeks must not let it grow without end.
public static class FileLog
{
    private static readonly string File_ = Path.Combine(Settings.Folder, "log.txt");
    private static readonly Lock Gate = new();

    public static string Place => File_;

    // The writes between two looks at the log's size (LogFile.PutAsideSoon).
    private static int looks;

    public static void Write(string text)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Settings.Folder);
                LogFile.PutAsideSoon(File_, ref looks);
                File.AppendAllText(File_, $"{DateTime.Now:HH:mm:ss.fff} {text}{Environment.NewLine}");
            }
        }
        catch (IOException) { }
    }
}
