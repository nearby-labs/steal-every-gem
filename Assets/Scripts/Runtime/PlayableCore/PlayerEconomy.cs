using System;
using System.Collections.Generic;

namespace StealEveryGem.PlayableCore
{
    public sealed class SaleLine
    {
        public SaleLine(GemTypeId type, ulong count, long unitPriceCents, long subtotalCents)
        {
            Type = type;
            Count = count;
            UnitPriceCents = unitPriceCents;
            SubtotalCents = subtotalCents;
        }

        public GemTypeId Type { get; }
        public ulong Count { get; }
        public long UnitPriceCents { get; }
        public long SubtotalCents { get; }
    }

    public sealed class SaleReceipt
    {
        public SaleReceipt(List<SaleLine> lines, long totalCents)
        {
            Lines = lines;
            TotalCents = totalCents;
        }

        public List<SaleLine> Lines { get; }
        public long TotalCents { get; }
    }

    /// <summary>
    /// Player/team economy and inventory state. Money is integer cents, gem counts are integer units,
    /// and all purchases/sales are atomic deterministic transactions.
    /// </summary>
    public sealed class PlayerEconomy
    {
        private readonly bool[] ownedTools = new bool[EconomyCatalog.ToolCount];
        private readonly int[] gemValueBasisPoints = new int[GemCatalog.GemTypeCount];
        private int bagCapacityBasisPoints = 10_000;

        private readonly FacetProgression facets;

        public PlayerEconomy()
            : this(new FacetProgression())
        {
        }

        internal PlayerEconomy(FacetProgression facets)
        {
            this.facets = facets;
            BagCounts = new GemCountSet();
            FencedCounts = new GemCountSet();
            ownedTools[(int)ToolId.BareHands] = true;
            EquippedTool = ToolId.BareHands;
            for (int i = 0; i < gemValueBasisPoints.Length; i++)
            {
                gemValueBasisPoints[i] = 10_000;
            }
        }

        public long WalletCents { get; private set; }
        public long LifetimeFencedCents { get; private set; }
        public int BagIndex { get; private set; }
        public ToolId EquippedTool { get; private set; }
        public ChamberId ReachedChamber { get; internal set; } = ChamberId.Vault;
        public GemCountSet BagCounts { get; }
        public GemCountSet FencedCounts { get; }

        public ulong BagTotal => BagCounts.Total;

        public ulong BagCapacity
        {
            get
            {
                ulong baseCapacity = EconomyCatalog.GetBag(BagIndex).Capacity;
                return (ulong)(((decimal)baseCapacity * GetBagCapacityBasisPoints()) / 10_000m);
            }
        }

        public ulong RemainingBagCapacity => BagTotal >= BagCapacity ? 0UL : BagCapacity - BagTotal;

        public bool IsBagFull => BagTotal >= BagCapacity;

        public bool OwnsTool(ToolId tool)
        {
            return ownedTools[(int)tool];
        }

        public bool TryEquip(ToolId tool)
        {
            if (!OwnsTool(tool))
            {
                return false;
            }

            EquippedTool = tool;
            return true;
        }

        public bool CanPurchaseTool(ToolId tool)
        {
            if (tool == ToolId.BareHands || OwnsTool(tool))
            {
                return false;
            }

            ToolDefinition definition = EconomyCatalog.GetTool(tool);
            if (ReachedChamber < definition.UnlockChamber)
            {
                return false;
            }

            if (WalletCents < definition.PriceCents)
            {
                return false;
            }

            int index = (int)tool;
            return index == 1 || ownedTools[index - 1];
        }

        public bool TryPurchaseTool(ToolId tool)
        {
            if (!CanPurchaseTool(tool))
            {
                return false;
            }

            ToolDefinition definition = EconomyCatalog.GetTool(tool);
            WalletCents -= definition.PriceCents;
            ownedTools[(int)tool] = true;
            EquippedTool = tool;
            return true;
        }

        public bool CanPurchaseNextBag()
        {
            int next = BagIndex + 1;
            return next < EconomyCatalog.BagCount && WalletCents >= EconomyCatalog.GetBag(next).PriceCents;
        }

        public bool TryPurchaseNextBag()
        {
            if (!CanPurchaseNextBag())
            {
                return false;
            }

            BagDefinition next = EconomyCatalog.GetBag(BagIndex + 1);
            WalletCents -= next.PriceCents;
            BagIndex++;
            return true;
        }

