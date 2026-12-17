using ChaosDoom.Core.Economy;

namespace ChaosDoom.Core.Tests;

public sealed class WalletTests
{
    [Fact]
    public void Grant_AddsCurrencyAndRaisesTransaction()
    {
        var wallet = new Wallet();
        CurrencyTransaction? last = null;
        wallet.Transaction += tx => last = tx;

        int granted = wallet.Grant(Currency.Sparks, 100, "match_reward");

        Assert.Equal(100, granted);
        Assert.Equal(100, wallet.Sparks);
        Assert.NotNull(last);
        Assert.Equal(Currency.Sparks, last!.Value.Currency);
        Assert.Equal(100, last.Value.Delta);
        Assert.Equal("match_reward", last.Value.Source);
    }

    [Fact]
    public void Grant_ClampsSoftCurrencyAtCap()
    {
        var wallet = new Wallet(sparks: 249_900);

        int granted = wallet.Grant(Currency.Sparks, 1_000);

        Assert.Equal(100, granted);
        Assert.Equal(Wallet.SoftCurrencyCap, wallet.Sparks);
    }

    [Fact]
    public void PremiumCurrency_IsNotSoftCapped()
    {
        var wallet = new Wallet();
        int granted = wallet.Grant(Currency.Prisms, 500_000);

        Assert.Equal(500_000, granted);
        Assert.Equal(500_000, wallet.Prisms);
    }

    [Fact]
    public void Spend_SucceedsOnlyWhenAffordable()
    {
        var wallet = new Wallet(sparks: 300);

        Assert.False(wallet.TrySpend(Currency.Sparks, 400));
        Assert.Equal(300, wallet.Sparks);

        Assert.True(wallet.TrySpend(Currency.Sparks, 250, "skin"));
        Assert.Equal(50, wallet.Sparks);
    }

    [Fact]
    public void Spend_RaisesNegativeTransaction()
    {
        var wallet = new Wallet(prisms: 800);
        CurrencyTransaction? last = null;
        wallet.Transaction += tx => last = tx;

        wallet.TrySpend(Currency.Prisms, 800, "chaos_pass");

        Assert.NotNull(last);
        Assert.Equal(-800, last!.Value.Delta);
        Assert.Equal(0, last.Value.BalanceAfter);
        Assert.Equal(0, wallet.Prisms);
    }

    [Fact]
    public void ExpireRiftTokens_ConvertsToSparks()
    {
        var wallet = new Wallet(sparks: 100, riftTokens: 50);

        int converted = wallet.ExpireRiftTokens(sparksPerToken: 2);

        Assert.Equal(100, converted);
        Assert.Equal(0, wallet.RiftTokens);
        Assert.Equal(200, wallet.Sparks);
    }

    [Fact]
    public void Constructor_RejectsNegativeBalances()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Wallet(sparks: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Wallet(prisms: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Wallet(riftTokens: -1));
    }

    [Fact]
    public void GrantAndSpend_RejectNonPositiveAmounts()
    {
        var wallet = new Wallet();
        Assert.Throws<ArgumentOutOfRangeException>(() => wallet.Grant(Currency.Sparks, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => wallet.TrySpend(Currency.Sparks, 0));
    }
}
