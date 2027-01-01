#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Fixed-capacity exact gem composition for the canonical fifteen-gem catalog.
    /// Keeping counts in fields makes replicated excavation events allocation-free in steady-state hot paths;
    /// variable arrays are produced only at snapshot/UI boundaries through ToArray.
    /// </summary>
    public struct CoopGemComposition : IEquatable<CoopGemComposition>
    {
        public long Sapphire;
        public long Emerald;
        public long Amethyst;
        public long Ruby;
        public long Diamond;
        public long Topaz;
        public long Aquamarine;
        public long Garnet;
        public long Tanzanite;
        public long Alexandrite;
        public long Peridot;
        public long Spinel;
        public long FireOpal;
        public long BlackDiamond;
        public long RedDiamond;

        public bool IsEmpty => Sapphire == 0 && Emerald == 0 && Amethyst == 0 && Ruby == 0 && Diamond == 0 &&
                               Topaz == 0 && Aquamarine == 0 && Garnet == 0 && Tanzanite == 0 && Alexandrite == 0 &&
                               Peridot == 0 && Spinel == 0 && FireOpal == 0 && BlackDiamond == 0 && RedDiamond == 0;

        public long TotalCount
        {
            get
            {
                checked
                {
                    return Sapphire + Emerald + Amethyst + Ruby + Diamond +
                           Topaz + Aquamarine + Garnet + Tanzanite + Alexandrite +
                           Peridot + Spinel + FireOpal + BlackDiamond + RedDiamond;
                }
            }
        }

        public int EntryCount
        {
            get
            {
                int count = 0;
                if (Sapphire != 0) count++;
                if (Emerald != 0) count++;
                if (Amethyst != 0) count++;
                if (Ruby != 0) count++;
                if (Diamond != 0) count++;
                if (Topaz != 0) count++;
                if (Aquamarine != 0) count++;
                if (Garnet != 0) count++;
                if (Tanzanite != 0) count++;
                if (Alexandrite != 0) count++;
                if (Peridot != 0) count++;
                if (Spinel != 0) count++;
                if (FireOpal != 0) count++;
                if (BlackDiamond != 0) count++;
                if (RedDiamond != 0) count++;
                return count;
            }
        }

        public long GetCount(GemId gem)
        {
            switch (gem)
            {
                case GemId.Sapphire: return Sapphire;
                case GemId.Emerald: return Emerald;
                case GemId.Amethyst: return Amethyst;
                case GemId.Ruby: return Ruby;
                case GemId.Diamond: return Diamond;
                case GemId.Topaz: return Topaz;
                case GemId.Aquamarine: return Aquamarine;
                case GemId.Garnet: return Garnet;
                case GemId.Tanzanite: return Tanzanite;
                case GemId.Alexandrite: return Alexandrite;
                case GemId.Peridot: return Peridot;
                case GemId.Spinel: return Spinel;
                case GemId.FireOpal: return FireOpal;
                case GemId.BlackDiamond: return BlackDiamond;
                case GemId.RedDiamond: return RedDiamond;
                default: return 0L;
            }
        }

        public void SetCount(GemId gem, long count)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), "Gem counts cannot be negative.");
            }

            switch (gem)
            {
                case GemId.Sapphire: Sapphire = count; break;
                case GemId.Emerald: Emerald = count; break;
                case GemId.Amethyst: Amethyst = count; break;
                case GemId.Ruby: Ruby = count; break;
                case GemId.Diamond: Diamond = count; break;
                case GemId.Topaz: Topaz = count; break;
                case GemId.Aquamarine: Aquamarine = count; break;
                case GemId.Garnet: Garnet = count; break;
                case GemId.Tanzanite: Tanzanite = count; break;
                case GemId.Alexandrite: Alexandrite = count; break;
                case GemId.Peridot: Peridot = count; break;
                case GemId.Spinel: Spinel = count; break;
                case GemId.FireOpal: FireOpal = count; break;
                case GemId.BlackDiamond: BlackDiamond = count; break;
                case GemId.RedDiamond: RedDiamond = count; break;
                default: throw new ArgumentOutOfRangeException(nameof(gem), "Only the canonical fifteen gems are network-composable.");
            }
        }

        public void Add(GemId gem, long delta)
        {
            long next = checked(GetCount(gem) + delta);
            SetCount(gem, next);
        }

        public void Clear()
        {
            this = default;
        }

        public ushort BuildNonZeroMask()
        {
            ushort mask = 0;
            for (int i = 1; i <= CoopNetworkConstants.MaxGemTypes; i++)
            {
                if (GetCount((GemId)i) != 0)
                {
                    mask |= (ushort)(1U << (i - 1));
                }
            }

            return mask;
        }

        public int WriteNonZeroTo(GemStack[] destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            int written = 0;
            for (int i = 1; i <= CoopNetworkConstants.MaxGemTypes; i++)
            {
                long count = GetCount((GemId)i);
                if (count == 0)
                {
                    continue;
                }

                if (written >= destination.Length)
                {
                    throw new ArgumentException("Destination is smaller than the non-zero gem entry count.", nameof(destination));
                }

                destination[written++] = new GemStack((GemId)i, count);
            }

            return written;
        }

        public GemStack[] ToArray()
        {
            int count = EntryCount;
            if (count == 0)
            {
                return Array.Empty<GemStack>();
            }

            var result = new GemStack[count];
            int written = WriteNonZeroTo(result);
            if (written != count)
            {
                throw new InvalidOperationException("Gem composition write count changed unexpectedly.");
            }

            return result;
        }

        public static CoopGemComposition FromStacks(IReadOnlyList<GemStack> stacks)
        {
            var result = default(CoopGemComposition);
            if (stacks == null)
            {
                return result;
            }

            for (int i = 0; i < stacks.Count; i++)
            {
                GemStack stack = stacks[i];
                if (!stack.IsValid)
                {
                    continue;
                }

                result.Add(stack.Gem, stack.Count);
            }

            return result;
        }

        public static CoopGemComposition FromArray(GemStack[]? stacks)
        {
            if (stacks == null)
            {
                return default;
            }

            return FromStacks(stacks);
        }

        public bool Equals(CoopGemComposition other)
        {
            return Sapphire == other.Sapphire && Emerald == other.Emerald && Amethyst == other.Amethyst &&
                   Ruby == other.Ruby && Diamond == other.Diamond && Topaz == other.Topaz &&
                   Aquamarine == other.Aquamarine && Garnet == other.Garnet && Tanzanite == other.Tanzanite &&
                   Alexandrite == other.Alexandrite && Peridot == other.Peridot && Spinel == other.Spinel &&
                   FireOpal == other.FireOpal && BlackDiamond == other.BlackDiamond && RedDiamond == other.RedDiamond;
        }

        public override bool Equals(object? obj)
        {
            return obj is CoopGemComposition other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Sapphire.GetHashCode();
                hash = (hash * 397) ^ Emerald.GetHashCode();
                hash = (hash * 397) ^ Amethyst.GetHashCode();
                hash = (hash * 397) ^ Ruby.GetHashCode();
                hash = (hash * 397) ^ Diamond.GetHashCode();
                hash = (hash * 397) ^ Topaz.GetHashCode();
                hash = (hash * 397) ^ Aquamarine.GetHashCode();
                hash = (hash * 397) ^ Garnet.GetHashCode();
                hash = (hash * 397) ^ Tanzanite.GetHashCode();
                hash = (hash * 397) ^ Alexandrite.GetHashCode();
                hash = (hash * 397) ^ Peridot.GetHashCode();
                hash = (hash * 397) ^ Spinel.GetHashCode();
                hash = (hash * 397) ^ FireOpal.GetHashCode();
                hash = (hash * 397) ^ BlackDiamond.GetHashCode();
                hash = (hash * 397) ^ RedDiamond.GetHashCode();
                return hash;
            }
        }
    }
}
