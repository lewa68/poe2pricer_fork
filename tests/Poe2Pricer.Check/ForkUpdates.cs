using System.Text.Json.Nodes;
using Poe2Pricer.Core;
using Poe2Pricer.Core.Market;

namespace Poe2Pricer.Check;

// What the fork changes in the program itself (FORK.md): where it updates from, and the
// versions it takes for newer.
public class ForkUpdates
{
    [Fact]
    public static void UpdatesComeFromTheFork()
    {
        That.Equal("https://github.com/lewa68/poe2pricer_fork", AppInfo.Repository);
        That.Equal("lewa68/poe2pricer_fork", UpdateCheck.Repository);
        That.Equal("https://github.com/lewa68/poe2pricer_fork/releases", UpdateCheck.ReleasesPage);
        That.True(AppInfo.UserAgent.EndsWith("(+" + AppInfo.Repository + ")"), AppInfo.UserAgent);
    }

    // A fork build is upstream's version with a fourth part: above the upstream release it is
    // made from, above the fork build before it, below the next upstream release.
    [Fact]
    public static void AForkBuildIsNewerThanWhatItIsMadeFrom()
    {
        That.True(UpdateCheck.Newer("1.6.0", "v1.6.0.1"), "the fork build over the upstream copy");
        That.True(UpdateCheck.Newer("1.6.0.1", "v1.6.0.2"), "the next fork build");
        That.True(UpdateCheck.Newer("1.6.0.9", "v1.6.1.1"), "the first fork build of the next upstream release");
        That.True(UpdateCheck.Newer("1.6.0.1", "v1.7.0.1"), "a later upstream release");
    }

    [Fact]
    public static void NothingOlderOrEqualIsNewer()
    {
        That.False(UpdateCheck.Newer("1.6.0.1", "v1.6.0.1"), "the same build");
        That.False(UpdateCheck.Newer("1.6.0.2", "v1.6.0.1"), "the fork build before");
        That.False(UpdateCheck.Newer("1.6.1.1", "v1.6.0.9"), "the last fork build of the upstream release before");
        That.False(UpdateCheck.Newer("1.6.0.1", "v1.6.0"), "the upstream release itself");
        That.False(UpdateCheck.Newer("1.6.0.1", "v_"), "no version in the tag");
        That.Equal("1.6.0.1", UpdateCheck.VersionOf("v1.6.0.1"));
    }
}
