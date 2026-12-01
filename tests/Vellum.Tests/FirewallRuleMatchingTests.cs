using Vellum.Core.Services;
using Xunit;

namespace Vellum.Tests;

public class FirewallRuleMatchingTests
{
    private const string EnginePath = @"C:\Users\player\AppData\Local\Programs\Vellum\Vellum.TorrentEngine.exe";
    private const int PublicProfile = 4;

    private static FirewallRuleInfo Rule(
        string? applicationName = EnginePath,
        int direction = 1,
        int action = 1,
        bool enabled = true,
        int profiles = PublicProfile,
        int protocol = 6,
        string? localPorts = "*")
        => new(applicationName, direction, action, enabled, profiles, protocol, localPorts);

    [Fact]
    public void MatchingProgramRuleAllowsIncoming()
    {
        Assert.True(FirewallAccess.Matches(Rule(), EnginePath, 4245, PublicProfile));
    }

    [Fact]
    public void RuleForAnotherExecutableDoesNotMatch()
    {
        Assert.False(FirewallAccess.Matches(
            Rule(applicationName: @"C:\Temp\Vellum.TorrentEngine.exe"),
            EnginePath, 4245, PublicProfile));
    }

    [Fact]
    public void PortOnlyRuleDoesNotMatch()
    {
        // A port-only rule allows traffic but does not stop Windows from showing the
        // "allow this app" popup, so it must not be treated as an app authorization.
        Assert.False(FirewallAccess.Matches(
            Rule(applicationName: null),
            EnginePath, 4245, PublicProfile));
    }

    [Theory]
    [InlineData("*", 4245, true)]
    [InlineData("4240-4249", 4245, true)]
    [InlineData("4240-4249", 4250, false)]
    [InlineData("4240,4245,4250", 4245, true)]
    [InlineData("4240,4245,4250", 4246, false)]
    [InlineData("4240-4249,5000-5010", 5005, true)]
    public void LocalPortsMustCoverPeerPort(string ports, int port, bool expected)
    {
        Assert.Equal(expected, FirewallAccess.Matches(
            Rule(localPorts: ports), EnginePath, port, PublicProfile));
    }

    [Fact]
    public void RuleMustCoverActiveNetworkProfile()
    {
        Assert.False(FirewallAccess.Matches(
            Rule(profiles: 2 /* private */), EnginePath, 4245, PublicProfile));
    }

    [Fact]
    public void AllProfilesRuleMatchesAnyActiveProfile()
    {
        Assert.True(FirewallAccess.Matches(
            Rule(profiles: 0x7FFFFFFF), EnginePath, 4245, PublicProfile));
    }

    [Fact]
    public void DisabledBlockAndOutboundRulesDoNotMatch()
    {
        Assert.False(FirewallAccess.Matches(Rule(enabled: false), EnginePath, 4245, PublicProfile));
        Assert.False(FirewallAccess.Matches(Rule(action: 0), EnginePath, 4245, PublicProfile));
        Assert.False(FirewallAccess.Matches(Rule(direction: 2), EnginePath, 4245, PublicProfile));
    }

    [Fact]
    public void AnyProtocolRuleMatchesTcpAndUdp()
    {
        Assert.True(FirewallAccess.Matches(
            Rule(protocol: 256), EnginePath, 4245, PublicProfile));
    }

    [Fact]
    public void PathComparisonIgnoresCaseAndQuotes()
    {
        Assert.True(FirewallAccess.Matches(
            Rule(applicationName: "\"" + EnginePath.ToUpperInvariant() + "\""),
            EnginePath, 4245, PublicProfile));
    }
}
