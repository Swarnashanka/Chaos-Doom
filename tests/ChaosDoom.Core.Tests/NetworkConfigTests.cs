using ChaosDoom.Core.Content;

namespace ChaosDoom.Core.Tests;

/// <summary>
/// Guards the network configuration that the Unity client and the dedicated
/// server read at boot. The Fusion App ID is a public application identifier,
/// not a secret, so the shipped catalog is checked in and validated here.
/// </summary>
public sealed class NetworkConfigTests
{
    [Fact]
    public void NetworkConfig_HasFusionAppId()
    {
        var config = TestData.Load<NetworkConfigData>("network.json");

        Assert.True(
            Guid.TryParse(config.AppIdFusion, out _),
            $"AppIdFusion '{config.AppIdFusion}' is not a GUID.");
    }

    [Fact]
    public void NetworkConfig_HasPlayFabTitleId()
    {
        var config = TestData.Load<NetworkConfigData>("network.json");

        Assert.False(string.IsNullOrWhiteSpace(config.PlayFabTitleId));
        Assert.Matches("^[A-Z0-9]{4,8}$", config.PlayFabTitleId);
    }

    [Fact]
    public void NetworkConfig_MatchesAuthoritativeTickRate()
    {
        var config = TestData.Load<NetworkConfigData>("network.json");

        // The authoritative simulation is fixed at 30 Hz; a mismatch would make
        // the client's fixed-step buffer drift away from the server.
        Assert.Equal(ChaosDoom.Core.Simulation.MatchSimulation.TickRate, config.TickRate);
        Assert.NotEmpty(config.AppVersion);
        Assert.InRange(config.TickRate, 10, 120);
    }

    [Fact]
    public void NetworkConfig_DeclaresSessionDefaults()
    {
        var config = TestData.Load<NetworkConfigData>("network.json");

        Assert.Contains(config.Mode, new[] { "offline", "host", "server", "dedicated", "client" });
        Assert.False(string.IsNullOrWhiteSpace(config.SessionName));
        Assert.InRange(config.MaxPlayers, 2, 16);
    }

    [Theory]
    [InlineData(null, "offline")]
    [InlineData("", "offline")]
    [InlineData("  HOST ", "host")]
    [InlineData("Client", "client")]
    [InlineData("dedicated", "server")]
    [InlineData("typo", "offline")]
    public void ResolveMode_NormalisesOverrides(string? overrideMode, string expected)
    {
        var config = new NetworkConfigData();

        Assert.Equal(expected, config.ResolveMode(overrideMode));
    }

    [Fact]
    public void ResolveMode_PrefersTheOverrideOverTheConfiguredMode()
    {
        var config = new NetworkConfigData { Mode = "client" };

        Assert.Equal("host", config.ResolveMode("host"));
        Assert.Equal("client", config.ResolveMode(null));
        Assert.Equal("client", config.ResolveMode("  "));
    }

    [Fact]
    public void NetworkConfig_HasLaunchDefaults()
    {
        var config = TestData.Load<NetworkConfigData>("network.json");

        Assert.Equal("mode.tdm", NetworkConfigData.NormalizeGameMode(config.GameMode));
        Assert.Equal(16, config.MaxPlayers);
        Assert.InRange(config.DurationSeconds, 60f, 600f);
        Assert.Equal(0, config.ScoreLimit);
        Assert.False(string.IsNullOrWhiteSpace(config.Hero));
        Assert.False(config.IsFreeForAll);
    }

    [Theory]
    [InlineData(null, "mode.tdm")]
    [InlineData("", "mode.tdm")]
    [InlineData("tdm", "mode.tdm")]
    [InlineData("ffa", "mode.ffa")]
    [InlineData("FFA", "mode.ffa")]
    [InlineData(" mode.tdm ", "mode.tdm")]
    public void NormalizeGameMode_AddsCatalogPrefix(string? mode, string expected)
    {
        Assert.Equal(expected, NetworkConfigData.NormalizeGameMode(mode));
    }

    [Fact]
    public void IsFreeForAll_DependsOnNormalisedGameMode()
    {
        Assert.True(new NetworkConfigData { GameMode = "ffa" }.IsFreeForAll);
        Assert.True(new NetworkConfigData { GameMode = "mode.ffa" }.IsFreeForAll);
        Assert.False(new NetworkConfigData { GameMode = "mode.tdm" }.IsFreeForAll);
    }
}
