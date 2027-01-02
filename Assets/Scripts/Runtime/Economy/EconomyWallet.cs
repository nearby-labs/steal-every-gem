#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Save;

namespace StealEveryGem.Economy
{
    [Serializable]
    public sealed class EconomyWalletSaveState
    {
        public long DollarCents;
        public long CaratMilliUnits;
        public long LifetimeDollarCentsEarned;
        public long LifetimeDollarCentsSpent;
        public long LifetimeCaratMilliUnitsEarned;
        public long LifetimeCaratMilliUnitsSpent;
    }

    /// <summary>
    /// Shared fixed-point wallet. Dollars are cents and carats are milli-carats exactly as required by the
    /// foundation contract; no floating-point currency enters simulation state.
    /// </summary>
    public sealed class EconomyWallet : IWallet, ISaveSectionSource
    {
        private readonly IEventBus? _events;
        private long _dollarCents;
        private long _caratMilliUnits;
        private long _lifetimeDollarCentsEarned;
        private long _lifetimeDollarCentsSpent;
        private long _lifetimeCaratMilliUnitsEarned;
        private long _lifetimeCaratMilliUnitsSpent;

        public EconomyWallet(IEventBus? events = null)
        {
            _events = events;
        }

        public string SaveSectionKey => "economy.wallet";

        public int SaveSectionVersion => 1;

        public long LifetimeDollarCentsEarned => _lifetimeDollarCentsEarned;
        public long LifetimeDollarCentsSpent => _lifetimeDollarCentsSpent;
        public long LifetimeCaratMilliUnitsEarned => _lifetimeCaratMilliUnitsEarned;
        public long LifetimeCaratMilliUnitsSpent => _lifetimeCaratMilliUnitsSpent;

        public long GetBalance(CurrencyKind kind)
        {
            ValidateKind(kind);
            return kind == CurrencyKind.Dollars ? _dollarCents : _caratMilliUnits;
        }

        public bool CanAfford(CurrencyAmount amount)
        {
            ValidateAmount(amount);
            return GetBalance(amount.Kind) >= amount.MinorUnits;
        }

        public void Deposit(CurrencyAmount amount, CurrencyTransactionReason reason)
        {
            ValidateAmount(amount);
            if (amount.MinorUnits == 0L)
            {
                return;
            }

            long next = checked(GetBalance(amount.Kind) + amount.MinorUnits);
            if (amount.Kind == CurrencyKind.Dollars)
            {
                long nextLifetime = checked(_lifetimeDollarCentsEarned + amount.MinorUnits);
                SetBalance(amount.Kind, next);
                _lifetimeDollarCentsEarned = nextLifetime;
            }
            else
            {
                long nextLifetime = checked(_lifetimeCaratMilliUnitsEarned + amount.MinorUnits);
                SetBalance(amount.Kind, next);
                _lifetimeCaratMilliUnitsEarned = nextLifetime;
            }

            Publish(amount.Kind, amount.MinorUnits, next, reason);
        }

        public bool TrySpend(CurrencyAmount amount, CurrencyTransactionReason reason)
        {
            ValidateAmount(amount);
            if (amount.MinorUnits == 0L)
            {
                return true;
            }

            long balance = GetBalance(amount.Kind);
            if (balance < amount.MinorUnits)
            {
                return false;
            }

            long next = checked(balance - amount.MinorUnits);
            if (amount.Kind == CurrencyKind.Dollars)
            {
                long nextLifetime = checked(_lifetimeDollarCentsSpent + amount.MinorUnits);
                SetBalance(amount.Kind, next);
                _lifetimeDollarCentsSpent = nextLifetime;
            }
            else
            {
                long nextLifetime = checked(_lifetimeCaratMilliUnitsSpent + amount.MinorUnits);
                SetBalance(amount.Kind, next);
                _lifetimeCaratMilliUnitsSpent = nextLifetime;
            }

            Publish(amount.Kind, -amount.MinorUnits, next, reason);
            return true;
        }

        public WalletSnapshot CaptureState()
        {
            return new WalletSnapshot
            {
                DollarCents = _dollarCents,
                CaratMilliUnits = _caratMilliUnits
            };
        }

