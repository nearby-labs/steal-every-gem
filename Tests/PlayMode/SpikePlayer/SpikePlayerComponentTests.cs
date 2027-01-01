using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Player.Spike;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StealEveryGem.Tests.SpikePlayer
{
    public sealed class SpikePlayerComponentTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null)
                {
                    Object.DestroyImmediate(_created[i]);
                }
            }

            _created.Clear();
        }

        [Test]
        public void InputActionFactory_CreatesCompleteMouseKeyboardAndGamepadMap()
        {
            InputActionAsset asset = SpikePlayerInputActionFactory.CreateAsset();
            try
            {
                InputActionMap map = asset.FindActionMap(SpikePlayerInputActionFactory.MapName);
                Assert.That(map, Is.Not.Null);
                Assert.That(map.FindAction(SpikePlayerInputActionFactory.MoveActionName), Is.Not.Null);
                Assert.That(map.FindAction(SpikePlayerInputActionFactory.MouseLookActionName), Is.Not.Null);
                Assert.That(map.FindAction(SpikePlayerInputActionFactory.StickLookActionName), Is.Not.Null);
                Assert.That(map.FindAction(SpikePlayerInputActionFactory.JumpActionName), Is.Not.Null);
                Assert.That(map.FindAction(SpikePlayerInputActionFactory.SprintActionName), Is.Not.Null);
                Assert.That(map.FindAction(SpikePlayerInputActionFactory.InteractActionName), Is.Not.Null);
                Assert.That(map.FindAction(SpikePlayerInputActionFactory.HotbarScrollActionName), Is.Not.Null);
                Assert.That(map.FindAction(SpikePlayerInputActionFactory.HotbarNextActionName), Is.Not.Null);
                Assert.That(map.FindAction(SpikePlayerInputActionFactory.HotbarPreviousActionName), Is.Not.Null);

                for (int slot = 1; slot <= 9; slot++)
                {
                    Assert.That(map.FindAction(SpikePlayerInputActionFactory.HotbarSlotActionPrefix + slot), Is.Not.Null);
                }

                InputAction move = map.FindAction(SpikePlayerInputActionFactory.MoveActionName);
                Assert.That(move.bindings.Count, Is.GreaterThanOrEqualTo(11));
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void ViewmodelFactory_CreatesDistinctMeshViewmodelsForEveryToolId()
        {
            foreach (string toolId in SpikeToolIds.All)
            {
                GameObject viewmodel = SpikeToolViewmodelFactory.CreateViewmodel(toolId);
                _created.Add(viewmodel);
                MeshRenderer[] renderers = viewmodel.GetComponentsInChildren<MeshRenderer>();
                Assert.That(renderers.Length, Is.GreaterThanOrEqualTo(3), toolId);
                foreach (MeshRenderer renderer in renderers)
                {
                    Assert.That(renderer.GetComponent<Collider>(), Is.Null, toolId + "/" + renderer.name);
                }
            }
        }

        [Test]
        public void RigFactory_CreatesCompleteRigThatAcceptsManualInput()
        {
            SpikePlayerController controller = CreateManualRig();

            Assert.That(controller.Motor, Is.Not.Null);
            Assert.That(controller.CameraFeel, Is.Not.Null);
            Assert.That(controller.Interaction, Is.Not.Null);
            Assert.That(controller.ToolHotbar, Is.Not.Null);
            Assert.That(controller.ToolHotbar.State.Count, Is.GreaterThanOrEqualTo(1));
            Assert.That(controller.ActiveTool, Is.Not.Null);
            Assert.That(controller.ActiveTool.ToolId, Is.EqualTo(SpikeToolIds.Hands));

            PlayerInputFrame input = PlayerInputFrame.Empty;
            input.Move = Vector2.up;
            for (int i = 0; i < 10; i++)
            {
                controller.Tick(input, 1f / 60f);
            }

            Assert.That(controller.LastCameraSample.FieldOfView, Is.GreaterThan(20f));
            Assert.That(controller.ToolHotbar.ActiveViewModel, Is.Not.Null);
        }

        [Test]
        public void Interaction_RaycastFindsNearestInteractableAndConsumesToolClick()
        {
            SpikePlayerController controller = CreateManualRig();
            GameObject targetObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _created.Add(targetObject);
            targetObject.name = "InteractableTestCube";
            targetObject.transform.position = new Vector3(0f, 1.62f, 2.2f);
            SpikeInteractable interactable = targetObject.AddComponent<SpikeInteractable>();
            int interactionCount = 0;
            interactable.Interacted.AddListener(context => interactionCount++);
            int toolPulseCount = 0;
            controller.ToolHotbar.ToolUsePulsed += definition => toolPulseCount++;

            controller.Tick(PlayerInputFrame.Empty, 1f / 60f);
            Assert.That(controller.FocusedInteractable, Is.SameAs(interactable));

            PlayerInputFrame press = PlayerInputFrame.Empty;
            press.InteractPressed = true;
            press.InteractHeld = true;
            controller.Tick(press, 1f / 60f);

            Assert.That(interactionCount, Is.EqualTo(1));
            Assert.That(toolPulseCount, Is.EqualTo(0));
        }

        [Test]
        public void Hotbar_DirectSelectionEquipsBucketAndClickPulsesUse()
        {
            SpikePlayerController controller = CreateManualRig();
            Assert.That(controller.ToolHotbar.GrantTool(SpikeToolIds.Bucket), Is.True);
            int pulseCount = 0;
            controller.ToolHotbar.ToolUsePulsed += definition => pulseCount++;

            PlayerInputFrame selectSecond = PlayerInputFrame.Empty;
            selectSecond.HotbarSelect = 2;
            controller.Tick(selectSecond, 1f / 60f);

            Assert.That(controller.ActiveTool, Is.Not.Null);
            Assert.That(controller.ActiveTool.ToolId, Is.EqualTo(SpikeToolIds.Bucket));
            Assert.That(controller.ToolHotbar.ActiveViewModel, Is.Not.Null);
            Assert.That(controller.ToolHotbar.ActiveViewModel.transform.IsChildOf(controller.CameraFeel.transform), Is.True);

            PlayerInputFrame press = PlayerInputFrame.Empty;
            press.InteractPressed = true;
            controller.Tick(press, 1f / 60f);
            Assert.That(pulseCount, Is.EqualTo(1));
        }

        [Test]
        public void Hotbar_HoldToolEmitsStartHeldAndStop()
        {
            SpikePlayerController controller = CreateManualRig();
            Assert.That(controller.ToolHotbar.GrantTool(SpikeToolIds.TubeLance), Is.True);
            int starts = 0;
            int holds = 0;
            int stops = 0;
            controller.ToolHotbar.ToolUseStarted += definition => starts++;
            controller.ToolHotbar.ToolUseHeld += (definition, dt) => holds++;
            controller.ToolHotbar.ToolUseStopped += definition => stops++;

            PlayerInputFrame select = PlayerInputFrame.Empty;
            select.HotbarSelect = 2;
            controller.Tick(select, 1f / 60f);
            Assert.That(controller.ActiveTool.ToolId, Is.EqualTo(SpikeToolIds.TubeLance));

            PlayerInputFrame press = PlayerInputFrame.Empty;
            press.InteractPressed = true;
            press.InteractHeld = true;
            controller.Tick(press, 1f / 60f);

            PlayerInputFrame held = PlayerInputFrame.Empty;
            held.InteractHeld = true;
            controller.Tick(held, 1f / 60f);

            PlayerInputFrame released = PlayerInputFrame.Empty;
            released.InteractReleased = true;
            controller.Tick(released, 1f / 60f);

            Assert.That(starts, Is.EqualTo(1));
            Assert.That(holds, Is.GreaterThanOrEqualTo(2));
            Assert.That(stops, Is.EqualTo(1));
        }

        private SpikePlayerController CreateManualRig()
        {
            SpikePlayerController controller = SpikePlayerRigFactory.CreateRig();
            controller.PollInputInUpdate = false;
            _created.Add(controller.gameObject);
            return controller;
        }
    }
}
