namespace Poe2Pricer.Core;

// The log grows with every look (several MB a week). At the start of the program a log over
// the limit is put aside as the one before — one is kept, the one before that is gone — and a
// new one begins. The size is looked at again while the program runs: it can stand in the tray
// for weeks, and the log grows all that time.
public static class LogFile
{
    public const long Limit = 2 * 1024 * 1024;

    // How many writes stand between two looks at the size: the ask costs a file length, and
    // a few hundred lines of overshoot are nothing against the limit.
    public const int LookEvery = 256;

    public static string Previous(string file) =>
        Path.Combine(Path.GetDirectoryName(file) ?? "", Path.GetFileNameWithoutExtension(file) + "-previous" + Path.GetExtension(file));

    // True: put aside. A log that cannot be moved (held by another run) stays and grows on.
    public static bool PutAside(string file, long limit = Limit)
    {
        try
        {
            var log = new FileInfo(file);
            if (!log.Exists || log.Length <= limit)
                return false;
            File.Move(file, Previous(file), overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // The same look, while the program runs: the caller's counter makes it once in LookEvery
    // asks, the first one included. True: put aside.
    public static bool PutAsideSoon(string file, ref int looks, long limit = Limit)
    {
        if (looks++ % LookEvery != 0)
            return false;
        return PutAside(file, limit);
    }
}
