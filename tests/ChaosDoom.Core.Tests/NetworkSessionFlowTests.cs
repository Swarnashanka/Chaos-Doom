using ChaosDoom.Core.Networking;

namespace ChaosDoom.Core.Tests;

/// <summary>
/// Verifies the session lifecycle state machine and player-facing failure
/// messaging used by the LAN host/client recovery screens.
/// </summary>
public sealed class NetworkSessionFlowTests
{
    [Fact]
    public void Flow_StartsIdle()
    {
        var flow = new NetworkSessionFlow();

        Assert.Equal(NetworkSessionState.Idle, flow.State);
        Assert.Equal(NetworkSessionFailure.None, flow.Failure);
        Assert.Equal(string.Empty, flow.Detail);
        Assert.False(flow.IsConnecting);
        Assert.False(flow.IsConnected);
        Assert.False(flow.IsMatchOver);
        Assert.False(flow.IsTerminal);
        Assert.False(flow.CanRetry);
        Assert.Equal("IDLE", flow.Title);
        Assert.Equal("IDLE", flow.Message);
        Assert.Equal(string.Empty, flow.RecoveryHint);
    }

    [Fact]
    public void Flow_HappyPathConnectingConnectedInMatchMatchOverRematch()
    {
        var flow = new NetworkSessionFlow();

        flow.BeginConnecting();
        Assert.Equal(NetworkSessionState.Connecting, flow.State);
        Assert.True(flow.IsConnecting);
        Assert.False(flow.IsConnected);
        Assert.False(flow.IsTerminal);
        Assert.Equal("CONNECTING", flow.Title);

        flow.MarkConnected();
        Assert.Equal(NetworkSessionState.Connected, flow.State);
        Assert.True(flow.IsConnected);
        Assert.False(flow.IsConnecting);
        Assert.Equal("CONNECTED", flow.Title);

        flow.MarkInMatch();
        Assert.Equal(NetworkSessionState.InMatch, flow.State);
        Assert.True(flow.IsConnected);
        Assert.Equal("MATCH LIVE", flow.Title);

        flow.MarkMatchOver();
        Assert.Equal(NetworkSessionState.MatchOver, flow.State);
        Assert.True(flow.IsMatchOver);
        Assert.True(flow.IsConnected);
        Assert.Equal("MATCH OVER", flow.Title);
        Assert.False(string.IsNullOrWhiteSpace(flow.RecoveryHint));

        // A rematch transitions match-over straight back into a live match.
        flow.MarkInMatch();
        Assert.Equal(NetworkSessionState.InMatch, flow.State);
        Assert.Equal(NetworkSessionFailure.None, flow.Failure);
        Assert.Equal(string.Empty, flow.Detail);
    }

    [Fact]
    public void Flow_IgnoresOutOfOrderHappyPathTransitions()
    {
        var flow = new NetworkSessionFlow();

        flow.MarkConnected();
        Assert.Equal(NetworkSessionState.Idle, flow.State);

        flow.BeginConnecting();
        flow.MarkMatchOver();
        Assert.Equal(NetworkSessionState.Connecting, flow.State);

        flow.MarkConnected();
        flow.MarkConnected();
        Assert.Equal(NetworkSessionState.Connected, flow.State);

        flow.MarkMatchOver();
        Assert.Equal(NetworkSessionState.Connected, flow.State);
    }

    [Fact]
    public void Flow_MarkInMatchAllowedFromConnectingThroughMatchOver()
    {
        NetworkSessionState[] allowed =
        {
            NetworkSessionState.Connecting,
            NetworkSessionState.Connected,
            NetworkSessionState.InMatch,
            NetworkSessionState.MatchOver
        };

        foreach (NetworkSessionState start in allowed)
        {
            var flow = new NetworkSessionFlow();
            Reach(flow, start);
            flow.MarkInMatch();
            Assert.Equal(NetworkSessionState.InMatch, flow.State);
        }

        var idle = new NetworkSessionFlow();
        idle.MarkInMatch();
        Assert.Equal(NetworkSessionState.Idle, idle.State);

        var failed = new NetworkSessionFlow();
        failed.BeginConnecting();
        failed.Fail(NetworkSessionFailure.Timeout);
        failed.MarkInMatch();
        Assert.Equal(NetworkSessionState.Failed, failed.State);
    }

