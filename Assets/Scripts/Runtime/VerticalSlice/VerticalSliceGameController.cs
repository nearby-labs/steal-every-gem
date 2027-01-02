#nullable enable

using System;
using System.IO;
using System.Text.Json;
using StealEveryGem.Machines;
using StealEveryGem.PlayableCore;
using StealEveryGem.Player.Spike;
using StealEveryGem.World.SpikeGemRender;
using StealEveryGem.World.SpikeVault;
using UnityEngine;
using UnityEngine.InputSystem;
using PlayableToolId = StealEveryGem.PlayableCore.ToolId;
using GameCatalogSet = StealEveryGem.Data.GameCatalogSet;

namespace StealEveryGem.VerticalSlice
{
    /// <summary>
    /// First playable end-to-end slice: first-person movement, visual excavation, exact core ledger,
    /// bag pressure, fencing, sequential upgrades, and persistent target-scale economy numbers.
    /// This is intentionally self-bootstrapping so the normal Bootstrap scene remains lightweight.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class VerticalSliceGameController : MonoBehaviour
    {
        private const float PitHalfWidth = 8.6f;
        private const float PitHalfDepth = 5.5f;
        private const double FixedStepSeconds = 1.0 / GameSimulation.FixedTicksPerSecond;

        private static readonly Vector3 PlayerSpawnPosition = new Vector3(0f, 0.08f, 10.65f);
        private static readonly Vector3 FencePosition = new Vector3(4.8f, 0.08f, 8.9f);
        private static readonly Vector3 MarketPosition = new Vector3(14.15f, 0.08f, 3.8f);
        private static readonly Vector3 FacetsPosition = new Vector3(-14.15f, 0.08f, -2.8f);
        private const float DescentInteractionRadius = 2.1f;
        private static readonly Vector3 DescentRopePosition = new Vector3(9.35f, 0.08f, -1.6f);
        private static readonly string[] HotbarIds =
        {
            SpikeToolIds.Hands,
            SpikeToolIds.Bucket,
            SpikeToolIds.Suitcase,
            SpikeToolIds.GemVac,
            SpikeToolIds.BackpackVac,
            SpikeToolIds.CargoNet,
            SpikeToolIds.NetLauncher,
            SpikeToolIds.TubeLance,
            SpikeToolIds.LaserPointer
        };

        private GameSimulation _simulation = null!;
        private GameCatalogSet? _machineCatalogs;
        private PlayableMachineAutomationBridge? _machineBridge;
        private SpikePlayerController _player = null!;
        private Camera _playerCamera = null!;
        private SpikeGemRenderController _gemRenderer = null!;
        private VerticalSliceAudio _audio = null!;
        private readonly FacetsBoardView _facetsBoard = new FacetsBoardView();
        private ParticleSystem _digParticles = null!;
        private GameObject? _hatchDoor;

        private Vector3 _digTarget;
        private bool _digTargetValid;
        private bool _digging;
        private bool _wasBagFull;
        private double _simulationAccumulatorSeconds;
        private float _digSoundCountdown;
        private float _statusMessageExpiresAt = -1f;
        private string _statusMessage = string.Empty;
        private bool _cursorUnlockRequested;
        private float _newGameConfirmationExpiresAt = -1f;
        private bool _softwareRenderer;
        private int _softwareResolutionStep;
        private float _frameTimeEwmaSeconds = 1f / 30f;
        private float _nextResolutionEvaluationAt = 4f;
        private int _guiScreenWidth;
        private int _guiScreenHeight;
        private GUIStyle? _hudStyle;
        private GUIStyle? _smallStyle;
        private GUIStyle? _promptStyle;
        private GUIStyle? _messageStyle;
        private GUIStyle? _titleStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapAfterSceneLoad()
        {
            if (FindFirstObjectByType<VerticalSliceGameController>() != null)
            {
                return;
            }

            var host = new GameObject("VerticalSliceGameController");
            host.AddComponent<VerticalSliceGameController>();
        }

        private void Awake()
        {
            _softwareRenderer = SystemInfo.graphicsDeviceName.IndexOf("llvmpipe", StringComparison.OrdinalIgnoreCase) >= 0
                || SystemInfo.graphicsDeviceName.IndexOf("softpipe", StringComparison.OrdinalIgnoreCase) >= 0;
            Application.targetFrameRate = _softwareRenderer ? 60 : 144;
            QualitySettings.vSyncCount = 0;
            QualitySettings.shadows = _softwareRenderer ? ShadowQuality.Disable : ShadowQuality.All;
            if (_softwareRenderer)
            {
                ApplySoftwareResolution();
            }
            _simulation = new GameSimulation();
            _machineCatalogs = GameCatalogSet.CreateDefault();
            _machineBridge = CreateMachineBridge(_simulation);
            _audio = gameObject.AddComponent<VerticalSliceAudio>();
            CreateVault();
            CreateGemField();
            CreateInteractionStations();
            CreatePlayer();
            CreateDigParticles();
            if (!TryLoadGame(false))
            {
                ShowStatus("The vault is open. Fill your pockets.", 4f);
            }
        }

        private void Start()
        {
            LockCursor();
        }

        private PlayableMachineAutomationBridge CreateMachineBridge(GameSimulation simulation)
        {
            var bridge = new PlayableMachineAutomationBridge(simulation, null, _machineCatalogs);
            bridge.MachineExtractionOccurred += HandleMachineExtraction;
            return bridge;
        }

        private void HandleMachineExtraction(MachineExtractionVisual extraction)
        {
            if (extraction.Chamber != _simulation.CurrentChamber)
            {
                return;
            }

            ApplyVisualExcavationAt(extraction.WorldPosition, extraction.Radius, extraction.Count);
        }

        private void OnDestroy()
        {
            if (_machineBridge != null)
            {
                _machineBridge.MachineExtractionOccurred -= HandleMachineExtraction;
                _machineBridge.Dispose();
            }

            if (_machineCatalogs != null)
            {
                Destroy(_machineCatalogs.Gems);
                Destroy(_machineCatalogs.Tools);
                Destroy(_machineCatalogs.VaultComplex);
            }
        }

        private void Update()
        {
            if (_player == null || _simulation == null)
            {
                return;
            }

            bool facetsWasOpen = _facetsBoard.IsOpen;
            if (facetsWasOpen)
            {
                UpdateFacetsBoard();
            }
            else
            {
                HandleCursorInput();
            }

            SyncEconomyToolSelection();
            UpdateDigTarget();
            AdvanceSimulation(Time.deltaTime);
            if (!facetsWasOpen)
            {
                HandleContextActions();
            }

            UpdateDigAudio(Time.deltaTime);
            UpdateHatchVisual();
            UpdateAdaptiveSoftwareResolution(Time.unscaledDeltaTime);
        }

        private void ApplySoftwareResolution()
        {
            (int width, int height) = _softwareResolutionStep switch
            {
                0 => (960, 720),
                1 => (800, 600),
                _ => (640, 480),
            };
            if (Screen.width != width || Screen.height != height)
            {
                Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
            }
        }

        private void UpdateAdaptiveSoftwareResolution(float deltaTime)
        {
            if (!_softwareRenderer)
            {
                return;
            }

            _frameTimeEwmaSeconds = Mathf.Lerp(_frameTimeEwmaSeconds, Mathf.Min(deltaTime, 2f), 0.08f);
            if (Time.unscaledTime < _nextResolutionEvaluationAt)
            {
                return;
            }

            if (_frameTimeEwmaSeconds > 0.32f && _softwareResolutionStep < 2)
            {
                _softwareResolutionStep++;
                ApplySoftwareResolution();
                _nextResolutionEvaluationAt = Time.unscaledTime + 5f;
                return;
            }

            if (_frameTimeEwmaSeconds < 0.14f && _softwareResolutionStep > 0)
            {
                _softwareResolutionStep--;
                ApplySoftwareResolution();
                _nextResolutionEvaluationAt = Time.unscaledTime + 8f;
                return;
            }

            _nextResolutionEvaluationAt = Time.unscaledTime + 2.5f;
        }

        private void CreateVault()
        {
            var vault = new GameObject("PlayableVaultArchitecture");
            vault.transform.position = Vector3.zero;
            vault.AddComponent<VaultArchitectureGenerator>();
            _hatchDoor = GameObject.Find("Hatch_ClosedDoor");
        }

        private void CreateGemField()
        {
            var gems = new GameObject("VaultGemDensitySurface");
            gems.SetActive(false);
            gems.transform.position = Vector3.zero;
            _gemRenderer = gems.AddComponent<SpikeGemRenderController>();
            ConfigureGemFieldForChamber(ChamberId.Vault);
            gems.SetActive(true);
        }

        private void ConfigureGemFieldForChamber(ChamberId chamber)
        {
            GemDensityFieldSettings density = GemDensityFieldSettings.CreateVaultSpike();
            density.ChunksX = 4;
            density.ChunksZ = 3;
            density.CellsPerChunk = 8;
            density.ChunkSize = 3.6f;
            density.ChamberRadius = 5.65f;
            density.ChamberRadiusXScale = 1.42f;
            density.ChamberRadiusZScale = 0.92f;
            density.LayerCount = 5;
            density.TotalVirtualGems = (long)GemCatalog.GetChamber(chamber).TotalGems;
            density.Seed += (int)chamber * 7919;
            density.SurfaceAmplitude = chamber switch
            {
                ChamberId.Vault => 0.55f,
                ChamberId.Strongroom => 0.68f,
                _ => 0.82f,
            };
            density.LodeFrequency = chamber switch
            {
                ChamberId.Vault => 0.075f,
                ChamberId.Strongroom => 0.064f,
                _ => 0.052f,
            };
            density.ExcavationDepthScale = 1.65f;
            density.LayerDepthStride = GemDensityMath.DefaultLayerDepthStride;

            GemVisualPlanSettings visualPlan = GemVisualPlanSettings.CreateDefault();
            visualPlan.MaxInstancesPerChunk = _softwareRenderer ? 144 : 256;
            visualPlan.SurfaceLift = 0.045f;
            _gemRenderer.Configure(density, visualPlan, CreateGemLayerVisuals(chamber));
        }

        private static GemLayerVisual[] CreateGemLayerVisuals(ChamberId chamber)
        {
            return chamber switch
            {
                ChamberId.Vault => GemLayerVisual.CreateVaultDefaults(),
                ChamberId.Strongroom => new[]
                {
                    new GemLayerVisual("topaz", new Color(1.00f, 0.38f, 0.03f), GemVisualShape.EmeraldCut, 0.18f, 0.78f, 0.04f, 0.11f),
                    new GemLayerVisual("aquamarine", new Color(0.04f, 0.78f, 0.92f), GemVisualShape.Teardrop, 0.17f, 0.84f, 0.02f, 0.12f),
                    new GemLayerVisual("garnet", new Color(0.48f, 0.015f, 0.05f), GemVisualShape.CushionCut, 0.18f, 0.76f, 0.05f, 0.10f),
                    new GemLayerVisual("tanzanite", new Color(0.20f, 0.12f, 0.86f), GemVisualShape.CrystalShard, 0.17f, 0.82f, 0.03f, 0.13f),
                    new GemLayerVisual("alexandrite", new Color(0.08f, 0.64f, 0.52f), GemVisualShape.RoundBrilliant, 0.16f, 0.88f, 0.04f, 0.16f),
                },
                _ => new[]
                {
                    new GemLayerVisual("peridot", new Color(0.46f, 0.94f, 0.04f), GemVisualShape.FacetedOval, 0.15f, 0.76f, 0.03f, 0.11f),
                    new GemLayerVisual("spinel", new Color(0.92f, 0.06f, 0.32f), GemVisualShape.Teardrop, 0.17f, 0.82f, 0.03f, 0.13f),
                    new GemLayerVisual("fire_opal", new Color(1.00f, 0.20f, 0.02f), GemVisualShape.CrystalShard, 0.17f, 0.78f, 0.02f, 0.18f),
                    new GemLayerVisual("black_diamond", new Color(0.035f, 0.055f, 0.09f), GemVisualShape.CrystalShard, 0.18f, 0.94f, 0.12f, 0.22f),
                    new GemLayerVisual("red_diamond", new Color(1.00f, 0.01f, 0.035f), GemVisualShape.RoundBrilliant, 0.17f, 0.96f, 0.00f, 0.26f),
                },
            };
        }

        private void CreatePlayer()
        {
            DisableOriginalCameras();
            _player = SpikePlayerRigFactory.CreateRig(PlayerSpawnPosition, Quaternion.LookRotation(Vector3.back), "PlayableFirstPersonRig");
            _player.SetLook(180f, -5f);
            _playerCamera = _player.GetComponentInChildren<Camera>(true);
            if (_playerCamera != null)
            {
                _playerCamera.clearFlags = CameraClearFlags.Skybox;
                _playerCamera.backgroundColor = new Color(0.018f, 0.025f, 0.034f);
                _playerCamera.nearClipPlane = 0.08f;
                _playerCamera.farClipPlane = 120f;
                if (_playerCamera.GetComponent<AudioListener>() == null)
                {
                    _playerCamera.gameObject.AddComponent<AudioListener>();
                }
            }
        }

        private static void DisableOriginalCameras()
        {
            Camera[] cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            for (int i = 0; i < cameras.Length; i++)
            {
                cameras[i].gameObject.SetActive(false);
            }

            AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
            for (int i = 0; i < listeners.Length; i++)
            {
                listeners[i].enabled = false;
            }
        }

        private void CreateInteractionStations()
        {
            Material blackMetal = CreateLitMaterial("SliceBlackMetal", new Color(0.045f, 0.055f, 0.072f), 0.58f, 0.5f, 0.32f);
            Material brass = CreateLitMaterial("SliceBrass", new Color(0.72f, 0.42f, 0.09f), 0.86f, 0.48f);
            Material glassGreen = CreateLitMaterial("SliceGlassGreen", new Color(0.02f, 0.72f, 0.28f), 0.12f, 0.86f, 1.35f);
            Material glassRed = CreateLitMaterial("SliceGlassRed", new Color(0.72f, 0.015f, 0.025f), 0.05f, 0.82f, 1.1f);
            Material velvet = CreateLitMaterial("SliceVelvet", new Color(0.16f, 0.006f, 0.018f), 0.0f, 0.18f);
            Material signBacking = CreateLitMaterial("SliceSignBacking", new Color(0.006f, 0.008f, 0.012f), 0.1f, 0.24f, 0.018f);

            GameObject fence = CreatePrimitive(PrimitiveType.Cube, "FenceMachineBody", FencePosition + new Vector3(0f, 0.72f, 0f), new Vector3(2.35f, 1.42f, 1.18f), blackMetal, true);
            fence.transform.rotation = Quaternion.Euler(0f, -8f, 0f);
            CreatePrimitive(PrimitiveType.Cube, "FenceMachinePanel", FencePosition + new Vector3(-0.15f, 1.10f, -0.62f), new Vector3(1.22f, 0.42f, 0.055f), glassGreen, false).transform.rotation = Quaternion.Euler(-8f, -8f, 0f);
            GameObject pipe = CreatePrimitive(PrimitiveType.Cylinder, "FenceIntakeTube", FencePosition + new Vector3(0.72f, 1.78f, 0.1f), new Vector3(0.42f, 0.9f, 0.42f), brass, true);
            pipe.transform.rotation = Quaternion.Euler(18f, 0f, 0f);
            Vector3 fenceLabelPosition = FencePosition + new Vector3(0f, 2.25f, 0f);
            Quaternion fenceLabelRotation = Quaternion.Euler(12f, 0f, 0f);
            CreateLabelBacking("FenceLabelBacking", fenceLabelPosition, fenceLabelRotation, new Vector2(3.55f, 0.72f), signBacking);
            CreateWorldLabel("FenceLabel", "FENCE GEMS", fenceLabelPosition, 0.22f, new Color(0.25f, 1f, 0.48f), fenceLabelRotation);
            CreateStationLight("FenceStationLight", FencePosition + new Vector3(0f, 2.05f, 0.25f), new Color(0.18f, 1f, 0.42f), 2.4f, 5.2f);

            Vector3 tubePortPosition = VerticalSliceMachineLayout.GetTubePortPosition(0);
            CreatePrimitive(PrimitiveType.Cube, "TubePortZeroHousing", tubePortPosition + new Vector3(0f, 0.62f, 0f), new Vector3(0.9f, 1.24f, 0.9f), blackMetal, true);
            GameObject tubePortPipe = CreatePrimitive(PrimitiveType.Cylinder, "TubePortZeroIntake", tubePortPosition + new Vector3(0f, 1.48f, 0f), new Vector3(0.48f, 0.72f, 0.48f), brass, true);
            tubePortPipe.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            CreatePrimitive(PrimitiveType.Cylinder, "TubePortZeroGlow", tubePortPosition + new Vector3(0.04f, 1.49f, 0f), new Vector3(0.34f, 0.76f, 0.34f), glassGreen, false).transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            Vector3 tubeLabelPosition = tubePortPosition + new Vector3(0f, 2.05f, 0f);
            CreateLabelBacking("TubePortLabelBacking", tubeLabelPosition, Quaternion.Euler(0f, 90f, 0f), new Vector2(2.35f, 0.55f), signBacking);
            CreateWorldLabel("TubePortLabel", "TUBE PORT 0", tubeLabelPosition, 0.15f, new Color(0.25f, 0.92f, 1f), Quaternion.Euler(0f, 90f, 0f));
            CreateStationLight("TubePortStationLight", tubePortPosition + new Vector3(0.3f, 1.8f, 0f), new Color(0.14f, 0.72f, 1f), 1.8f, 4.2f);

            Vector3 droneDockPosition = VerticalSliceMachineLayout.TransportDroneDockPosition;
            CreatePrimitive(PrimitiveType.Cylinder, "TransportDroneDockPad", droneDockPosition + new Vector3(0f, 0.06f, 0f), new Vector3(1.35f, 0.055f, 1.35f), blackMetal, true);
            CreatePrimitive(PrimitiveType.Cylinder, "TransportDroneDockBeacon", droneDockPosition + new Vector3(0f, 0.55f, 0f), new Vector3(0.18f, 0.52f, 0.18f), glassGreen, false);
            Vector3 droneLabelPosition = droneDockPosition + new Vector3(0f, 1.7f, 0f);
            CreateLabelBacking("TransportDroneLabelBacking", droneLabelPosition, Quaternion.Euler(10f, 0f, 0f), new Vector2(2.8f, 0.55f), signBacking);
            CreateWorldLabel("TransportDroneLabel", "DRONE DOCK", droneLabelPosition, 0.16f, new Color(0.35f, 1f, 0.58f), Quaternion.Euler(10f, 0f, 0f));
            CreateStationLight("TransportDroneDockLight", droneDockPosition + new Vector3(0f, 1.55f, 0.15f), new Color(0.2f, 1f, 0.5f), 1.8f, 4.5f);

            CreatePrimitive(PrimitiveType.Cube, "BlackMarketCounter", MarketPosition + new Vector3(-0.7f, 0.55f, 0f), new Vector3(1.1f, 1.1f, 4.8f), blackMetal, true);
            for (int row = 0; row < 2; row++)
            {
                for (int column = 0; column < 4; column++)
                {
                    Vector3 slot = MarketPosition + new Vector3(-0.92f, 1.35f + row * 0.78f, -1.55f + column * 1.02f);
                    GameObject frame = CreatePrimitive(PrimitiveType.Cube, "BlackMarketDisplay", slot, new Vector3(0.12f, 0.52f, 0.75f), brass, false);
                    frame.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                    CreatePrimitive(PrimitiveType.Cube, "BlackMarketGlass", slot + new Vector3(-0.065f, 0f, 0f), new Vector3(0.055f, 0.39f, 0.58f), row == 0 ? glassRed : glassGreen, false).transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                }
            }

            Vector3 marketLabelPosition = MarketPosition + new Vector3(-1.0f, 2.75f, 0f);
            Quaternion marketLabelRotation = Quaternion.Euler(0f, 90f, 0f);
            CreateLabelBacking("BlackMarketLabelBacking", marketLabelPosition, marketLabelRotation, new Vector2(3.65f, 0.66f), signBacking);
            CreateWorldLabel("BlackMarketLabel", "BLACK MARKET", marketLabelPosition, 0.18f, new Color(1f, 0.16f, 0.22f), marketLabelRotation);
            CreateStationLight("BlackMarketStationLight", MarketPosition + new Vector3(-1.0f, 2.3f, 0f), new Color(1f, 0.06f, 0.1f), 2.5f, 6.0f);

            CreatePrimitive(PrimitiveType.Cube, "FacetsTable", FacetsPosition + new Vector3(0.85f, 0.48f, 0f), new Vector3(1.15f, 0.96f, 4.3f), velvet, true);
            for (int board = 0; board < 3; board++)
            {
                Vector3 lampPosition = FacetsPosition + new Vector3(0.25f, 1.28f, -1.35f + board * 1.35f);
                CreatePrimitive(PrimitiveType.Cube, "FacetsLightboard", lampPosition, new Vector3(0.10f, 0.88f, 1.05f), board == 0 ? glassGreen : blackMetal, false).transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            }

            Vector3 facetsLabelPosition = FacetsPosition + new Vector3(0.55f, 2.2f, 0f);
            Quaternion facetsLabelRotation = Quaternion.Euler(0f, -90f, 0f);
            CreateLabelBacking("FacetsLabelBacking", facetsLabelPosition, facetsLabelRotation, new Vector2(2.1f, 0.66f), signBacking);
            CreateWorldLabel("FacetsLabel", "FACETS", facetsLabelPosition, 0.19f, new Color(0.25f, 0.85f, 1f), facetsLabelRotation);
            CreateStationLight("FacetsStationLight", FacetsPosition + new Vector3(0.7f, 2.1f, 0f), new Color(0.18f, 0.72f, 1f), 2.2f, 5.5f);
        }

        private static void CreateStationLight(string name, Vector3 position, Color color, float intensity, float range)
        {
            var lightObject = new GameObject(name);
            lightObject.transform.position = position;
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        private static GameObject CreatePrimitive(PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material, bool keepCollider)
        {
            GameObject primitive = GameObject.CreatePrimitive(type);
            primitive.name = name;
            primitive.transform.position = position;
            primitive.transform.localScale = scale;
            Renderer renderer = primitive.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            if (!keepCollider)
            {
                Collider collider = primitive.GetComponent<Collider>();
                if (collider != null)
                {
                    Destroy(collider);
                }
            }

            return primitive;
        }

        private static Material CreateLitMaterial(string name, Color color, float metallic, float smoothness, float emission = 0f)
        {
            Shader shader = Shader.Find("StealEveryGem/ProceduralSimpleLit");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Lit");
            }

            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            var material = new Material(shader)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave
            };
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }

            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", metallic);
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", smoothness);
            }

            if (emission > 0f && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }

            return material;
        }

        private static void CreateLabelBacking(string name, Vector3 labelPosition, Quaternion rotation, Vector2 size, Material material)
        {
            Vector3 backingPosition = labelPosition + rotation * new Vector3(0f, 0f, 0.045f);
            GameObject backing = CreatePrimitive(PrimitiveType.Cube, name, backingPosition, new Vector3(size.x, size.y, 0.045f), material, false);
            backing.transform.rotation = rotation;
        }

        private static void CreateWorldLabel(string name, string text, Vector3 position, float characterSize, Color color, Quaternion rotation)
        {
            var label = new GameObject(name);
            label.transform.position = position;
            label.transform.rotation = rotation;
            var mesh = label.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.characterSize = characterSize;
            mesh.fontSize = 64;
            mesh.color = color;

            Shader depthTextShader = Shader.Find("StealEveryGem/ProceduralTextUnlit");
            Renderer renderer = label.GetComponent<Renderer>();
            if (depthTextShader != null && renderer != null && renderer.sharedMaterial != null)
            {
                var material = new Material(depthTextShader)
                {
                    name = name + "_DepthText",
                    hideFlags = HideFlags.HideAndDontSave,
                    mainTexture = renderer.sharedMaterial.mainTexture,
                    color = color
                };
                renderer.sharedMaterial = material;
            }
        }

        private void CreateDigParticles()
        {
            var particlesObject = new GameObject("DigGemBurstParticles");
            _digParticles = particlesObject.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = _digParticles.main;
            main.duration = 0.5f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.15f, 1.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.075f, 0.12f);
            main.gravityModifier = 0.32f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.72f, 0.08f),
                new Color(1f, 0.04f, 0.08f));
            main.maxParticles = 400;
            main.playOnAwake = false;

            ParticleSystem.EmissionModule emission = _digParticles.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = _digParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.25f;
            ParticleSystem.VelocityOverLifetimeModule velocity = _digParticles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = new ParticleSystem.MinMaxCurve(1.3f);
            ParticleSystem.SizeOverLifetimeModule size = _digParticles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));

            ParticleSystemRenderer particleRenderer = _digParticles.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = CreateParticleMaterial();
        }

        private static Material CreateParticleMaterial()
        {
            Shader shader = Shader.Find("StealEveryGem/ProceduralParticleUnlit");
            if (shader == null)
            {
                shader = Shader.Find("StealEveryGem/ProceduralSimpleLit");
            }

            var material = new Material(shader)
            {
                name = "DigGemBurstParticles_Runtime",
                hideFlags = HideFlags.HideAndDontSave,
                enableInstancing = false
            };
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", Color.white);
            }

            return material;
        }

        private void HandleCursorInput()
        {
            if (WasKeyPressed(Key.Escape))
            {
                _cursorUnlockRequested = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                return;
            }

            if (WasMousePressed())
            {
                _cursorUnlockRequested = false;
            }

            if (!_cursorUnlockRequested)
            {
                LockCursor();
            }
        }

        private static void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void UpdateDigTarget()
        {
            _digTargetValid = false;
            if (_playerCamera == null)
            {
                return;
            }

            Ray ray = _playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            float planeY = 0.03f;
            if (Mathf.Abs(ray.direction.y) < 0.01f)
            {
                return;
            }

            float distance = (planeY - ray.origin.y) / ray.direction.y;
            if (distance <= 0f || distance > 8.5f)
            {
                return;
            }

            Vector3 hit = ray.GetPoint(distance);
            float normalizedPit = (hit.x * hit.x) / (PitHalfWidth * PitHalfWidth) + (hit.z * hit.z) / (PitHalfDepth * PitHalfDepth);
            if (normalizedPit > 1.12f)
            {
                return;
            }

            int power = EconomyCatalog.GetTool(_simulation.Economy.EquippedTool).Power;
            float reach = 3.2f + Mathf.Min(power, 10) * 0.28f;
            if (Vector3.Distance(_player.transform.position + Vector3.up * 1.45f, hit) > reach)
            {
                return;
            }

            _digTarget = hit;
            _digTargetValid = true;
        }

        private float GetDigRadius()
        {
            int power = EconomyCatalog.GetTool(_simulation.Economy.EquippedTool).Power;
            return 0.72f + Mathf.Min(power, 10) * 0.105f;
        }

        private bool HasGemsAtDigTarget()
        {
            return _digTargetValid
                && _gemRenderer != null
                && _gemRenderer.HasAvailableGems(_digTarget, GetDigRadius());
        }

        private void AdvanceSimulation(float deltaTime)
        {
            if (_machineBridge != null)
            {
                _machineBridge.SyncActiveTool(_simulation.Economy.EquippedTool);
            }

            ToolDefinition equippedTool = EconomyCatalog.GetTool(_simulation.Economy.EquippedTool);
            bool tubeLanceAutomationActive = equippedTool.Id == PlayableToolId.TubeLance &&
                _machineBridge != null &&
                _machineBridge.IsTubeLanceConnected;
            bool targetHasGems = tubeLanceAutomationActive ? _digTargetValid : HasGemsAtDigTarget();
            bool hasDigTarget = targetHasGems &&
                (tubeLanceAutomationActive || !_simulation.Economy.IsBagFull) &&
                !_simulation.Vault.IsExcavated(_simulation.CurrentChamber);
            ulong extractedTotal = 0UL;
            if (equippedTool.UseMode == ToolUseMode.Click)
            {
                bool clickPressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked;
                _digging = false;
                _simulation.SetToolActive(false);
                if (clickPressed && hasDigTarget)
                {
                    ulong burstExtracted = _simulation.ExtractBurst();
                    extractedTotal += burstExtracted;
                    if (burstExtracted > 0UL)
                    {
                        _audio.PlayDig(0.82f + equippedTool.Power * 0.045f);
                    }
                }
            }
            else
            {
                bool wantsDig = Mouse.current != null && Mouse.current.leftButton.isPressed && Cursor.lockState == CursorLockMode.Locked;
                bool canDig = wantsDig && hasDigTarget;
                _digging = canDig;
                _simulation.SetToolActive(tubeLanceAutomationActive ? false : canDig);
                _machineBridge?.UpdateTubeLanceExtraction(
                    equippedTool.Id == PlayableToolId.TubeLance,
                    tubeLanceAutomationActive && canDig,
                    _digTargetValid,
                    _digTarget);
            }

            const int maxCatchUpSteps = GameSimulation.FixedTicksPerSecond * 3;
            _simulationAccumulatorSeconds += Mathf.Min(deltaTime, 3f);
            int steps = 0;
            while (_simulationAccumulatorSeconds >= FixedStepSeconds && steps < maxCatchUpSteps)
            {
                _simulationAccumulatorSeconds -= FixedStepSeconds;
                ulong extractedBefore = _simulation.LifetimeExtractedGems;
                _simulation.Tick();
                extractedTotal += _simulation.LifetimeExtractedGems - extractedBefore;
                _machineBridge?.FixedTickOnce();
                steps++;
            }

            if (steps >= maxCatchUpSteps)
            {
                _simulationAccumulatorSeconds = 0d;
            }

            if (extractedTotal > 0UL)
            {
                ApplyVisualExcavation(extractedTotal);
            }

            bool full = _simulation.Economy.IsBagFull;
            if (full && !_wasBagFull)
            {
                ShowStatus("Bag full — fence it at the green machine.", 3.5f);
                _audio.PlayBagFull();
            }

            _wasBagFull = full;
        }

        private void ApplyVisualExcavation(ulong extracted)
        {
            if (!_digTargetValid)
            {
                return;
            }

            ApplyVisualExcavationAt(_digTarget, GetDigRadius(), extracted);
        }

        private void ApplyVisualExcavationAt(Vector3 target, float radius, ulong extracted)
        {
            if (_gemRenderer == null)
            {
                return;
            }

            long requested = (long)Math.Min(extracted, 10_000UL);
            _gemRenderer.Excavate(target, radius, requested);

            if (_digParticles != null)
            {
                _digParticles.transform.position = target + Vector3.up * 0.14f;
                _digParticles.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                int count = (int)Mathf.Clamp(5f + extracted * 0.8f, 8f, 34f);
                _digParticles.Emit(count);
            }
        }

        private void HandleContextActions()
        {
            if (WasKeyPressed(Key.F5))
            {
                SaveGame(true);
            }

            if (WasKeyPressed(Key.F9))
            {
                TryLoadGame(true);
            }

            if (WasKeyPressed(Key.F10))
            {
                if (Time.unscaledTime <= _newGameConfirmationExpiresAt)
                {
                    _newGameConfirmationExpiresAt = -1f;
                    StartNewGame();
                }
                else
                {
                    _newGameConfirmationExpiresAt = Time.unscaledTime + 4f;
                    ShowStatus("Press F10 again to abandon this heist and delete its save.", 3.8f);
                }
            }

            if (WasKeyPressed(Key.T) && _simulation.Economy.EquippedTool == PlayableToolId.TubeLance)
            {
                ToggleTubeLanceConnection();
                return;
            }

            bool interactPressed = WasKeyPressed(Key.E);
            bool bagPurchasePressed = WasKeyPressed(Key.R);
            bool nearTubePort = IsNear(VerticalSliceMachineLayout.GetTubePortPosition(0), VerticalSliceMachineLayout.TubePortInteractionRadius);
            bool nearDroneDock = IsNear(VerticalSliceMachineLayout.TransportDroneDockPosition, VerticalSliceMachineLayout.DroneDockInteractionRadius);
            bool nearFence = IsNear(FencePosition, 2.35f);
            bool nearMarket = IsNear(MarketPosition + new Vector3(-1.1f, 0f, 0f), 3.4f);
            bool nearHatch = IsNear(DescentRopePosition, DescentInteractionRadius);

            if (nearTubePort && interactPressed)
            {
                TryDepositBagAtTubePort();
                return;
            }

            if (nearDroneDock && interactPressed)
            {
                UseTransportDroneDock();
                return;
            }

            if (nearHatch && interactPressed)
            {
                TryDescendChamber();
                return;
            }

            if (nearFence && interactPressed)
            {
                FenceBag();
                return;
            }

            if (IsNearFacets() && interactPressed)
            {
                OpenFacetsBoard();
                return;
            }

            if (!nearMarket)
            {
                return;
            }

            if (interactPressed)
            {
                TryPurchaseNextTool();
            }

            if (bagPurchasePressed)
            {
                TryPurchaseNextBag();
            }
        }

        private void ToggleTubeLanceConnection()
        {
            if (_machineBridge == null)
            {
                return;
            }

            if (_machineBridge.IsTubeLanceConnected)
            {
                var disconnect = _machineBridge.DisconnectTubeLance();
                if (disconnect.Completed)
                {
                    ShowStatus("Tube lance disconnected — extraction returns to the bag.", 2.8f);
                }
                else
                {
                    ShowStatus(disconnect.FailureReason, 2.5f);
                    _audio.PlayDenied();
                }

                return;
            }

            Vector3 target = _digTargetValid ? _digTarget : _player.transform.position;
            var connect = _machineBridge.TryConnectTubeLance(_player.transform.position, target);
            if (connect.Completed)
            {
                ShowStatus("Tube lance connected — held extraction routes through tube port 0 and bypasses the bag.", 4f);
                _audio.PlayPurchase();
            }
            else
            {
                ShowStatus(connect.FailureReason, 2.8f);
                _audio.PlayDenied();
            }
        }

        private void TryDepositBagAtTubePort()
        {
            if (_machineBridge == null)
            {
                return;
            }

            ulong bagCount = _simulation.Economy.BagTotal;
            if (bagCount == 0UL)
            {
                ShowStatus("Tube port is idle — bring a loaded bag.", 2.5f);
                _audio.PlayDenied();
                return;
            }

            var result = _machineBridge.TryDepositBagAtTubePort(VerticalSliceMachineLayout.LocalPlayerIndex, 0);
            if (!result.Completed)
            {
                ShowStatus(result.FailureReason, 2.8f);
                _audio.PlayDenied();
                return;
            }

            ShowStatus($"Tube port accepted {bagCount:N0} gems — routed sale in transit.", 3.4f);
            _audio.PlayFence(bagCount);
            SaveGame(false);
        }

        private void UseTransportDroneDock()
        {
            if (_machineBridge == null)
            {
                return;
            }

            int assigned = _machineBridge.GetAssignedTransportDroneCount(VerticalSliceMachineLayout.LocalPlayerIndex);
            if (assigned == 0)
            {
                var purchase = _machineBridge.TryPurchaseNextTransportDrone(VerticalSliceMachineLayout.LocalPlayerIndex);
                if (purchase.Completed)
                {
                    ShowStatus("Transport drone unlocked and assigned to your bag.", 3.2f);
                    _audio.PlayPurchase();
                    SaveGame(false);
                }
                else
                {
                    ShowStatus(purchase.FailureReason, 2.8f);
                    _audio.PlayDenied();
                }

                return;
            }

            ulong bagCount = _simulation.Economy.BagTotal;
            var dispatch = _machineBridge.TryDispatchTransportDrone(VerticalSliceMachineLayout.LocalPlayerIndex);
            if (dispatch.Completed)
            {
                ShowStatus($"Transport drone dispatch requested — ferrying from a bag holding {bagCount:N0} gems.", 3.2f);
                _audio.PlayPurchase();
            }
            else
            {
                ShowStatus(dispatch.FailureReason, 2.8f);
                _audio.PlayDenied();
            }
        }

        private bool IsNearFacets()
        {
            return IsNear(FacetsPosition + new Vector3(1.1f, 0f, 0f), 3.4f);
        }

        private ulong UnfencedGemsInCurrentChamber()
        {
            ChamberDefinition chamber = GemCatalog.GetChamber(_simulation.CurrentChamber);
            ulong fenced = _simulation.Economy.FencedTotalForChamber(_simulation.CurrentChamber);
            return fenced >= chamber.TotalGems ? 0UL : chamber.TotalGems - fenced;
        }

        private bool IsHeistComplete()
        {
            return _simulation.Economy.IsChamberFenced(ChamberId.Vault)
                && _simulation.Economy.IsChamberFenced(ChamberId.Strongroom)
                && _simulation.Economy.IsChamberFenced(ChamberId.Hoard);
        }

        private void TryDescendChamber()
        {
            if (_simulation.CurrentChamber == ChamberId.Hoard)
            {
                ShowStatus("The Hoard is the final chamber.", 2.5f);
                _audio.PlayDenied();
                return;
            }

            ChamberDefinition chamber = GemCatalog.GetChamber(_simulation.CurrentChamber);
            if (!_simulation.IsHatchOpen(_simulation.CurrentChamber))
            {
                ulong remaining = UnfencedGemsInCurrentChamber();
                ShowStatus($"Hatch sealed — fence {remaining:N0} more {chamber.DisplayName} gems.", 3.2f);
                _audio.PlayDenied();
                return;
            }

            if (!_simulation.TryDescend())
            {
                _audio.PlayDenied();
                return;
            }

            ChamberDefinition destination = GemCatalog.GetChamber(_simulation.CurrentChamber);
            ConfigureGemFieldForChamber(_simulation.CurrentChamber);
            _gemRenderer.RebuildFromSettings();
            ApplyPlayerTransform(new PlayerSaveTransform
            {
                X = PlayerSpawnPosition.x,
                Y = PlayerSpawnPosition.y,
                Z = PlayerSpawnPosition.z,
                YawDegrees = 180f,
                PitchDegrees = -5f
            });
            ShowStatus($"Descended into {destination.DisplayName.ToUpperInvariant()} — {destination.TotalGems:N0} gems below. New FACETS board unlocked.", 5.5f);
            _audio.PlayDescend();
            SaveGame(false);
        }

        private void UpdateHatchVisual()
        {
            if (_hatchDoor == null)
            {
                return;
            }

            bool open = _simulation.CurrentChamber != ChamberId.Hoard && _simulation.IsHatchOpen(_simulation.CurrentChamber);
            if (_hatchDoor.activeSelf == open)
            {
                _hatchDoor.SetActive(!open);
            }
        }

        private void OpenFacetsBoard()
        {
            _facetsBoard.Open();
            _player.InputEnabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void CloseFacetsBoard()
        {
            _facetsBoard.Close();
            _player.InputEnabled = true;
            _cursorUnlockRequested = false;
            LockCursor();
        }

        private void UpdateFacetsBoard()
        {
            switch (_facetsBoard.ReadInput())
            {
                case FacetsBoardCommand.Close:
                    CloseFacetsBoard();
                    break;
                case FacetsBoardCommand.Cut:
                    FacetDefinition facet = _facetsBoard.FocusedFacet;
                    if (_simulation.TryCutFacet(facet))
                    {
                        ShowStatus($"{facet.DisplayName} cut.", 2.2f);
                        _audio.PlayPurchase();
                        SaveGame(false);
                    }
                    else
                    {
                        _audio.PlayDenied();
                    }

                    break;
            }
        }

        private bool IsNear(Vector3 position, float radius)
        {
            Vector3 playerPosition = _player.transform.position;
            playerPosition.y = position.y;
            return Vector3.Distance(playerPosition, position) <= radius;
        }

        private void FenceBag()
        {
            if (_simulation.Economy.BagTotal == 0)
            {
                ShowStatus("Nothing to fence yet.", 2.2f);
                _audio.PlayDenied();
                return;
            }

            SaleReceipt receipt = _simulation.FenceBag();
            ulong fencedGemCount = 0UL;
            foreach (SaleLine line in receipt.Lines)
            {
                fencedGemCount += line.Count;
            }

            ShowStatus($"Fenced {FormatMoney(receipt.TotalCents)}", 3.2f);
            _audio.PlayFence(fencedGemCount);
            SaveGame(false);
            if (_simulation.CurrentChamber == ChamberId.Hoard && _simulation.IsHatchOpen(ChamberId.Hoard))
            {
                ShowStatus("EVERY GEM IS FENCED — the heist is complete.", 8f);
            }
            else if (_simulation.CurrentChamber != ChamberId.Hoard && _simulation.IsHatchOpen(_simulation.CurrentChamber))
            {
                ShowStatus($"{GemCatalog.GetChamber(_simulation.CurrentChamber).DisplayName.ToUpperInvariant()} IS CLEAN — hatch unlocked.", 6f);
            }
        }

        private void TryPurchaseNextTool()
        {
            int nextIndex = FindNextToolIndex();
            if (nextIndex < 0)
            {
                ShowStatus("Every extraction tool is already owned.", 2.6f);
                return;
            }

            var tool = (PlayableToolId)nextIndex;
            ToolDefinition definition = EconomyCatalog.GetTool(tool);
            if (_simulation.CurrentChamber < definition.UnlockChamber)
            {
                ShowStatus($"{definition.DisplayName} is locked until {GemCatalog.GetChamber(definition.UnlockChamber).DisplayName}.", 3f);
                _audio.PlayDenied();
                return;
            }

            if (!_simulation.Economy.TryPurchaseTool(tool))
            {
                ShowStatus($"Need {FormatMoney(definition.PriceCents)} for {definition.DisplayName}.", 2.8f);
                _audio.PlayDenied();
                return;
            }

            _player.ToolHotbar.GrantTool(HotbarIds[nextIndex], true);
            ShowStatus($"{definition.DisplayName} acquired.", 2.8f);
            _audio.PlayPurchase();
            SaveGame(false);
        }

        private void TryPurchaseNextBag()
        {
            int nextIndex = _simulation.Economy.BagIndex + 1;
            if (nextIndex >= EconomyCatalog.BagCount)
            {
                ShowStatus("No larger bag exists.", 2.5f);
                return;
            }

            BagDefinition next = EconomyCatalog.GetBag(nextIndex);
            if (!_simulation.Economy.TryPurchaseNextBag())
            {
                ShowStatus($"Need {FormatMoney(next.PriceCents)} for {next.DisplayName}.", 2.8f);
                _audio.PlayDenied();
                return;
            }

            ShowStatus($"{next.DisplayName} acquired — capacity {_simulation.Economy.BagCapacity:N0}.", 3f);
            _audio.PlayPurchase();
            SaveGame(false);
        }

        private int FindNextToolIndex()
        {
            for (int i = 1; i < EconomyCatalog.ToolCount; i++)
            {
                if (!_simulation.Economy.OwnsTool((PlayableToolId)i))
                {
                    return i;
                }
            }

            return -1;
        }

        private void SyncEconomyToolSelection()
        {
            string selected = _player.ToolHotbar.State.SelectedToolId;
            if (string.IsNullOrEmpty(selected))
            {
                return;
            }

            for (int i = 0; i < HotbarIds.Length; i++)
            {
                if (string.Equals(selected, HotbarIds[i], StringComparison.OrdinalIgnoreCase))
                {
                    _simulation.Economy.TryEquip((PlayableToolId)i);
                    return;
                }
            }
        }

        private string SaveFilePath => Path.Combine(Application.persistentDataPath, "vertical_slice_save.json");

        private void SaveGame(bool announce)
        {
            try
            {
                string temporaryPath = SaveFilePath + ".tmp";
                long[] visualCellRemaining = _gemRenderer != null && _gemRenderer.DensityField != null
                    ? _gemRenderer.DensityField.CreateRemainingCountSnapshot()
                    : Array.Empty<long>();
                string machineAutomationJson = string.Empty;
                string machineToolAutomationJson = string.Empty;
                _machineBridge?.CaptureSaveJson(out machineAutomationJson, out machineToolAutomationJson);
                File.WriteAllText(temporaryPath, SaveGameSerializer.CaptureJson(
                    _simulation,
                    CapturePlayerTransform(),
                    visualCellRemaining,
                    machineAutomationJson,
                    machineToolAutomationJson));
                File.Move(temporaryPath, SaveFilePath, true);
                if (announce)
                {
                    ShowStatus("Heist progress saved.", 2.2f);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Vertical-slice save failed: {ex.Message}");
                if (announce)
                {
                    ShowStatus("Save failed — see log.", 2.5f);
                }
            }
        }

        private bool TryLoadGame(bool announce)
        {
            if (!File.Exists(SaveFilePath))
            {
                if (announce)
                {
                    ShowStatus("No saved heist exists.", 2.2f);
                }

                return false;
            }

            try
            {
                string json = File.ReadAllText(SaveFilePath);
                GameSaveData saveData = JsonSerializer.Deserialize<GameSaveData>(json)
                    ?? throw new InvalidOperationException("Save data is empty.");
                GameSimulation restoredSimulation = SaveGameSerializer.Restore(saveData);
                PlayableMachineAutomationBridge restoredBridge = CreateMachineBridge(restoredSimulation);
                try
                {
                    restoredBridge.RestoreFromSave(saveData.MachineAutomationJson, saveData.MachineToolAutomationJson);
                }
                catch
                {
                    restoredBridge.Dispose();
                    throw;
                }

                if (_machineBridge != null)
                {
                    _machineBridge.MachineExtractionOccurred -= HandleMachineExtraction;
                    _machineBridge.Dispose();
                }

                _simulation = restoredSimulation;
                _machineBridge = restoredBridge;
                ConfigureGemFieldForChamber(_simulation.CurrentChamber);
                if (saveData.PlayerTransform != null)
                {
                    ApplyPlayerTransform(saveData.PlayerTransform);
                }

                SyncHotbarToEconomy();
                RebuildVisualFieldForLoadedProgress(saveData.VisualCellRemaining);
                _simulationAccumulatorSeconds = 0d;
                _wasBagFull = _simulation.Economy.IsBagFull;
                ShowStatus("Saved heist loaded.", 2.8f);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Vertical-slice load failed: {ex.Message}");
                if (announce)
                {
                    ShowStatus("Save could not be loaded — current heist preserved.", 3f);
                }

                return false;
            }
        }

        private void StartNewGame()
        {
            if (_machineBridge != null)
            {
                _machineBridge.MachineExtractionOccurred -= HandleMachineExtraction;
                _machineBridge.Dispose();
            }

            _simulation = new GameSimulation();
            _machineBridge = CreateMachineBridge(_simulation);
            _simulationAccumulatorSeconds = 0d;
            _wasBagFull = false;
            SyncHotbarToEconomy();
            ConfigureGemFieldForChamber(ChamberId.Vault);
            _gemRenderer.RebuildFromSettings();
            ApplyPlayerTransform(new PlayerSaveTransform
            {
                X = PlayerSpawnPosition.x,
                Y = PlayerSpawnPosition.y,
                Z = PlayerSpawnPosition.z,
                YawDegrees = 180f,
                PitchDegrees = -5f
            });
            try
            {
                if (File.Exists(SaveFilePath))
                {
                    File.Delete(SaveFilePath);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Vertical-slice save deletion failed: {ex.Message}");
            }

            ShowStatus("New heist started.", 2.8f);
        }

        private PlayerSaveTransform CapturePlayerTransform()
        {
            float pitch = 0f;
            if (_playerCamera != null)
            {
                float xRotation = _playerCamera.transform.localEulerAngles.x;
                pitch = xRotation > 180f ? xRotation - 360f : xRotation;
            }

            Vector3 position = _player.transform.position;
            return new PlayerSaveTransform
            {
                X = position.x,
                Y = position.y,
                Z = position.z,
                YawDegrees = _player.transform.eulerAngles.y,
                PitchDegrees = pitch
            };
        }

        private void ApplyPlayerTransform(PlayerSaveTransform transform)
        {
            if (!float.IsFinite(transform.X) || !float.IsFinite(transform.Y) || !float.IsFinite(transform.Z)
                || !float.IsFinite(transform.YawDegrees) || !float.IsFinite(transform.PitchDegrees))
            {
                return;
            }

            CharacterController controller = _player.GetComponent<CharacterController>();
            if (controller != null)
            {
                controller.enabled = false;
            }

            _player.transform.position = new Vector3(transform.X, transform.Y, transform.Z);
            _player.SetLook(transform.YawDegrees, transform.PitchDegrees);
            if (controller != null)
            {
                controller.enabled = true;
            }

            Physics.SyncTransforms();
        }

        private void SyncHotbarToEconomy()
        {
            for (int i = 0; i < HotbarIds.Length; i++)
            {
                bool owned = _simulation.Economy.OwnsTool((PlayableToolId)i);
                if (owned)
                {
                    _player.ToolHotbar.GrantTool(HotbarIds[i]);
                }
                else
                {
                    _player.ToolHotbar.RevokeTool(HotbarIds[i]);
                }
            }

            int equippedIndex = (int)_simulation.Economy.EquippedTool;
            string equippedHotbarId = HotbarIds[equippedIndex];
            for (int slot = 0; slot < _player.ToolHotbar.State.Count; slot++)
            {
                if (string.Equals(_player.ToolHotbar.State.ToolIds[slot], equippedHotbarId, StringComparison.OrdinalIgnoreCase))
                {
                    _player.ToolHotbar.State.SelectIndex(slot);
                    break;
                }
            }
        }

        private void RebuildVisualFieldForLoadedProgress(long[] visualCellRemaining)
        {
            _gemRenderer.RebuildFromSettings();
            bool restoredExactCells = false;
            if (visualCellRemaining.Length > 0)
            {
                try
                {
                    _gemRenderer.DensityField.RestoreRemainingCounts(visualCellRemaining);
                    restoredExactCells = true;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"Exact visual gem-cell save data was incompatible and will be approximated: {ex.Message}");
                }
            }

            if (restoredExactCells)
            {
                _gemRenderer.MarkAllChunksDirty();
                return;
            }

            ChamberDefinition chamber = GemCatalog.GetChamber(_simulation.CurrentChamber);
            ulong extracted = chamber.TotalGems - _simulation.Vault.Remaining(_simulation.CurrentChamber);
            if (extracted > 0)
            {
                _gemRenderer.Excavate(Vector3.zero, 30f, (long)extracted);
                _gemRenderer.MarkAllChunksDirty();
            }
        }

        private void UpdateDigAudio(float deltaTime)
        {
            if (!_digging)
            {
                _digSoundCountdown = 0.025f;
                return;
            }

            _digSoundCountdown -= deltaTime;
            if (_digSoundCountdown <= 0f)
            {
                int power = EconomyCatalog.GetTool(_simulation.Economy.EquippedTool).Power;
                _audio.PlayDig(0.82f + power * 0.045f);
                _digSoundCountdown = Mathf.Max(0.085f, 0.17f - power * 0.006f);
            }
        }

        private void ShowStatus(string message, float durationSeconds)
        {
            _statusMessage = message;
            _statusMessageExpiresAt = Time.unscaledTime + durationSeconds;
        }

        private void OnGUI()
        {
            EnsureGuiStyles();
            if (_simulation == null || _hudStyle == null || _smallStyle == null || _promptStyle == null || _messageStyle == null || _titleStyle == null)
            {
                return;
            }

            if (_facetsBoard.IsOpen)
            {
                if (Event.current.type == EventType.Repaint)
                {
                    _facetsBoard.Draw(_simulation);
                }

                return;
            }

            DrawHud();
            DrawCrosshair();
            DrawPrompt();
            DrawStatusMessage();
            DrawCompletionOverlay();
        }

        private static float GetUiScale()
        {
            return Mathf.Clamp(Screen.height / 1080f, 0.78f, 1.25f);
        }

        private void EnsureGuiStyles()
        {
            if (_hudStyle != null && _guiScreenWidth == Screen.width && _guiScreenHeight == Screen.height)
            {
                return;
            }

            _guiScreenWidth = Screen.width;
            _guiScreenHeight = Screen.height;
            float scale = GetUiScale();
            _hudStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(17f * scale),
                normal = { textColor = new Color(0.91f, 0.96f, 1f) },
                fontStyle = FontStyle.Bold
            };
            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(12f * scale),
                alignment = TextAnchor.LowerRight,
                normal = { textColor = new Color(0.68f, 0.78f, 0.84f) }
            };
            _promptStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(17f * scale),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.42f, 1f, 0.63f) },
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            _messageStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(19f * scale),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 0.84f, 0.24f) },
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(13f * scale),
                normal = { textColor = new Color(1f, 0.72f, 0.18f) },
                fontStyle = FontStyle.Bold
            };
        }

        private void DrawHud()
        {
            float scale = GetUiScale();
            float x = 18f * scale;
            float y = 16f * scale;
            float width = 500f * scale;
            float lineHeight = 23f * scale;
            DrawPanel(new Rect(x - 8f * scale, y - 8f * scale, width, 177f * scale), new Color(0.005f, 0.008f, 0.012f, 0.72f));
            GUI.Label(new Rect(x, y, width, 18f * scale), "STEAL EVERY GEM  //  FIRST PLAYABLE", _titleStyle);
            y += 22f * scale;
            GUI.Label(new Rect(x, y, width, lineHeight), $"MONEY   {FormatMoney(_simulation.Economy.WalletCents)}", _hudStyle);
            y += lineHeight;
            GUI.Label(new Rect(x, y, width, lineHeight), $"BAG     {_simulation.Economy.BagTotal:N0} / {_simulation.Economy.BagCapacity:N0}", _hudStyle);
            float bagFill = (float)((double)_simulation.Economy.BagTotal / Math.Max(1UL, _simulation.Economy.BagCapacity));
            DrawBar(new Rect(x + 295f * scale, y + 7f * scale, 120f * scale, 8f * scale), bagFill, new Color(0.12f, 0.72f, 1f));
            y += lineHeight;
            ChamberDefinition chamber = GemCatalog.GetChamber(_simulation.CurrentChamber);
            ulong remaining = _simulation.Vault.Remaining(_simulation.CurrentChamber);
            ulong excavated = chamber.TotalGems - remaining;
            GUI.Label(new Rect(x, y, width, lineHeight), $"{chamber.DisplayName.ToUpperInvariant()}   {remaining:N0} LEFT   ({excavated:N0} TAKEN)", _hudStyle);
            y += lineHeight;
            GUI.Label(new Rect(x, y, width, lineHeight), $"CARATS  {_simulation.CaratBalance:N0}   NEXT IN {_simulation.GemsUntilNextCarat:N0}", _hudStyle);
            y += lineHeight;
            ToolDefinition tool = EconomyCatalog.GetTool(_simulation.Economy.EquippedTool);
            string toolMode;
            decimal toolOutput = _simulation.GetToolOutputMicroGems(tool.Id) / (decimal)GameSimulation.MicroGemsPerGem;
            if (tool.UseMode == ToolUseMode.Click)
            {
                float cooldownSeconds = _simulation.MicrosecondsUntilNextBurstUse / (float)GameSimulation.MicrosecondsPerSecond;
                toolMode = cooldownSeconds > 0.01f
                    ? $"CLICK {toolOutput:#,0.##}/USE · {cooldownSeconds:0.0}s"
                    : $"CLICK {toolOutput:#,0.##}/USE · READY";
            }
            else
            {
                toolMode = $"HOLD {toolOutput:#,0.##}/S";
            }

            GUI.Label(new Rect(x, y, width, lineHeight), $"TOOL    {tool.DisplayName.ToUpperInvariant()}  ·  {toolMode}", _hudStyle);
            y += lineHeight;
            ulong machinePayload = _machineBridge != null ? _machineBridge.GetMachinePayloadGemCount() : 0UL;
            int droneCount = _machineBridge != null ? _machineBridge.GetAssignedTransportDroneCount(VerticalSliceMachineLayout.LocalPlayerIndex) : 0;
            string machineMode = _machineBridge != null && _machineBridge.IsTubeLanceConnected ? "LANCE LINKED" : $"{droneCount} DRONE" + (droneCount == 1 ? string.Empty : "S");
            GUI.Label(new Rect(x, y, width, lineHeight), $"MACHINES  {machinePayload:N0} IN TRANSIT · {machineMode}", _hudStyle);

            GUI.Label(
                new Rect(Screen.width - 610f * scale, Screen.height - 88f * scale, 592f * scale, 42f * scale),
                "WASD move · mouse look · LMB use tool\nE interact · T tube link · R bag · Q/] tools · F5/F9 save/load",
                _smallStyle);
        }

        private void DrawCrosshair()
        {
            float centerX = Screen.width * 0.5f;
            float centerY = Screen.height * 0.5f;
            Color color = _digTargetValid ? new Color(0.35f, 1f, 0.58f, 0.95f) : new Color(1f, 1f, 1f, 0.72f);
            DrawSolid(new Rect(centerX - 9f, centerY - 1f, 18f, 2f), color);
            DrawSolid(new Rect(centerX - 1f, centerY - 9f, 2f, 18f), color);
        }

        private void DrawPrompt()
        {
            string prompt;
            if (IsNear(VerticalSliceMachineLayout.GetTubePortPosition(0), VerticalSliceMachineLayout.TubePortInteractionRadius))
            {
                bool tubePortAvailable = _machineBridge != null &&
                    _machineBridge.IsMachineAvailableInCurrentChamber(MachineAutomationTuning.CreateTubePortId(0));
                prompt = !tubePortAvailable
                    ? "TUBE PORT 0 — STRONGROOM LOGISTICS OFFLINE"
                    : _simulation.Economy.BagTotal > 0
                        ? $"E — LOAD {_simulation.Economy.BagTotal:N0} GEMS INTO TUBE PORT"
                        : "TUBE PORT 0 — INDUSTRIAL SALE INTAKE";
            }
            else if (IsNear(VerticalSliceMachineLayout.TransportDroneDockPosition, VerticalSliceMachineLayout.DroneDockInteractionRadius))
            {
                int assignedDrones = _machineBridge != null
                    ? _machineBridge.GetAssignedTransportDroneCount(VerticalSliceMachineLayout.LocalPlayerIndex)
                    : 0;
                if (assignedDrones == 0)
                {
                    long costCents = -1L;
                    if (_machineBridge != null)
                    {
                        costCents = _machineBridge.TryGetNextLockedTransportDrone(out _, out costCents) ? costCents : -1L;
                    }

                    prompt = costCents >= 0L
                        ? $"E — BUY TRANSPORT DRONE {FormatMoney(costCents)}"
                        : "DRONE DOCK — FLEET COMPLETE";
                }
                else
                {
                    prompt = _simulation.Economy.BagTotal > 0
                        ? $"E — DISPATCH DRONE FOR {_simulation.Economy.BagTotal:N0}-GEM BAG"
                        : "DRONE DOCK — LOAD YOUR BAG FIRST";
                }
            }
            else if (IsNear(FencePosition, 2.35f))
            {
                prompt = _simulation.Economy.BagTotal > 0
                    ? $"E — FENCE {_simulation.Economy.BagTotal:N0} GEMS"
                    : "FENCE MACHINE — BRING GEMS";
            }
            else if (IsNear(MarketPosition + new Vector3(-1.1f, 0f, 0f), 3.4f))
            {
                string toolText = "ALL TOOLS OWNED";
                int nextToolIndex = FindNextToolIndex();
                if (nextToolIndex >= 0)
                {
                    ToolDefinition nextTool = EconomyCatalog.GetTool((PlayableToolId)nextToolIndex);
                    toolText = _simulation.CurrentChamber < nextTool.UnlockChamber
                        ? $"{nextTool.DisplayName.ToUpperInvariant()} UNLOCKS IN {GemCatalog.GetChamber(nextTool.UnlockChamber).DisplayName.ToUpperInvariant()}"
                        : $"E BUY {nextTool.DisplayName.ToUpperInvariant()} {FormatMoney(nextTool.PriceCents)}";
                }

                string bagText = "MAX BAG";
                int nextBagIndex = _simulation.Economy.BagIndex + 1;
                if (nextBagIndex < EconomyCatalog.BagCount)
                {
                    BagDefinition nextBag = EconomyCatalog.GetBag(nextBagIndex);
                    bagText = $"R BUY {nextBag.DisplayName.ToUpperInvariant()} {FormatMoney(nextBag.PriceCents)}";
                }

                prompt = toolText + "\n" + bagText;
            }
            else if (IsNearFacets())
            {
                prompt = $"E — OPEN FACETS BOARD ({_simulation.CaratBalance:N0} CARATS)";
            }
            else if (IsNear(DescentRopePosition, DescentInteractionRadius))
            {
                if (_simulation.CurrentChamber == ChamberId.Hoard)
                {
                    prompt = "THE FINAL HOARD — FENCE EVERY GEM";
                }
                else if (_simulation.IsHatchOpen(_simulation.CurrentChamber))
                {
                    prompt = $"E — USE ROPE: DESCEND INTO {GemCatalog.GetChamber((ChamberId)((int)_simulation.CurrentChamber + 1)).DisplayName.ToUpperInvariant()}";
                }
                else
                {
                    prompt = $"DESCENT ROPE — HATCH SEALED, {UnfencedGemsInCurrentChamber():N0} GEMS REMAIN";
                }
            }
            else if (_simulation.Economy.EquippedTool == PlayableToolId.TubeLance && _machineBridge != null && _machineBridge.IsTubeLanceConnected)
            {
                prompt = _digTargetValid
                    ? "HOLD LMB — TUBE-LANCE GEMS ROUTE TO SALE"
                    : "TUBE LANCE LINKED — AIM INTO THE GEM PIT";
            }
            else if (_simulation.Economy.IsBagFull)
            {
                prompt = "BAG FULL — GO TO THE GREEN FENCE MACHINE";
            }
            else if (_digTargetValid)
            {
                prompt = "HOLD LMB — STEAL GEMS";
            }
            else
            {
                prompt = "AIM INTO THE GEM PIT";
            }

            float scale = GetUiScale();
            float width = Mathf.Min(Screen.width - 80f * scale, 900f * scale);
            float height = (prompt.IndexOf('\n') >= 0 ? 66f : 38f) * scale;
            Rect rect = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.82f, width, height);
            DrawPanel(rect, new Color(0.002f, 0.005f, 0.006f, 0.62f));
            GUI.Label(rect, prompt, _promptStyle);
        }

        private void DrawCompletionOverlay()
        {
            if (!IsHeistComplete())
            {
                return;
            }

            float scale = GetUiScale();
            float width = Mathf.Min(Screen.width - 80f * scale, 980f * scale);
            float height = 190f * scale;
            Rect rect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            DrawPanel(rect, new Color(0.025f, 0.012f, 0.002f, 0.94f));
            GUI.Label(
                new Rect(rect.x + 30f * scale, rect.y + 24f * scale, rect.width - 60f * scale, 42f * scale),
                "HEIST COMPLETE — EVERY GEM FENCED",
                _messageStyle);
            long elapsedSeconds = _simulation.ElapsedMicroseconds / GameSimulation.MicrosecondsPerSecond;
            long elapsedHours = elapsedSeconds / 3600L;
            long elapsedMinutes = elapsedSeconds / 60L % 60L;
            long elapsedRemainderSeconds = elapsedSeconds % 60L;
            GUI.Label(
                new Rect(rect.x + 40f * scale, rect.y + 82f * scale, rect.width - 80f * scale, 70f * scale),
                $"{_simulation.LifetimeExtractedGems:N0} gems stolen  ·  {FormatMoney(_simulation.Economy.LifetimeFencedCents)} fenced  ·  {_simulation.Facets.CutCount}/{FacetCatalog.TotalFacetCount} facets cut  ·  {elapsedHours:00}:{elapsedMinutes:00}:{elapsedRemainderSeconds:00}",
                _promptStyle);
            GUI.Label(
                new Rect(rect.x + 40f * scale, rect.y + 140f * scale, rect.width - 80f * scale, 30f * scale),
                "F10 twice starts a new heist",
                _smallStyle);
        }

        private void DrawStatusMessage()
        {
            if (string.IsNullOrEmpty(_statusMessage) || Time.unscaledTime > _statusMessageExpiresAt)
            {
                return;
            }

            float scale = GetUiScale();
            float width = Mathf.Min(Screen.width - 100f * scale, 760f * scale);
            float height = 42f * scale;
            Rect rect = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.15f, width, height);
            DrawPanel(rect, new Color(0.04f, 0.018f, 0.002f, 0.72f));
            GUI.Label(rect, _statusMessage, _messageStyle);
        }

        internal static void DrawPanel(Rect rect, Color color)
        {
            DrawSolid(rect, color);
            DrawSolid(new Rect(rect.x, rect.y, rect.width, 1f), new Color(1f, 0.72f, 0.18f, 0.32f));
        }

        private static void DrawBar(Rect rect, float fill, Color color)
        {
            DrawSolid(rect, new Color(0.01f, 0.018f, 0.025f, 0.9f));
            DrawSolid(new Rect(rect.x + 1f, rect.y + 1f, Mathf.Max(0f, rect.width - 2f) * Mathf.Clamp01(fill), rect.height - 2f), color);
        }

        internal static void DrawSolid(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        internal static bool WasKeyPressed(Key key)
        {
            return Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;
        }

        private static bool WasMousePressed()
        {
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        }

        private static string FormatMoney(long cents)
        {
            decimal dollars = cents / 100m;
            decimal absolute = Math.Abs(dollars);
            if (absolute >= 1_000_000_000m)
            {
                return $"${dollars / 1_000_000_000m:0.##}B";
            }

            if (absolute >= 1_000_000m)
            {
                return $"${dollars / 1_000_000m:0.##}M";
            }

            if (absolute >= 10_000m)
            {
                return $"${dollars / 1_000m:0.#}K";
            }

            return $"${dollars:0.00}";
        }
    }
}
