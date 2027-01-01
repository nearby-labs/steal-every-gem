using System;
using System.Collections.Generic;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class EconomyProgressionContext
    {
        private readonly HashSet<string> _ownedItemIds;

        public EconomyProgressionContext(
            IEnumerable<string> ownedItemIds,
            long lifetimeGemsFenced,
            Money lifetimeMoneyFenced,
            VaultChamber highestChamber)
        {
            if (ownedItemIds == null)
            {
                throw new ArgumentNullException(nameof(ownedItemIds));
            }

            _ownedItemIds = new HashSet<string>(ownedItemIds, StringComparer.Ordinal);
            LifetimeGemsFenced = lifetimeGemsFenced;
            LifetimeMoneyFenced = lifetimeMoneyFenced;
            HighestChamber = highestChamber;
        }

        public long LifetimeGemsFenced { get; }
        public Money LifetimeMoneyFenced { get; }
        public VaultChamber HighestChamber { get; }

        public bool OwnsItem(string itemId)
        {
            return itemId != null && _ownedItemIds.Contains(itemId);
        }

        public string[] CreateSortedOwnedItemArray()
        {
            var items = new string[_ownedItemIds.Count];
            _ownedItemIds.CopyTo(items);
            Array.Sort(items, StringComparer.Ordinal);
            return items;
        }
    }
}