    [Theory]
    [InlineData(NetworkSessionFailure.InvalidAddress, "INVALID HOST ADDRESS")]
    [InlineData(NetworkSessionFailure.HostRefused, "HOST REFUSED CONNECTION")]
    [InlineData(NetworkSessionFailure.Timeout, "HOST DID NOT ANSWER")]
    [InlineData(NetworkSessionFailure.HostUnreachable, "HOST UNREACHABLE")]
    [InlineData(NetworkSessionFailure.HostClosed, "HOST CLOSED THE MATCH")]
    [InlineData(NetworkSessionFailure.ConnectionLost, "CONNECTION LOST")]
    [InlineData(NetworkSessionFailure.SessionFull, "SESSION FULL")]
    [InlineData(NetworkSessionFailure.HostStartFailed, "COULD NOT START LAN HOST")]
    [InlineData(NetworkSessionFailure.ConnectionFailed, "CONNECTION FAILED")]
    [InlineData(NetworkSessionFailure.ProtocolMismatch, "VERSION MISMATCH")]
    public void Flow_FailureHasTitleDetailHintAndRecovery(
        NetworkSessionFailure failure,
        string expectedTitle)
    {
        var flow = new NetworkSessionFlow();
        flow.BeginConnecting();
        flow.Fail(failure);

        Assert.Equal(NetworkSessionState.Failed, flow.State);
        Assert.Equal(failure, flow.Failure);
        Assert.True(flow.IsTerminal);
        Assert.True(flow.CanRetry);
        Assert.Equal(expectedTitle, flow.Title);
        Assert.False(string.IsNullOrWhiteSpace(flow.Detail));
        Assert.False(string.IsNullOrWhiteSpace(flow.RecoveryHint));
        Assert.Equal($"{expectedTitle}: {flow.Detail}", flow.Message);
        Assert.Equal(expectedTitle, NetworkSessionFlow.TitleFor(failure));
        Assert.False(string.IsNullOrWhiteSpace(NetworkSessionFlow.RecoveryHintFor(failure)));
        Assert.False(string.IsNullOrWhiteSpace(NetworkSessionFlow.DefaultDetailFor(failure)));
    }

    [Fact]
    public void Flow_FailAndDisconnectUseCustomDetailAndSafeDefaults()
    {
        var flow = new NetworkSessionFlow();
        flow.BeginConnecting();
        flow.Fail(NetworkSessionFailure.Timeout, "  Host 192.168.43.1 timed out.  ");
        Assert.Equal("Host 192.168.43.1 timed out.", flow.Detail);
        Assert.Equal("HOST DID NOT ANSWER: Host 192.168.43.1 timed out.", flow.Message);

        // Blank details fall back to the reason's default description.
        flow.BeginConnecting();
        flow.Fail(NetworkSessionFailure.SessionFull, "   ");
        Assert.Equal(NetworkSessionFlow.DefaultDetailFor(NetworkSessionFailure.SessionFull), flow.Detail);

        // A None reason is coerced into a concrete failure.
        flow.Fail(NetworkSessionFailure.None);
        Assert.Equal(NetworkSessionFailure.ConnectionFailed, flow.Failure);
        Assert.Equal(NetworkSessionFlow.DefaultDetailFor(NetworkSessionFailure.ConnectionFailed), flow.Detail);

        flow.Disconnect(NetworkSessionFailure.HostClosed, "The host ended the session.");
        Assert.Equal(NetworkSessionState.Disconnected, flow.State);
        Assert.Equal(NetworkSessionFailure.HostClosed, flow.Failure);
        Assert.True(flow.IsTerminal);
        Assert.True(flow.CanRetry);
        Assert.Equal("HOST CLOSED THE MATCH: The host ended the session.", flow.Message);

        flow.Disconnect(NetworkSessionFailure.None);
        Assert.Equal(NetworkSessionFailure.ConnectionLost, flow.Failure);
        Assert.Equal(
            NetworkSessionFlow.DefaultDetailFor(NetworkSessionFailure.ConnectionLost),
            flow.Detail);
    }

