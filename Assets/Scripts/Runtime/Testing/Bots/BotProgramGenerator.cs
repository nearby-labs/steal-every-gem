#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;

namespace StealEveryGem.Testing.Bots
{
    /// <summary>
    /// Seeded procedural bot program generator. Output depends only on the options and serializer representation,
    /// making generated scenarios stable across platforms and CI workers.
    /// </summary>
    public sealed class BotProgramGenerator
    {
        private readonly ISaveJsonSerializer _serializer;

        public BotProgramGenerator(ISaveJsonSerializer serializer)
        {
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        }

        public ScheduledSimulationCommand[] Generate(BotPersonaKind persona, BotProgramGenerationOptions options)
        {
            options = options ?? throw new ArgumentNullException(nameof(options));
            options.Validate();

            switch (persona)
            {
                case BotPersonaKind.FixedPriorityOptimizer:
                    return GenerateFixedPriorityOptimizer(options);
                case BotPersonaKind.ChaosMonkey:
                    return GenerateChaosMonkey(options);
                case BotPersonaKind.EdgeCaseAbuser:
                    return GenerateEdgeCaseAbuser(options);
                default:
                    throw new ArgumentOutOfRangeException(nameof(persona), "Unknown bot persona.");
            }
        }

        private ScheduledSimulationCommand[] GenerateFixedPriorityOptimizer(BotProgramGenerationOptions options)
        {
            var builder = new BotProgramBuilder(_serializer);
            double interval = Math.Max(0.1, options.CommandIntervalSeconds);
            int purchaseIndex = 0;
            builder.AddMarker(0.0, "bot-persona", "fixed-priority-optimizer");

            for (double t = 0.0; t <= options.DurationSeconds; t += interval)
            {
                builder.AddExcavate(
                    t,
                    options.PlayerIndex,
                    options.Chamber,
                    new GemChunkCoordinate(options.Chamber, 0, 0, 0),
                    options.MaxRadius,
                    options.MaxExcavationCount,
                    ToolId.BareHands);

                if (t > 0.0 && (int)(t / interval) % 4 == 0)
                {
                    builder.AddFenceBag(t, options.PlayerIndex);
                }

                if (t > 0.0 && options.PurchaseOfferIds.Length > 0 && (int)(t / interval) % 6 == 0)
                {
                    string offerId = options.PurchaseOfferIds[purchaseIndex % options.PurchaseOfferIds.Length];
                    builder.AddPurchase(t, options.PlayerIndex, offerId);
                    purchaseIndex++;
                }
            }

            if (options.IncludeInvariants)
            {
                builder.AddAssertInvariants(Math.Max(0.0, options.DurationSeconds - 0.000001));
            }

            return builder.Build();
        }

        private ScheduledSimulationCommand[] GenerateChaosMonkey(BotProgramGenerationOptions options)
        {
            var builder = new BotProgramBuilder(_serializer);
            var random = new XorShift64Random(options.Seed);
            double t = 0.0;
            int commandIndex = 0;
            builder.AddMarker(0.0, "bot-persona", "chaos-monkey");

            while (t <= options.DurationSeconds)
            {
                int choice = random.NextInt32(0, 100);
                if (choice < 42)
                {
                    builder.AddExcavate(
                        t,
                        options.PlayerIndex,
                        options.Chamber,
                        new GemChunkCoordinate(options.Chamber, random.NextInt32(-3, 4), 0, random.NextInt32(-3, 4)),
                        random.NextInt32(0, options.MaxRadius + 1),
                        random.NextInt64(1L, options.MaxExcavationCount + 1L),
                        ToolId.BareHands);
                }
                else if (choice < 57)
                {
                    builder.AddFenceBag(t, options.PlayerIndex);
                }
                else if (choice < 67 && options.MachineCount > 0)
                {
                    MachineCommandType command = random.NextBool() ? MachineCommandType.Enable : MachineCommandType.Disable;
                    builder.AddMachine(t, MachineKind.TubePort, options.Chamber, random.NextInt32(0, options.MachineCount), command);
                }
                else if (choice < 77 && options.IncludeSaveLoad)
                {
                    string slot = "chaos-" + commandIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    builder.AddSave(t, slot, "Chaos save");
                    builder.AddLoad(Math.Min(options.DurationSeconds, t + 0.01), slot);
                }
                else if (choice < 86 && options.PurchaseOfferIds.Length > 0)
                {
                    builder.AddPurchase(t, options.PlayerIndex, options.PurchaseOfferIds[random.NextInt32(0, options.PurchaseOfferIds.Length)]);
                }
                else if (choice < 93 && options.IncludePresentationProbes)
                {
                    builder.AddPresentationProbe(t, "chaos-" + commandIndex, 0.25f, 0.25f, 1.0f);
                }
                else if (options.IncludeInvariants)
                {
                    builder.AddAssertInvariants(t);
                }
                else
                {
                    builder.AddMarker(t, "chaos-noop", commandIndex.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }

                commandIndex++;
                t += Math.Max(0.05, options.CommandIntervalSeconds * (0.5 + random.NextDouble()));
            }

            return builder.Build();
        }

        private ScheduledSimulationCommand[] GenerateEdgeCaseAbuser(BotProgramGenerationOptions options)
        {
            var builder = new BotProgramBuilder(_serializer);
            double step = Math.Max(0.05, options.CommandIntervalSeconds * 0.25);
            builder.AddMarker(0.0, "bot-persona", "edge-case-abuser");

            int index = 0;
            for (double t = 0.0; t <= options.DurationSeconds && index < 200; t += step, index++)
            {
                switch (index % 8)
                {
                    case 0:
                        builder.AddExcavate(t, options.PlayerIndex, options.Chamber, new GemChunkCoordinate(options.Chamber, 0, 0, 0), 0, 1L, ToolId.BareHands);
                        break;
                    case 1:
                        builder.AddFenceBag(t, options.PlayerIndex);
                        break;
                    case 2:
                        if (options.IncludeSaveLoad)
                        {
                            builder.AddSave(t, "edge-" + (index / 8), "Edge save");
                        }
                        break;
                    case 3:
                        if (options.IncludeSaveLoad)
                        {
                            builder.AddLoad(t, "edge-" + (index / 8));
                        }
                        break;
                    case 4:
                        if (options.MachineCount > 0)
                        {
                            builder.AddMachine(t, MachineKind.TubePort, options.Chamber, 0, index % 16 == 4 ? MachineCommandType.Enable : MachineCommandType.Disable);
                        }
                        break;
                    case 5:
                        builder.AddUnlockTool(t, options.PlayerIndex, ToolId.BareHands);
                        builder.AddSelectTool(t, options.PlayerIndex, ToolId.BareHands);
                        break;
                    case 6:
                        if (options.IncludeInvariants)
                        {
                            builder.AddAssertInvariants(t);
                        }
                        break;
                    default:
                        builder.AddExcavate(t, options.PlayerIndex, options.Chamber, new GemChunkCoordinate(options.Chamber, 0, 0, 0), options.MaxRadius, options.MaxExcavationCount, ToolId.BareHands);
                        break;
                }
            }

            return builder.Build();
        }
    }
}
