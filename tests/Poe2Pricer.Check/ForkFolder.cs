using Poe2Pricer.Core;

namespace Poe2Pricer.Check;

// The fork's checks that need the settings folder run in a folder of their own
// (POE2PRICER_FOLDER, what Settings.Folder reads): the program's real folder is not touched.
static class ForkFolder
{
    public static void With(Action what)
    {
        var before = Environment.GetEnvironmentVariable("POE2PRICER_FOLDER");
        var folder = Path.Combine(Path.GetTempPath(), "poe2pricer-fork-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("POE2PRICER_FOLDER", folder);
        try
        {
            what();
        }
        finally
        {
            Environment.SetEnvironmentVariable("POE2PRICER_FOLDER", before);
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }
    }
}
