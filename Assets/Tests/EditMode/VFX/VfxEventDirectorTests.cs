#nullable enable

using System;
using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using StealEveryGem.VFX;
using UnityEngine;

namespace StealEveryGem.Tests.VFX
{
    public sealed class VfxEventDirectorTests
    {
        [Test]
        public void CollectionStream_EnqueuesBeginThenEndAndClatterOnDeterministicCompletion()
        {
            using DirectorTestRig rig = CreateRig();

            rig.Runtime.EventBus.Publish(new GemCollectionStreamRequestedEvent(
                ChamberId.Vault,
                ToolId.GemVac,
                Vector3.zero,
                new Vector3(2.0f, 1.0f, 0.0f),
                120L,
                0.4f,
                99));

            Assert.AreEqual(1, rig.Director.ActiveStreamCount);
            Assert.IsTrue(rig.Director.TryDequeueCommand(out VfxCommand begin));
            Assert.AreEqual(VfxCommandKind.BeginGemStream, begin.Kind);
            Assert.AreEqual(VfxStreamStyle.VacuumRibbon, begin.StreamStyle);
            Assert.AreEqual(120L, begin.GemCount);

            rig.Director.Tick(new GameTick(1L, 0.5, 0.5, 0.5, 0.5, 1.0));
            var commands = Drain(rig.Director);
            Assert.AreEqual(0, rig.Director.ActiveStreamCount);
            Assert.IsTrue(commands.Exists(c => c.Kind == VfxCommandKind.EndGemStream && c.StreamId == begin.StreamId));
            Assert.IsTrue(commands.Exists(c => c.Kind == VfxCommandKind.SpawnBurst && c.BurstKind == VfxBurstKind.GemClatter));
            Assert.AreEqual(0L, rig.Director.TranslationErrorCount);
        }

        [Test]
        public void ExcavationEvent_ProducesCraterPulseAndToolAppropriateVacuumBurst()
        {
            using DirectorTestRig rig = CreateRig();
            var request = new GemExcavationRequest(
                new GemChunkCoordinate(ChamberId.Vault, 2, 0, 3),
                1.2f,
                50L,
                ExcavationMode.Surface,
                ExcavationSourceKind.PlayerTool,
                0,
                ToolId.GemVac);
            var result = new GemExcavationResult(
                request,
                new[] { new GemStack(GemId.Sapphire, 50L) },
                999950L,
                false,
                false,
                -1);

            rig.Runtime.EventBus.Publish(new GemsExcavatedEvent(request, result));

            var commands = Drain(rig.Director);
            Assert.AreEqual(2, commands.Count);
            Assert.IsTrue(commands.Exists(c => c.Kind == VfxCommandKind.CraterPulse));
            Assert.IsTrue(commands.Exists(c => c.Kind == VfxCommandKind.SpawnBurst && c.BurstKind == VfxBurstKind.Vacuum));
            Assert.AreEqual(0L, rig.Director.TranslationErrorCount);
        }

        [Test]
        public void LayerAndHatchEvents_ProduceSignatureCommandsAndCameraImpulses()
        {
            using DirectorTestRig rig = CreateRig();

            rig.Runtime.EventBus.Publish(new GemLayerExposedEvent(ChamberId.Vault, 2, GemId.Amethyst, 44L));
            rig.Runtime.EventBus.Publish(new HatchOpenedEvent(ChamberId.Vault, ChamberId.Strongroom, 45L));

            var commands = Drain(rig.Director);
            Assert.IsTrue(commands.Exists(c => c.Kind == VfxCommandKind.LayerSpectacle && c.Gem == GemId.Amethyst));
            Assert.IsTrue(commands.Exists(c => c.Kind == VfxCommandKind.HatchReveal && c.Chamber == ChamberId.Vault && c.SecondaryChamber == ChamberId.Strongroom));
            Assert.GreaterOrEqual(rig.Director.CameraImpulses.ActiveCount, 5);
            Assert.AreEqual(0L, rig.Director.TranslationErrorCount);
        }

        [Test]
        public void MachineProcessedTubePort_ProducesMachineFeedbackAndPneumaticTransferStream()
        {
            using DirectorTestRig rig = CreateRig();
            var machine = new MachineInstanceId(MachineKind.TubePort, ChamberId.Vault, 0);
            var processed = new[] { new GemStack(GemId.Diamond, 240L) };

            rig.Runtime.EventBus.Publish(new MachineProcessedGemsEvent(machine, processed, 88L));

            var commands = Drain(rig.Director);
            Assert.IsTrue(commands.Exists(c => c.Kind == VfxCommandKind.MachineProcessed && c.GemCount == 240L));
            Assert.IsTrue(commands.Exists(c => c.Kind == VfxCommandKind.BeginGemStream && c.StreamStyle == VfxStreamStyle.MachinePneumatic));
            Assert.AreEqual(1, rig.Director.ActiveStreamCount);
            Assert.AreEqual(0L, rig.Director.TranslationErrorCount);
        }

        [Test]
        public void KnownVisualEffectIds_RouteToTypedEffectsInsteadOfGenericOnly()
        {
            using DirectorTestRig rig = CreateRig();

            rig.Runtime.EventBus.Publish(new VisualEffectRequestedEvent(
                VfxEffectIds.ExcavationCrater,
                new Vector3(1.0f, 0.0f, 2.0f),
                Vector3.up,
                1.5f,
                0.7f,
                new Color32(30, 92, 220, 255),
                123));

            Assert.IsTrue(rig.Director.TryDequeueCommand(out VfxCommand command));
            Assert.AreEqual(VfxCommandKind.CraterPulse, command.Kind);
            Assert.AreEqual(123, command.Seed);
            Assert.AreEqual(0L, rig.Director.TranslationErrorCount);
        }

        private static DirectorTestRig CreateRig()
        {
            return new DirectorTestRig();
        }

        private static List<VfxCommand> Drain(VfxEventDirector director)
        {
            var commands = new List<VfxCommand>();
            while (director.TryDequeueCommand(out VfxCommand command))
            {
                commands.Add(command);
            }

            return commands;
        }

        private sealed class DirectorTestRig : IDisposable
        {
            private readonly GemCatalog _gemCatalog;
            private readonly ToolCatalog _toolCatalog;

            public DirectorTestRig()
            {
                Runtime = new GameRuntime(new GameRuntimeOptions
                {
                    RegisterDefaultSaveServices = false,
                    UseFileSaveStore = false
                });
                _gemCatalog = GemCatalog.CreateDefault();
                _toolCatalog = ToolCatalog.CreateDefault();
                Director = new VfxEventDirector(
                    VfxTuning.CreateDefault(),
                    new FallbackVfxSpatialBinding(),
                    _gemCatalog,
                    _toolCatalog);
                Director.Initialize(Runtime.Context);
            }

            public GameRuntime Runtime { get; }

            public VfxEventDirector Director { get; }

            public void Dispose()
            {
                Director.Shutdown();
                Runtime.Dispose();
                if (_gemCatalog != null)
                {
                    UnityEngine.Object.DestroyImmediate(_gemCatalog);
                }

                if (_toolCatalog != null)
                {
                    UnityEngine.Object.DestroyImmediate(_toolCatalog);
                }
            }
        }
    }
}
