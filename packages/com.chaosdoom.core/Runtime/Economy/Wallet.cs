#nullable enable
using System;

namespace ChaosDoom.Core.Economy
{
    public enum Currency
    {
        Sparks = 0,
        Prisms = 1,
        RiftTokens = 2
    }

    public readonly struct CurrencyTransaction
    {
        public Currency Currency { get; }
        public int Delta { get; }
        public int BalanceAfter { get; }
        public string Source { get; }

        public CurrencyTransaction(Currency currency, int delta, int balanceAfter, string source)
        {
            Currency = currency;
            Delta = delta;
            BalanceAfter = balanceAfter;
            Source = source;
        }
    }

    /// <summary>
    /// Client-visible wallet. The server remains the source of truth; this type
    /// mirrors grants and enforces the same caps locally so the UI cannot drift.
    /// </summary>
    public sealed class Wallet
    {
        public const int SoftCurrencyCap = 250_000;

        public int Sparks { get; private set; }
        public int Prisms { get; private set; }
        public int RiftTokens { get; private set; }

        public event Action<CurrencyTransaction>? Transaction;

        public Wallet(int sparks = 0, int prisms = 0, int riftTokens = 0)
        {
            if (sparks < 0) throw new ArgumentOutOfRangeException(nameof(sparks));
            if (prisms < 0) throw new ArgumentOutOfRangeException(nameof(prisms));
            if (riftTokens < 0) throw new ArgumentOutOfRangeException(nameof(riftTokens));

            Sparks = Math.Min(sparks, SoftCurrencyCap);
            Prisms = prisms;
            RiftTokens = riftTokens;
        }

        public int Balance(Currency currency) => currency switch
        {
            Currency.Sparks => Sparks,
            Currency.Prisms => Prisms,
            Currency.RiftTokens => RiftTokens,
            _ => throw new ArgumentOutOfRangeException(nameof(currency))
        };

        public bool CanAfford(Currency currency, int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            return Balance(currency) >= amount;
        }

        /// <summary>
        /// Adds currency. Soft currency is capped; excess is discarded exactly
        /// like the server-side grant. Emits a transaction only when something changes.
        /// </summary>
        public int Grant(Currency currency, int amount, string source = "grant")
        {
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (string.IsNullOrEmpty(source)) throw new ArgumentException("source is required", nameof(source));

            int before = Balance(currency);
            int after;

            switch (currency)
            {
                case Currency.Sparks:
                    after = Math.Min(SoftCurrencyCap, before + amount);
                    Sparks = after;
                    break;
                case Currency.Prisms:
                    after = before + amount;
                    Prisms = after;
                    break;
                case Currency.RiftTokens:
                    after = before + amount;
                    RiftTokens = after;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(currency));
            }

            int granted = after - before;
            if (granted > 0)
            {
                Transaction?.Invoke(new CurrencyTransaction(currency, granted, after, source));
            }

            return granted;
        }

        /// <summary>Spends currency if affordable. Returns false without mutating anything.</summary>
        public bool TrySpend(Currency currency, int amount, string source = "spend")
        {
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (string.IsNullOrEmpty(source)) throw new ArgumentException("source is required", nameof(source));
            if (!CanAfford(currency, amount)) return false;

            int after;
            switch (currency)
            {
                case Currency.Sparks:
                    Sparks -= amount;
                    after = Sparks;
                    break;
                case Currency.Prisms:
                    Prisms -= amount;
                    after = Prisms;
                    break;
                case Currency.RiftTokens:
                    RiftTokens -= amount;
                    after = RiftTokens;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(currency));
            }

            Transaction?.Invoke(new CurrencyTransaction(currency, -amount, after, source));
            return true;
        }

        /// <summary>Rift Tokens expire at season end and convert to Sparks.</summary>
        public int ExpireRiftTokens(int sparksPerToken = 1)
        {
            if (sparksPerToken < 0) throw new ArgumentOutOfRangeException(nameof(sparksPerToken));

            int tokens = RiftTokens;
            if (tokens <= 0) return 0;

            RiftTokens = 0;
            Transaction?.Invoke(new CurrencyTransaction(Currency.RiftTokens, -tokens, 0, "season_expiry"));
            int converted = Grant(Currency.Sparks, tokens * sparksPerToken, "rift_conversion");
            return converted;
        }
    }
}