        public void RestoreState(WalletSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            ValidateNonNegative(snapshot.DollarCents, nameof(snapshot.DollarCents));
            ValidateNonNegative(snapshot.CaratMilliUnits, nameof(snapshot.CaratMilliUnits));
            RestoreBalance(CurrencyKind.Dollars, snapshot.DollarCents);
            RestoreBalance(CurrencyKind.Carats, snapshot.CaratMilliUnits);
        }

        public string CaptureSaveSection(ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            return serializer.Serialize(new EconomyWalletSaveState
            {
                DollarCents = _dollarCents,
                CaratMilliUnits = _caratMilliUnits,
                LifetimeDollarCentsEarned = _lifetimeDollarCentsEarned,
                LifetimeDollarCentsSpent = _lifetimeDollarCentsSpent,
                LifetimeCaratMilliUnitsEarned = _lifetimeCaratMilliUnitsEarned,
                LifetimeCaratMilliUnitsSpent = _lifetimeCaratMilliUnitsSpent
            });
        }

        public void RestoreSaveSection(string json, int version, ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            if (version != SaveSectionVersion)
            {
                throw new InvalidOperationException($"Unsupported wallet save version {version}; a migration must be registered first.");
            }

            EconomyWalletSaveState state = serializer.Deserialize<EconomyWalletSaveState>(json);
            ValidateNonNegative(state.DollarCents, nameof(state.DollarCents));
            ValidateNonNegative(state.CaratMilliUnits, nameof(state.CaratMilliUnits));
            ValidateNonNegative(state.LifetimeDollarCentsEarned, nameof(state.LifetimeDollarCentsEarned));
            ValidateNonNegative(state.LifetimeDollarCentsSpent, nameof(state.LifetimeDollarCentsSpent));
            ValidateNonNegative(state.LifetimeCaratMilliUnitsEarned, nameof(state.LifetimeCaratMilliUnitsEarned));
            ValidateNonNegative(state.LifetimeCaratMilliUnitsSpent, nameof(state.LifetimeCaratMilliUnitsSpent));

            RestoreBalance(CurrencyKind.Dollars, state.DollarCents);
            RestoreBalance(CurrencyKind.Carats, state.CaratMilliUnits);
            _lifetimeDollarCentsEarned = state.LifetimeDollarCentsEarned;
            _lifetimeDollarCentsSpent = state.LifetimeDollarCentsSpent;
            _lifetimeCaratMilliUnitsEarned = state.LifetimeCaratMilliUnitsEarned;
            _lifetimeCaratMilliUnitsSpent = state.LifetimeCaratMilliUnitsSpent;
        }

        private void RestoreBalance(CurrencyKind kind, long next)
        {
            long previous = GetBalance(kind);
            SetBalance(kind, next);
            long delta = next - previous;
            if (delta != 0L)
            {
                Publish(kind, delta, next, CurrencyTransactionReason.Restore);
            }
        }

        private void SetBalance(CurrencyKind kind, long value)
        {
            if (kind == CurrencyKind.Dollars)
            {
                _dollarCents = value;
            }
            else
            {
                _caratMilliUnits = value;
            }
        }

        private void Publish(CurrencyKind kind, long delta, long balance, CurrencyTransactionReason reason)
        {
            if (_events != null)
            {
                _events.Publish(new WalletBalanceChangedEvent(kind, delta, balance, reason));
            }
        }

        private static void ValidateAmount(CurrencyAmount amount)
        {
            ValidateKind(amount.Kind);
            if (amount.MinorUnits < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "Currency amounts cannot be negative.");
            }
        }

        private static void ValidateKind(CurrencyKind kind)
        {
            if (!Enum.IsDefined(typeof(CurrencyKind), kind))
            {
                throw new ArgumentOutOfRangeException(nameof(kind), "Unsupported currency kind.");
            }
        }

        private static void ValidateNonNegative(long value, string name)
        {
            if (value < 0L)
            {
                throw new InvalidOperationException($"Wallet field {name} cannot be negative.");
            }
        }
    }
}