    [Fact]
    public void Flow_CloseIsStickyAndClearsRecovery()
    {
        var flow = new NetworkSessionFlow();
        flow.BeginConnecting();
        flow.Fail(NetworkSessionFailure.Timeout);
        Assert.True(flow.CanRetry);

        flow.Close();
        Assert.Equal(NetworkSessionState.Closed, flow.State);
        Assert.Equal(NetworkSessionFailure.None, flow.Failure);
        Assert.Equal(string.Empty, flow.Detail);
        Assert.True(flow.IsTerminal);
        Assert.False(flow.CanRetry);
        Assert.False(flow.IsConnected);
        Assert.Equal("SESSION CLOSED", flow.Title);
        Assert.Equal("SESSION CLOSED", flow.Message);

        // Late transport events must not overwrite a deliberate close.
        flow.Fail(NetworkSessionFailure.ConnectionLost);
        Assert.Equal(NetworkSessionState.Closed, flow.State);
        flow.Disconnect(NetworkSessionFailure.HostClosed);
        Assert.Equal(NetworkSessionState.Closed, flow.State);
        Assert.Equal(NetworkSessionFailure.None, flow.Failure);
    }

    [Fact]
    public void Flow_ResetAndBeginConnectingClearPreviousFailure()
    {
        var flow = new NetworkSessionFlow();
        flow.BeginConnecting();
        flow.Fail(NetworkSessionFailure.HostRefused, "refused");
        Assert.True(flow.CanRetry);

        // BeginConnecting is the retry transition and clears stale details.
        flow.BeginConnecting();
        Assert.Equal(NetworkSessionState.Connecting, flow.State);
        Assert.Equal(NetworkSessionFailure.None, flow.Failure);
        Assert.Equal(string.Empty, flow.Detail);
        Assert.False(flow.IsTerminal);
        Assert.False(flow.CanRetry);

        flow.BeginConnecting();
        flow.Disconnect(NetworkSessionFailure.ConnectionLost);
        flow.Reset();
        Assert.Equal(NetworkSessionState.Idle, flow.State);
        Assert.Equal(NetworkSessionFailure.None, flow.Failure);
        Assert.Equal(string.Empty, flow.Detail);

        flow.Close();
        flow.BeginConnecting();
        Assert.Equal(NetworkSessionState.Connecting, flow.State);
        Assert.Equal(NetworkSessionFailure.None, flow.Failure);
    }

    [Fact]
    public void Flow_TitleFallsBackToStateForNoFailure()
    {
        Assert.Equal("IDLE", NetworkSessionFlow.TitleFor(NetworkSessionFailure.None, NetworkSessionState.Idle));
        Assert.Equal("CONNECTING", NetworkSessionFlow.TitleFor(NetworkSessionFailure.None, NetworkSessionState.Connecting));
        Assert.Equal("CONNECTED", NetworkSessionFlow.TitleFor(NetworkSessionFailure.None, NetworkSessionState.Connected));
        Assert.Equal("MATCH LIVE", NetworkSessionFlow.TitleFor(NetworkSessionFailure.None, NetworkSessionState.InMatch));
        Assert.Equal("MATCH OVER", NetworkSessionFlow.TitleFor(NetworkSessionFailure.None, NetworkSessionState.MatchOver));
        Assert.Equal("DISCONNECTED", NetworkSessionFlow.TitleFor(NetworkSessionFailure.None, NetworkSessionState.Disconnected));
        Assert.Equal("CONNECTION FAILED", NetworkSessionFlow.TitleFor(NetworkSessionFailure.None, NetworkSessionState.Failed));
        Assert.Equal("SESSION CLOSED", NetworkSessionFlow.TitleFor(NetworkSessionFailure.None, NetworkSessionState.Closed));
        Assert.Equal(string.Empty, NetworkSessionFlow.RecoveryHintFor(NetworkSessionFailure.None, NetworkSessionState.Idle));
        Assert.Equal(string.Empty, NetworkSessionFlow.DefaultDetailFor(NetworkSessionFailure.None));
    }

    private static void Reach(NetworkSessionFlow flow, NetworkSessionState state)
    {
        switch (state)
        {
            case NetworkSessionState.Connecting:
                flow.BeginConnecting();
                break;
            case NetworkSessionState.Connected:
                flow.BeginConnecting();
                flow.MarkConnected();
                break;
            case NetworkSessionState.InMatch:
                flow.BeginConnecting();
                flow.MarkConnected();
                flow.MarkInMatch();
                break;
            case NetworkSessionState.MatchOver:
                flow.BeginConnecting();
                flow.MarkConnected();
                flow.MarkInMatch();
                flow.MarkMatchOver();
                break;
        }
    }
}
