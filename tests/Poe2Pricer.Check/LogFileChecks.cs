using Poe2Pricer.Core;

namespace Poe2Pricer.Check;

// The log's own rotation (LogFile): a log grown over the limit is put aside as the one
// before, and the size is looked at again while the program runs — not only at its start —
// so a copy standing in the tray for weeks cannot grow without end.
public static class LogFileChecks
{
    [Fact]
    public static void AGrownLogIsPutAsideAndLookedAtAgainWhileWriting()
    {
        var folder = Path.Combine(Path.GetTempPath(), "poe2pricer-check-log-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(folder);
            var log = Path.Combine(folder, "log.txt");
            File.WriteAllText(log, new string('x', 300));
            That.True(LogFile.PutAside(log, 100), "grown over the limit: put aside");
            That.True(File.Exists(LogFile.Previous(log)), "the grown one is the previous now");
            That.False(File.Exists(log), "the next write begins a new one");

            // While the program runs: the first ask looks at once, the next ones stand by,
            // and the LookEveryth looks again — the log never grows far past the limit.
            int looks = 0;
            File.WriteAllText(log, new string('y', 300));
            That.True(LogFile.PutAsideSoon(log, ref looks, 100), "the first ask looks");
            File.WriteAllText(log, new string('z', 300));
            That.False(LogFile.PutAsideSoon(log, ref looks, 100), "the next ask stands by");
            That.True(File.Exists(log), "the standing-by ask moved nothing");
            for (var i = 0; i < LogFile.LookEvery - 1; i++)
                LogFile.PutAsideSoon(log, ref looks, 100);
            That.False(File.Exists(log), "the LookEveryth ask looked: the grown log is away again");
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
        }
    }
}
