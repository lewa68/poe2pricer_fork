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

    // A fork release is upstream's version with the last part raised: above the upstream
    // release it is made from and above the fork release before it (Velopack's packer takes
    // three numbers).
    [Fact]
    public static void AForkReleaseIsNewerThanWhatItIsMadeFrom()
    {
        That.True(UpdateCheck.Newer("1.6.0", "v1.6.1"), "the fork release over the upstream copy");
        That.True(UpdateCheck.Newer("1.6.1", "v1.6.2"), "the next fork release");
        That.True(UpdateCheck.Newer("1.6.2", "v1.6.3"), "the fork release of the next upstream release (1.6.1)");
        That.True(UpdateCheck.Newer("1.6.3", "v1.7.1"), "a later upstream release");
    }

    [Fact]
    public static void NothingOlderOrEqualIsNewer()
    {
        That.False(UpdateCheck.Newer("1.6.1", "v1.6.1"), "the same release");
        That.False(UpdateCheck.Newer("1.6.2", "v1.6.1"), "the fork release before");
        That.False(UpdateCheck.Newer("1.6.3", "v1.6.2"), "the fork release of the upstream release before");
        That.False(UpdateCheck.Newer("1.6.1", "v1.6.0"), "the upstream release itself");
        That.False(UpdateCheck.Newer("1.6.1", "v_"), "no version in the tag");
        That.Equal("1.6.1", UpdateCheck.VersionOf("v1.6.1"));
    }
}
