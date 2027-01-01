using NUnit.Framework;
using StealEveryGem.Player.Spike;

namespace StealEveryGem.Tests.SpikePlayer
{
    public sealed class PlayerHotbarStateTests
    {
        [Test]
        public void AddTool_SelectsFirstSlotAndRejectsDuplicates()
        {
            PlayerHotbarState hotbar = new PlayerHotbarState();

            Assert.That(hotbar.AddTool(SpikeToolIds.Hands), Is.True);
            Assert.That(hotbar.SelectedIndex, Is.EqualTo(0));
            Assert.That(hotbar.SelectedToolId, Is.EqualTo(SpikeToolIds.Hands));
            Assert.That(hotbar.AddTool(SpikeToolIds.Hands), Is.False);
            Assert.That(hotbar.Count, Is.EqualTo(1));
        }

        [Test]
        public void DirectSelection_UsesOneBasedSlotsWithoutDeadSlots()
        {
            PlayerHotbarState hotbar = new PlayerHotbarState();
            hotbar.AddTool(SpikeToolIds.Hands);
            hotbar.AddTool(SpikeToolIds.Bucket);

            Assert.That(hotbar.SelectOneBasedSlot(2), Is.True);
            Assert.That(hotbar.SelectedToolId, Is.EqualTo(SpikeToolIds.Bucket));
            Assert.That(hotbar.SelectOneBasedSlot(3), Is.False);
            Assert.That(hotbar.SelectedToolId, Is.EqualTo(SpikeToolIds.Bucket));
        }

        [Test]
        public void Cycle_WrapsInBothDirections()
        {
            PlayerHotbarState hotbar = new PlayerHotbarState();
            hotbar.AddTool(SpikeToolIds.Hands);
            hotbar.AddTool(SpikeToolIds.Bucket);
            hotbar.AddTool(SpikeToolIds.GemVac);

            Assert.That(hotbar.Cycle(1), Is.True);
            Assert.That(hotbar.SelectedToolId, Is.EqualTo(SpikeToolIds.Bucket));
            Assert.That(hotbar.Cycle(1), Is.True);
            Assert.That(hotbar.SelectedToolId, Is.EqualTo(SpikeToolIds.GemVac));
            Assert.That(hotbar.Cycle(1), Is.True);
            Assert.That(hotbar.SelectedToolId, Is.EqualTo(SpikeToolIds.Hands));
            Assert.That(hotbar.Cycle(-1), Is.True);
            Assert.That(hotbar.SelectedToolId, Is.EqualTo(SpikeToolIds.GemVac));
        }

        [Test]
        public void RemovingSelectedTool_SelectsNextValidSlot()
        {
            PlayerHotbarState hotbar = new PlayerHotbarState();
            hotbar.AddTool(SpikeToolIds.Hands);
            hotbar.AddTool(SpikeToolIds.Bucket);
            hotbar.SelectOneBasedSlot(1);

            Assert.That(hotbar.RemoveTool(SpikeToolIds.Hands), Is.True);
            Assert.That(hotbar.Count, Is.EqualTo(1));
            Assert.That(hotbar.SelectedIndex, Is.EqualTo(0));
            Assert.That(hotbar.SelectedToolId, Is.EqualTo(SpikeToolIds.Bucket));
        }

        [Test]
        public void RemovingSelectedMiddleTool_RaisesSelectionForReplacementAtSameIndex()
        {
            PlayerHotbarState hotbar = new PlayerHotbarState();
            hotbar.AddTool(SpikeToolIds.Hands);
            hotbar.AddTool(SpikeToolIds.Bucket);
            hotbar.AddTool(SpikeToolIds.GemVac);
            hotbar.SelectOneBasedSlot(2);
            int selectionEvents = 0;
            hotbar.SelectionChanged += (index, toolId) => selectionEvents++;

            Assert.That(hotbar.RemoveTool(SpikeToolIds.Bucket), Is.True);

            Assert.That(hotbar.SelectedIndex, Is.EqualTo(1));
            Assert.That(hotbar.SelectedToolId, Is.EqualTo(SpikeToolIds.GemVac));
            Assert.That(selectionEvents, Is.EqualTo(1));
        }
    }
}