        public ulong AddToBag(GemCountSet gems)
        {
            ulong acceptedTotal = 0;
            ulong remainingCapacity = RemainingBagCapacity;
            for (int i = 0; i < GemCatalog.GemTypeCount && remainingCapacity > 0; i++)
            {
                var type = (GemTypeId)i;
                ulong offered = gems[type];
                if (offered == 0)
                {
                    continue;
                }

                ulong accepted = Math.Min(offered, remainingCapacity);
                BagCounts[type] = checked(BagCounts[type] + accepted);
                gems[type] -= accepted;
                remainingCapacity -= accepted;
                acceptedTotal = checked(acceptedTotal + accepted);
            }

            return acceptedTotal;
        }

        public SaleReceipt FenceBag()
        {
            var lines = new List<SaleLine>();
            long totalCents = 0;
            for (int i = 0; i < GemCatalog.GemTypeCount; i++)
            {
                var type = (GemTypeId)i;
                ulong count = BagCounts[type];
                if (count == 0)
                {
                    continue;
                }

                long unitPrice = GetUnitPriceCents(type);
                long subtotal = checked((long)count * unitPrice);
                _ = checked(FencedCounts[type] + count);
                lines.Add(new SaleLine(type, count, unitPrice, subtotal));
                totalCents = checked(totalCents + subtotal);
            }

            long nextWalletCents = checked(WalletCents + totalCents);
            long nextLifetimeFencedCents = checked(LifetimeFencedCents + totalCents);

            for (int i = 0; i < lines.Count; i++)
            {
                SaleLine line = lines[i];
                FencedCounts[line.Type] = checked(FencedCounts[line.Type] + line.Count);
            }

            BagCounts.Clear();
            WalletCents = nextWalletCents;
            LifetimeFencedCents = nextLifetimeFencedCents;
            return new SaleReceipt(lines, totalCents);
        }

        public long GetUnitPriceCents(GemTypeId type)
        {
            long basePrice = GemCatalog.Get(type).BaseValueCents;
            return (long)(((decimal)basePrice * GetGemValueBasisPoints(type)) / 10_000m);
        }

        public void AddGemValueBasisPoints(GemTypeId type, int additiveBasisPoints)
        {
            long updated = (long)gemValueBasisPoints[(int)type] + additiveBasisPoints;
            gemValueBasisPoints[(int)type] = (int)Math.Clamp(updated, 0L, 20_000L);
        }

        public void AddBagCapacityBasisPoints(int additiveBasisPoints)
        {
            bagCapacityBasisPoints = (int)Math.Clamp((long)bagCapacityBasisPoints + additiveBasisPoints, 10_000L, 20_000L);
        }

        public int GetGemValueBasisPoints(GemTypeId type)
        {
            return (int)Math.Clamp((long)gemValueBasisPoints[(int)type] + facets.GemValueBonusBasisPoints(type), 0L, 20_000L);
        }

        public int GetBagCapacityBasisPoints()
        {
            return checked(bagCapacityBasisPoints + facets.BagCapacityBonusBasisPoints);
        }

        public ulong FencedTotalForChamber(ChamberId chamber)
        {
            ulong total = 0;
            foreach (GemDefinition layer in GemCatalog.GetChamber(chamber).Layers)
            {
                total = checked(total + FencedCounts[layer.Id]);
            }

            return total;
        }

        public bool IsChamberFenced(ChamberId chamber)
        {
            return FencedTotalForChamber(chamber) >= GemCatalog.GetChamber(chamber).TotalGems;
        }

        public void RestoreWallet(long walletCents, long lifetimeFencedCents)
        {
            if (walletCents < 0 || lifetimeFencedCents < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(walletCents), "Money cannot be negative.");
            }

            WalletCents = walletCents;
            LifetimeFencedCents = lifetimeFencedCents;
        }

        public void RestoreProgress(int bagIndex, bool[] toolOwnership, ToolId equippedTool)
        {
            if (bagIndex < 0 || bagIndex >= EconomyCatalog.BagCount)
            {
                throw new ArgumentOutOfRangeException(nameof(bagIndex));
            }

            if (toolOwnership == null || toolOwnership.Length != EconomyCatalog.ToolCount)
            {
                throw new ArgumentException("Tool ownership array has the wrong length.", nameof(toolOwnership));
            }

            if (!toolOwnership[(int)equippedTool])
            {
                throw new ArgumentException("Equipped tool must be owned.", nameof(equippedTool));
            }

            BagIndex = bagIndex;
            Array.Copy(toolOwnership, ownedTools, ownedTools.Length);
            EquippedTool = equippedTool;
        }
    }
}
