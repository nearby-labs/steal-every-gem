using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// Builds a complete lane-owned first-person rig for spike scenes, validation tests,
    /// and integration examples. This is not the project bootstrap; the core lane decides
    /// when/if to instantiate it.
    /// </summary>
    public static class SpikePlayerRigFactory
    {
        public static SpikePlayerController CreateRig()
        {
            return CreateRig(Vector3.zero, Quaternion.identity, "SpikePlayerRig");
        }

        public static SpikePlayerController CreateRig(Vector3 position, Quaternion rotation, string name)
        {
            GameObject root = new GameObject(string.IsNullOrWhiteSpace(name) ? "SpikePlayerRig" : name);
            root.SetActive(false);
            root.transform.SetPositionAndRotation(position, rotation);

            CharacterController characterController = root.AddComponent<CharacterController>();
            characterController.height = 1.8f;
            characterController.radius = 0.35f;
            characterController.center = new Vector3(0f, 0.9f, 0f);
            characterController.slopeLimit = 48f;
            characterController.stepOffset = 0.38f;
            characterController.skinWidth = 0.035f;
            characterController.minMoveDistance = 0f;

            root.AddComponent<FirstPersonCharacterMotor>();
            root.AddComponent<SpikePlayerInputSource>();
            SpikePlayerInteraction interaction = root.AddComponent<SpikePlayerInteraction>();
            SpikeToolHotbarController hotbar = root.AddComponent<SpikeToolHotbarController>();

            GameObject cameraObject = new GameObject("FirstPersonCamera");
            cameraObject.transform.SetParent(root.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            cameraObject.transform.localRotation = Quaternion.identity;
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 200f;
            camera.fieldOfView = 72f;
            cameraObject.tag = "MainCamera";

            FirstPersonCameraFeel cameraFeel = cameraObject.AddComponent<FirstPersonCameraFeel>();
            cameraFeel.Configure(camera);
            SpikeToolSocketSet socketSet = cameraObject.AddComponent<SpikeToolSocketSet>();

            AddSocket(cameraObject.transform, socketSet, "RightHandSocket", SpikeToolSocketRole.RightHand,
                new Vector3(0.28f, -0.24f, 0.43f), new Vector3(4f, -8f, 2f));
            AddSocket(cameraObject.transform, socketSet, "LeftHandSocket", SpikeToolSocketRole.LeftHand,
                new Vector3(-0.28f, -0.25f, 0.42f), new Vector3(4f, 8f, -2f));
            AddSocket(cameraObject.transform, socketSet, "CenteredSocket", SpikeToolSocketRole.Centered,
                new Vector3(0f, -0.27f, 0.48f), new Vector3(3f, 0f, 0f));
            AddSocket(cameraObject.transform, socketSet, "StowedSocket", SpikeToolSocketRole.Stowed,
                new Vector3(0f, -0.46f, 0.28f), new Vector3(18f, 0f, 0f));

            interaction.Configure(cameraObject.transform, root.transform);
            hotbar.Configure(socketSet);

            SpikePlayerController controller = root.AddComponent<SpikePlayerController>();
            root.SetActive(true);
            controller.RefreshDependencies();
            return controller;
        }

        private static void AddSocket(
            Transform parent,
            SpikeToolSocketSet socketSet,
            string name,
            SpikeToolSocketRole role,
            Vector3 localPosition,
            Vector3 localEulerAngles)
        {
            GameObject socketObject = new GameObject(name);
            socketObject.transform.SetParent(parent, false);
            socketObject.transform.localPosition = localPosition;
            socketObject.transform.localRotation = SpikeQuaternionMath.EulerDegrees(localEulerAngles);
            SpikeToolViewSocket socket = socketObject.AddComponent<SpikeToolViewSocket>();
            socket.Configure(role);
            socketSet.AddSocket(socket);
        }
    }
}
