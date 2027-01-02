#nullable enable

using System;
using System.IO;
using System.Text.Json;
using StealEveryGem.PlayableCore;
using StealEveryGem.Player.Spike;
using StealEveryGem.UI;
using StealEveryGem.World.SpikeGemRender;
using StealEveryGem.World.SpikeVault;
using UnityEngine;
using UnityEngine.InputSystem;
using PlayableToolId = StealEveryGem.PlayableCore.ToolId;

namespace StealEveryGem.VerticalSlice
{
    /// <summary>
    /// First playable end-to-end slice: first-person movement, visual excavation, exact core ledger,
    /// bag pressure, fencing, sequential upgrades, and persistent target-scale economy numbers.
    /// This is intentionally self-bootstrapping so the normal Bootstrap scene remains lightweight.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class VerticalSliceGameController : MonoBehaviour, IVerticalSliceShellHost
    {
        private const double FixedStepSeconds = 1.0 / GameSimulation.FixedTicksPerSecond;
        private const float BaseMouseDegreesPerPixel = 0.11f;

        private static readonly Vector3 PlayerSpawnPosition = new Vector3(0f, 0.08f, 10.65f);
        private const float DescentInteractionRadius = 2.1f;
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
        private VerticalSliceRuntimeComposition _composition = null!;
        private VerticalSliceGameShellController _shell = null!;
        private readonly VerticalSliceShellView _shellView = new VerticalSliceShellView();
        private VerticalSliceToolUseBridge _toolUseBridge = null!;
        private VaultArchitectureGenerator _vaultGenerator = null!;
        private VerticalSliceVaultLayout _vaultLayout = VerticalSliceVaultLayoutAdapter.CreateDefault();
        private SpikePlayerController _player = null!;
        private Camera _playerCamera = null!;
        private SpikeGemRenderController _gemRenderer = null!;
        private VerticalSliceAudio _audio = null!;
        private readonly FacetsBoardView _facetsBoard = new FacetsBoardView();
        private readonly VerticalSliceMarketView _marketView = new VerticalSliceMarketView();
        private readonly VerticalSliceFenceLedgerView _fenceLedgerView = new VerticalSliceFenceLedgerView();
        private bool IsGameplayOverlayOpen => _facetsBoard.IsOpen || _marketView.IsOpen;
        private ParticleSystem _digParticles = null!;
        private GameObject? _hatchDoor;

        private Vector3 _digTarget;
        private bool _digTargetValid;
        private bool _digging;
        private bool _wasBagFull;
        private double _simulationAccumulatorSeconds;
        private float _digSoundCountdown;
        private bool _cursorUnlockRequested;
        private float _newGameConfirmationExpiresAt = -1f;
        private bool _softwareRenderer;
        private int _softwareResolutionStep;
        private float _frameTimeEwmaSeconds = 1f / 30f;
        private float _nextResolutionEvaluationAt = 4f;
        private int _guiScreenWidth;
        private int _guiScreenHeight;
        private float _hudUserScale = 1f;
        private float _guiHudScale = 1f;
        private bool _highContrastHud;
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
            var settingsStore = new VerticalSliceUserSettingsStore(SettingsFilePath);
            _composition = new VerticalSliceRuntimeComposition(
                _simulation,
                shellHost: this,
                settingsStore: settingsStore);
            _shell = _composition.Shell!;
            _shell.UserSettingsApplied += ApplyUserSettings;
            _audio = gameObject.AddComponent<VerticalSliceAudio>();
            _composition.AudioAdapter.AttachSink(_audio);
            CreateVault();
            CreateGemField();
            CreateInteractionStations();
            CreatePlayer();
            CreateDigParticles();
            _shell.LoadPersistedSettings(out _, out string settingsError);
            if (!string.IsNullOrEmpty(settingsError))
            {
                Debug.LogWarning($"Vertical-slice settings load warning: {settingsError}");
            }

            _shell.RefreshSaveStatus();
            _player.InputEnabled = false;
        }

        private void Start()
        {
            UnlockCursor();
        }

        private void OnDestroy()
        {
            if (_shell != null)
            {
                _shell.UserSettingsApplied -= ApplyUserSettings;
            }

            _toolUseBridge?.Dispose();
            _composition?.Dispose();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus
                && _shell != null
                && _shell.IsGameplayActive
                && !IsGameplayOverlayOpen
                && _composition != null
                && _composition.Settings.Current.AutoPauseOnFocusLoss)
            {
                _shell.Pause();
            }
        }

        private void Update()
        {
            if (_player == null || _simulation == null || _composition == null || _shell == null)
            {
                return;
            }

            if (!_shell.IsGameplayActive)
            {
                _shellView.HandleInput(_shell, _softwareRenderer);
                _simulation.SetToolActive(false);
                _digging = false;
                _composition.Tick(Time.unscaledDeltaTime);
                UpdateAdaptiveSoftwareResolution(Time.unscaledDeltaTime);
                return;
            }

            bool overlayWasOpen = IsGameplayOverlayOpen;
            if (_facetsBoard.IsOpen)
            {
                UpdateFacetsBoard();
            }
            else if (_marketView.IsOpen)
            {
                UpdateMarketOverlay();
            }
            else
            {
                HandleCursorInput();
                if (!_shell.IsGameplayActive)
                {
                    _composition.Tick(Time.unscaledDeltaTime);
                    UpdateAdaptiveSoftwareResolution(Time.unscaledDeltaTime);
                    return;
                }
            }

            UpdateDigTarget();
            AdvanceSimulation(Time.deltaTime);
            if (!overlayWasOpen)
            {
                HandleContextActions();
            }

            UpdateDigAudio(Time.deltaTime);
            UpdateHatchVisual();
            _composition.Tick(Time.unscaledDeltaTime);
            UpdateAdaptiveSoftwareResolution(Time.unscaledDeltaTime);
        }

        private void ApplySoftwareResolution()
        {
            (int width, int height) = _softwareResolutionStep switch
            {
                0 => (640, 480),
                _ => (480, 360),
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

            if (_frameTimeEwmaSeconds > 0.24f && _softwareResolutionStep < 1)
            {
                // CPU rasterization cost climbs nonlinearly with pixel count. Degrade one-way instead of
                // oscillating resolution, because every large resolution change hitches input sampling.
                _softwareResolutionStep++;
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
            _vaultGenerator = vault.AddComponent<VaultArchitectureGenerator>();
            _vaultLayout = VerticalSliceVaultLayoutAdapter.ResolveFromGenerator(_vaultGenerator);
            if (!_vaultLayout.ArchitectureValidated)
            {
                Debug.LogWarning("VaultArchitectureGenerator validation report was not valid; falling back to safe anchor coordinates.");
            }

            vault.AddComponent<VaultPresentation>().Build(
                _vaultGenerator,
                new VaultStationLayout(_vaultLayout.FencePosition, _vaultLayout.MarketPosition, _vaultLayout.FacetsPosition),
                _softwareRenderer ? VaultPresentationProfile.Software : VaultPresentationProfile.Hardware);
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

        internal static GemLayerVisual[] CreateGemLayerVisuals(ChamberId chamber)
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
                _playerCamera.clearFlags = CameraClearFlags.SolidColor;
                _playerCamera.backgroundColor = new Color(0.018f, 0.025f, 0.034f);
                _playerCamera.nearClipPlane = 0.08f;
                _playerCamera.farClipPlane = 120f;
                if (_playerCamera.GetComponent<AudioListener>() == null)
                {
                    _playerCamera.gameObject.AddComponent<AudioListener>();
                }
            }

            if (_player.CameraFeel != null)
            {
                _composition.CameraAdapter.AttachSink(new FirstPersonCameraFeelImpulseSink(_player.CameraFeel));
            }

            _toolUseBridge = new VerticalSliceToolUseBridge(
                _composition.Toolbelt,
                () => _shell != null && _shell.IsGameplayActive && Cursor.lockState == CursorLockMode.Locked && !IsGameplayOverlayOpen);
            _toolUseBridge.Bind(_player.ToolHotbar);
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
            Material glassGreen = CreateLitMaterial("SliceGlassGreen", new Color(0.02f, 0.72f, 0.28f), 0.12f, 0.86f, 0.5f);
            Material glassRed = CreateLitMaterial("SliceGlassRed", new Color(0.72f, 0.015f, 0.025f), 0.05f, 0.82f, 0.5f);
            Material velvet = CreateLitMaterial("SliceVelvet", new Color(0.16f, 0.006f, 0.018f), 0.0f, 0.18f);
            Material signBacking = CreateLitMaterial("SliceSignBacking", new Color(0.006f, 0.008f, 0.012f), 0.1f, 0.24f, 0.018f);

            Vector3 fencePosition = _vaultLayout.FencePosition;
            Vector3 marketPosition = _vaultLayout.MarketPosition;
            Vector3 facetsPosition = _vaultLayout.FacetsPosition;

            GameObject fence = CreatePrimitive(PrimitiveType.Cube, "FenceMachineBody", fencePosition + new Vector3(0f, 0.72f, 0f), new Vector3(2.35f, 1.42f, 1.18f), blackMetal, true);
            fence.transform.rotation = Quaternion.Euler(0f, -8f, 0f);
            CreatePrimitive(PrimitiveType.Cube, "FenceMachinePanel", fencePosition + new Vector3(-0.15f, 1.10f, -0.62f), new Vector3(1.22f, 0.42f, 0.055f), glassGreen, false).transform.rotation = Quaternion.Euler(-8f, -8f, 0f);
            GameObject pipe = CreatePrimitive(PrimitiveType.Cylinder, "FenceIntakeTube", fencePosition + new Vector3(0.72f, 1.78f, 0.1f), new Vector3(0.42f, 0.9f, 0.42f), brass, true);
            pipe.transform.rotation = Quaternion.Euler(18f, 0f, 0f);
            Vector3 fenceLabelPosition = fencePosition + new Vector3(0f, 2.25f, 0f);
            Quaternion fenceLabelRotation = Quaternion.Euler(12f, 0f, 0f);
            CreateLabelBacking("FenceLabelBacking", fenceLabelPosition, fenceLabelRotation, new Vector2(3.55f, 0.72f), signBacking);
            CreateWorldLabel("FenceLabel", "FENCE GEMS", fenceLabelPosition, 0.22f, new Color(0.25f, 1f, 0.48f), fenceLabelRotation);
            CreateStationLight("FenceStationLight", fencePosition + new Vector3(0f, 1.9f, -1.5f), new Color(0.18f, 1f, 0.42f), 1.6f, 5.2f);

            CreatePrimitive(PrimitiveType.Cube, "BlackMarketCounter", marketPosition + new Vector3(-0.7f, 0.55f, 0f), new Vector3(1.1f, 1.1f, 4.8f), blackMetal, true);
            for (int row = 0; row < 2; row++)
            {
                for (int column = 0; column < 4; column++)
                {
                    Vector3 slot = marketPosition + new Vector3(-0.92f, 1.35f + row * 0.78f, -1.55f + column * 1.02f);
                    CreatePrimitive(PrimitiveType.Cube, "BlackMarketDisplay", slot, new Vector3(0.12f, 0.52f, 0.75f), brass, false);
                    CreatePrimitive(PrimitiveType.Cube, "BlackMarketGlass", slot + new Vector3(-0.065f, 0f, 0f), new Vector3(0.055f, 0.39f, 0.58f), row == 0 ? glassRed : glassGreen, false);
                }
            }

            Vector3 marketLabelPosition = marketPosition + new Vector3(-1.0f, 2.75f, 0f);
            Quaternion marketLabelRotation = Quaternion.Euler(0f, 90f, 0f);
            CreateLabelBacking("BlackMarketLabelBacking", marketLabelPosition, marketLabelRotation, new Vector2(3.65f, 0.66f), signBacking);
            CreateWorldLabel("BlackMarketLabel", "BLACK MARKET", marketLabelPosition, 0.18f, new Color(1f, 0.16f, 0.22f), marketLabelRotation);
            CreateStationLight("BlackMarketStationLight", marketPosition + new Vector3(-2.5f, 2.0f, 0f), new Color(1f, 0.06f, 0.1f), 2.5f, 6.0f);

            CreatePrimitive(PrimitiveType.Cube, "FacetsTable", facetsPosition + new Vector3(0.85f, 0.48f, 0f), new Vector3(1.15f, 0.96f, 4.3f), velvet, true);
            for (int board = 0; board < 3; board++)
            {
                Vector3 lampPosition = facetsPosition + new Vector3(0.25f, 1.28f, -1.35f + board * 1.35f);
                CreatePrimitive(PrimitiveType.Cube, "FacetsLightboard", lampPosition, new Vector3(0.10f, 0.88f, 1.05f), board == 0 ? glassGreen : blackMetal, false);
            }

            Vector3 facetsLabelPosition = facetsPosition + new Vector3(0.55f, 2.2f, 0f);
            Quaternion facetsLabelRotation = Quaternion.Euler(0f, -90f, 0f);
            CreateLabelBacking("FacetsLabelBacking", facetsLabelPosition, facetsLabelRotation, new Vector2(2.1f, 0.66f), signBacking);
            CreateWorldLabel("FacetsLabel", "FACETS", facetsLabelPosition, 0.19f, new Color(0.25f, 0.85f, 1f), facetsLabelRotation);
            CreateStationLight("FacetsStationLight", facetsPosition + new Vector3(2.1f, 1.9f, 0f), new Color(0.18f, 0.72f, 1f), 2.2f, 5.5f);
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
                _shell.Pause();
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

        private static void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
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
            float pitHalfWidth = _vaultLayout.PitHalfWidth;
            float pitHalfDepth = _vaultLayout.PitHalfDepth;
            float normalizedPit = (hit.x * hit.x) / (pitHalfWidth * pitHalfWidth) + (hit.z * hit.z) / (pitHalfDepth * pitHalfDepth);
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
            ToolDefinition equippedTool = EconomyCatalog.GetTool(_simulation.Economy.EquippedTool);
            bool hasDigTarget = HasGemsAtDigTarget() && !_simulation.Economy.IsBagFull && !_simulation.Vault.IsExcavated(_simulation.CurrentChamber);
            ulong extractedTotal = 0UL;
            ulong holdExtractedTotal = 0UL;
            if (equippedTool.UseMode == ToolUseMode.Click)
            {
                bool clickPressed = _toolUseBridge != null && _toolUseBridge.ConsumeClickBurst();
                _digging = false;
                _simulation.SetToolActive(false);
                if (clickPressed && hasDigTarget)
                {
                    ulong burstExtracted = _simulation.ExtractBurst();
                    extractedTotal += burstExtracted;
                    if (burstExtracted > 0UL)
                    {
                        _composition.NotifyClickExtraction(equippedTool.Power, burstExtracted, _digTarget);
                    }
                }
            }
            else
            {
                bool wantsDig = _toolUseBridge != null && _toolUseBridge.IsHoldActive;
                bool canDig = wantsDig && hasDigTarget;
                _digging = canDig;
                _simulation.SetToolActive(canDig);
            }

            const int maxCatchUpSteps = GameSimulation.FixedTicksPerSecond * 3;
            _simulationAccumulatorSeconds += Mathf.Min(deltaTime, 3f);
            int steps = 0;
            while (_simulationAccumulatorSeconds >= FixedStepSeconds && steps < maxCatchUpSteps)
            {
                _simulationAccumulatorSeconds -= FixedStepSeconds;
                ulong extractedBefore = _simulation.LifetimeExtractedGems;
                _simulation.Tick();
                ulong stepExtracted = _simulation.LifetimeExtractedGems - extractedBefore;
                extractedTotal += stepExtracted;
                holdExtractedTotal += stepExtracted;
                steps++;
            }

            if (steps >= maxCatchUpSteps)
            {
                _simulationAccumulatorSeconds = 0d;
            }

            if (holdExtractedTotal > 0UL)
            {
                _composition.NotifyHoldExtractionVisual(holdExtractedTotal, _digTarget);
            }

            if (extractedTotal > 0UL)
            {
                ApplyVisualExcavation(extractedTotal);
            }

            bool full = _simulation.Economy.IsBagFull;
            if (full && !_wasBagFull)
            {
                _composition.NotifyBagFull(_simulation.Economy.BagCapacity);
            }

            _wasBagFull = full;
        }

        private void ApplyVisualExcavation(ulong extracted)
        {
            if (!_digTargetValid || _gemRenderer == null)
            {
                return;
            }

            float radius = GetDigRadius();
            _gemRenderer.ExcavateExact(_digTarget, radius, extracted);

            if (_digParticles != null)
            {
                _digParticles.transform.position = _digTarget + Vector3.up * 0.14f;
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

            bool interactPressed = WasKeyPressed(Key.E);
            bool bagPurchasePressed = WasKeyPressed(Key.R);
            bool nearFence = IsNear(_vaultLayout.FencePosition, 2.35f);
            bool nearMarket = IsNear(_vaultLayout.MarketPosition + new Vector3(-1.1f, 0f, 0f), 3.4f);
            bool nearHatch = IsNear(_vaultLayout.DescentRopePosition, DescentInteractionRadius);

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
                OpenMarketOverlay();
                return;
            }

            if (bagPurchasePressed)
            {
                TryPurchaseNextBag();
            }
        }

        private bool IsNearFacets()
        {
            return IsNear(_vaultLayout.FacetsPosition + new Vector3(1.1f, 0f, 0f), 3.4f);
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
                _composition.NotifyDenied();
                return;
            }

            ChamberDefinition chamber = GemCatalog.GetChamber(_simulation.CurrentChamber);
            if (!_simulation.IsHatchOpen(_simulation.CurrentChamber))
            {
                ulong remaining = UnfencedGemsInCurrentChamber();
                ShowStatus($"Hatch sealed — fence {VerticalSliceHudPresenter.FormatCount(remaining)} more {chamber.DisplayName} gems.", 3.2f);
                _composition.NotifyDenied();
                return;
            }

            if (!_simulation.TryDescend())
            {
                _composition.NotifyDenied();
                return;
            }

            ChamberDefinition destination = GemCatalog.GetChamber(_simulation.CurrentChamber);
            _toolUseBridge?.ResetUseState();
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
            ShowStatus($"Descended into {destination.DisplayName.ToUpperInvariant()} — {VerticalSliceHudPresenter.FormatCount(destination.TotalGems)} gems below. New FACETS board unlocked.", 5.5f);
            _composition.NotifyDescend(_simulation.CurrentChamber);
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

        private void OpenMarketOverlay()
        {
            _facetsBoard.Close();
            _marketView.Open(_simulation);
            _toolUseBridge?.ResetUseState();
            _simulation.SetToolActive(false);
            _digging = false;
            _player.InputEnabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void CloseMarketOverlay()
        {
            _marketView.Close();
            _player.InputEnabled = true;
            _cursorUnlockRequested = false;
            LockCursor();
        }

        private void UpdateMarketOverlay()
        {
            BlackMarketViewModel model = VerticalSliceMarketPresenter.BuildMarket(_simulation);
            switch (_marketView.ReadInput(model))
            {
                case MarketOverlayCommand.Close:
                    CloseMarketOverlay();
                    break;
                case MarketOverlayCommand.Purchase:
                    TryPurchaseSelectedMarketOffer(model);
                    break;
            }
        }

        private void TryPurchaseSelectedMarketOffer(BlackMarketViewModel model)
        {
            BlackMarketOfferViewModel? selected = _marketView.GetSelectedOffer(model);
            if (selected == null)
            {
                return;
            }

            if (selected.Category == BlackMarketCategory.Tools && selected.ToolId.HasValue)
            {
                PlayableToolId tool = selected.ToolId.Value;
                ToolDefinition definition = EconomyCatalog.GetTool(tool);
                if (_simulation.Economy.OwnsTool(tool))
                {
                    _marketView.ShowFeedback($"{definition.DisplayName} is already owned.", 2.2f);
                    return;
                }

                if (_simulation.CurrentChamber < definition.UnlockChamber)
                {
                    _marketView.ShowFeedback($"{definition.DisplayName} unlocks in {GemCatalog.GetChamber(definition.UnlockChamber).DisplayName}.", 2.8f);
                    _composition.NotifyDenied();
                    return;
                }

                if (!_simulation.Economy.TryPurchaseTool(tool))
                {
                    string reason = selected.State == BlackMarketOfferState.LockedPrerequisite
                        ? selected.StateLabel
                        : $"Need {VerticalSliceHudPresenter.FormatMoney(definition.PriceCents)} for {definition.DisplayName}.";
                    _marketView.ShowFeedback(reason, 2.8f);
                    _composition.NotifyDenied();
                    return;
                }

                _player.ToolHotbar.GrantTool(HotbarIds[(int)tool], true);
                _marketView.ShowFeedback($"{definition.DisplayName} acquired and equipped.", 2.8f);
                ShowStatus($"{definition.DisplayName} acquired.", 2.8f);
                _composition.NotifyPurchase("tool:" + tool, definition.PriceCents);
                SaveGame(false);
                return;
            }

            if (selected.Category == BlackMarketCategory.Bags)
            {
                int targetIndex = selected.CatalogIndex;
                if (targetIndex <= _simulation.Economy.BagIndex)
                {
                    _marketView.ShowFeedback($"{selected.DisplayName} is already owned.", 2.2f);
                    return;
                }

                if (targetIndex != _simulation.Economy.BagIndex + 1)
                {
                    _marketView.ShowFeedback(selected.StateLabel, 2.8f);
                    _composition.NotifyDenied();
                    return;
                }

                BagDefinition nextBag = EconomyCatalog.GetBag(targetIndex);
                if (!_simulation.Economy.TryPurchaseNextBag())
                {
                    _marketView.ShowFeedback($"Need {VerticalSliceHudPresenter.FormatMoney(nextBag.PriceCents)} for {nextBag.DisplayName}.", 2.8f);
                    _composition.NotifyDenied();
                    return;
                }

                _marketView.ShowFeedback($"{nextBag.DisplayName} acquired ({VerticalSliceHudPresenter.FormatCount(_simulation.Economy.BagCapacity)} capacity).", 2.8f);
                ShowStatus($"{nextBag.DisplayName} — {VerticalSliceHudPresenter.FormatCount(_simulation.Economy.BagCapacity)} gems.", 2.8f);
                _composition.NotifyPurchase("bag:" + targetIndex, nextBag.PriceCents);
                SaveGame(false);
            }
        }

        private void OpenFacetsBoard()
        {
            _marketView.Close();
            _facetsBoard.Open();
            _toolUseBridge?.ResetUseState();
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
                        _composition.NotifyFacetCut(facet.Id, facet.CostCarats);
                        SaveGame(false);
                    }
                    else
                    {
                        _composition.NotifyDenied();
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
                _composition.NotifyDenied();
                return;
            }

            SaleReceipt receipt = _simulation.FenceBag();
            ulong fencedGemCount = 0UL;
            foreach (SaleLine line in receipt.Lines)
            {
                fencedGemCount += line.Count;
            }

            ShowStatus($"Fenced {VerticalSliceMarketPresenter.FormatExactMoney(receipt.TotalCents)}", 3.2f);
            _fenceLedgerView.Show(VerticalSliceMarketPresenter.BuildFenceReceipt(
                receipt,
                _simulation.Economy.WalletCents,
                Time.unscaledTime + 7.5f));
            bool hatchOpened = _simulation.CurrentChamber == ChamberId.Hoard
                ? IsHeistComplete()
                : _simulation.IsHatchOpen(_simulation.CurrentChamber);
            _composition.NotifyFenced(receipt, fencedGemCount, hatchOpened, _simulation.CurrentChamber);
            SaveGame(false);
        }

        private void TryPurchaseNextTool()
        {
            int nextIndex = VerticalSliceHudPresenter.FindNextUnownedToolIndex(_simulation);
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
                _composition.NotifyDenied();
                return;
            }

            if (!_simulation.Economy.TryPurchaseTool(tool))
            {
                ShowStatus($"Need {VerticalSliceHudPresenter.FormatMoney(definition.PriceCents)} for {definition.DisplayName}.", 2.8f);
                _composition.NotifyDenied();
                return;
            }

            _player.ToolHotbar.GrantTool(HotbarIds[nextIndex], true);
            ShowStatus($"{definition.DisplayName} acquired.", 2.8f);
            _composition.NotifyPurchase("tool:" + tool, definition.PriceCents);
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
                ShowStatus($"Need {VerticalSliceHudPresenter.FormatMoney(next.PriceCents)} for {next.DisplayName}.", 2.8f);
                _composition.NotifyDenied();
                return;
            }

            ShowStatus($"{next.DisplayName} acquired — capacity {VerticalSliceHudPresenter.FormatCount(_simulation.Economy.BagCapacity)}.", 3f);
            _composition.NotifyPurchase("bag:" + nextIndex, next.PriceCents);
            SaveGame(false);
        }

        private string SaveFilePath => Path.Combine(Application.persistentDataPath, "vertical_slice_save.json");

        private string SettingsFilePath => Path.Combine(Application.persistentDataPath, VerticalSliceUserSettingsStore.DefaultFileName);

        bool IVerticalSliceShellHost.HasValidSave(out VerticalSliceSaveSummary summary)
        {
            return VerticalSliceSaveProbe.TryInspectSaveFile(SaveFilePath, out summary);
        }

        bool IVerticalSliceShellHost.TryContinueSavedHeist(out string errorMessage)
        {
            if (TryLoadGame(true))
            {
                _facetsBoard.Close();
                _marketView.Close();
                _fenceLedgerView.Clear();
                errorMessage = string.Empty;
                return true;
            }

            errorMessage = "Saved heist could not be loaded.";
            return false;
        }

        bool IVerticalSliceShellHost.TryStartNewHeist(out string errorMessage)
        {
            StartNewGame();
            _facetsBoard.Close();
            _marketView.Close();
            _fenceLedgerView.Clear();
            ShowStatus("The vault is open. Fill your pockets.", 4f);
            errorMessage = string.Empty;
            return true;
        }

        bool IVerticalSliceShellHost.TrySaveCurrentHeist(out string errorMessage)
        {
            return TrySaveGame(true, out errorMessage);
        }

        bool IVerticalSliceShellHost.TryQuitApplication(out string errorMessage)
        {
#if UNITY_EDITOR
            errorMessage = "Quit is unavailable inside the Unity editor.";
            return false;
#else
            errorMessage = string.Empty;
            Application.Quit();
            return true;
#endif
        }

        void IVerticalSliceShellHost.OnGameplayPauseChanged(bool paused)
        {
            if (paused)
            {
                _toolUseBridge?.ResetUseState();
                _simulation?.SetToolActive(false);
                _digging = false;
                if (_player != null)
                {
                    _player.InputEnabled = false;
                }

                _cursorUnlockRequested = true;
                UnlockCursor();
                return;
            }

            _cursorUnlockRequested = false;
            if (_player != null)
            {
                _player.InputEnabled = !IsGameplayOverlayOpen;
            }

            if (IsGameplayOverlayOpen)
            {
                UnlockCursor();
            }
            else
            {
                LockCursor();
            }
        }

        private void ApplyUserSettings(VerticalSliceUserSettingsData settings)
        {
            _hudUserScale = settings.HudScale;
            _highContrastHud = settings.HighContrastHud;
            if (_composition != null)
            {
                _composition.CameraAdapter.ReducedMotion = settings.ReducedMotion;
            }

            if (_player != null && _player.LookTuning != null)
            {
                _player.LookTuning.MouseDegreesPerPixel = BaseMouseDegreesPerPixel * settings.MouseSensitivity;
                _player.LookTuning.InvertY = settings.InvertLookY;
                _player.LookTuning.Sanitize();
            }

            QualitySettings.shadows = settings.QualityPreset == VerticalSliceQualityPreset.Low || _softwareRenderer
                ? ShadowQuality.Disable
                : ShadowQuality.All;
        }

        private void SaveGame(bool announce)
        {
            TrySaveGame(announce, out _);
        }

        private bool TrySaveGame(bool announce, out string errorMessage)
        {
            errorMessage = string.Empty;
            try
            {
                string temporaryPath = SaveFilePath + ".tmp";
                long[] visualCellRemaining = _gemRenderer != null && _gemRenderer.DensityField != null
                    ? _gemRenderer.DensityField.CreateRemainingCountSnapshot()
                    : Array.Empty<long>();
                File.WriteAllText(temporaryPath, SaveGameSerializer.CaptureJson(_simulation, CapturePlayerTransform(), visualCellRemaining));
                File.Move(temporaryPath, SaveFilePath, true);
                if (announce)
                {
                    ShowStatus("Heist progress saved.", 2.2f);
                }

                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                Debug.LogWarning($"Vertical-slice save failed: {ex.Message}");
                if (announce)
                {
                    ShowStatus("Save failed — see log.", 2.5f);
                }

                return false;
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
                _simulation = SaveGameSerializer.Restore(saveData, SaveValidationMode.StrictProduction);
                _composition.AttachSimulation(_simulation);
                _toolUseBridge?.ResetUseState();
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
            _simulation = new GameSimulation();
            _composition.AttachSimulation(_simulation);
            _toolUseBridge?.ResetUseState();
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
            if (extracted > 0UL)
            {
                _gemRenderer.ExcavateExact(Vector3.zero, 30f, extracted);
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
                _composition.NotifyHoldDigAudio(power);
                _digSoundCountdown = Mathf.Max(0.085f, 0.17f - power * 0.006f);
            }
        }

        private void ShowStatus(string message, float durationSeconds)
        {
            _composition.HudPresenter.ShowStatus(message, durationSeconds, Time.unscaledTime);
        }

        private void OnGUI()
        {
            EnsureGuiStyles();
            if (_simulation == null || _composition == null || _hudStyle == null || _smallStyle == null || _promptStyle == null || _messageStyle == null || _titleStyle == null)
            {
                return;
            }

            if (_shell != null && !_shell.IsGameplayActive)
            {
                if (Event.current.type == EventType.Repaint)
                {
                    _shellView.Draw(_shell, _softwareRenderer);
                }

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

            if (_marketView.IsOpen)
            {
                if (Event.current.type == EventType.Repaint)
                {
                    BlackMarketViewModel marketModel = VerticalSliceMarketPresenter.BuildMarket(_simulation);
                    _marketView.Draw(marketModel, _highContrastHud);
                }

                return;
            }

            bool nearFence = _player != null && IsNear(_vaultLayout.FencePosition, 2.35f);
            bool nearMarket = _player != null && IsNear(_vaultLayout.MarketPosition + new Vector3(-1.1f, 0f, 0f), 3.4f);
            bool nearFacets = _player != null && IsNearFacets();
            bool nearHatch = _player != null && IsNear(_vaultLayout.DescentRopePosition, DescentInteractionRadius);
            VerticalSliceHudState state = _composition.HudPresenter.BuildState(
                _simulation,
                new VerticalSliceHudContext(nearFence, nearMarket, _digTargetValid, Time.unscaledTime, nearFacets, nearHatch));

            DrawHud(state);
            _fenceLedgerView.Draw(GetUiScale(), _highContrastHud);
            DrawCrosshair(state);
            DrawPrompt(state);
            DrawStatusMessage(state);
            DrawCompletionOverlay();
        }

        private float GetUiScale()
        {
            float baseScale = Mathf.Clamp(Mathf.Min(Screen.width / 1280f, Screen.height / 720f), 0.56f, 1.30f);
            return Mathf.Clamp(baseScale * _hudUserScale, 0.50f, 1.65f);
        }

        private void EnsureGuiStyles()
        {
            if (_hudStyle != null
                && _guiScreenWidth == Screen.width
                && _guiScreenHeight == Screen.height
                && Mathf.Approximately(_guiHudScale, _hudUserScale))
            {
                return;
            }

            _guiScreenWidth = Screen.width;
            _guiScreenHeight = Screen.height;
            _guiHudScale = _hudUserScale;
            float scale = GetUiScale();
            _hudStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(11, Mathf.RoundToInt(15f * scale)),
                normal = { textColor = new Color(0.94f, 0.97f, 1f) },
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Overflow
            };
            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(10, Mathf.RoundToInt(12f * scale)),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.84f, 0.90f, 0.94f) },
                fontStyle = FontStyle.Bold
            };
            _promptStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(12, Mathf.RoundToInt(16f * scale)),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.46f, 1f, 0.68f) },
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            _messageStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(12, Mathf.RoundToInt(17f * scale)),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 0.86f, 0.30f) },
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(11, Mathf.RoundToInt(14f * scale)),
                normal = { textColor = new Color(0.95f, 0.78f, 0.36f) },
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Overflow
            };
        }

        private void DrawHud(VerticalSliceHudState state)
        {
            float scale = GetUiScale();
            float pad = 10f * scale;
            float x = 14f * scale;
            float y = 12f * scale;
            float width = Mathf.Min(Screen.width * 0.56f, 430f * scale);
            float headerHeight = 22f * scale;
            float lineHeight = 20f * scale;
            float panelHeight = headerHeight + lineHeight * 5f + pad * 1.4f;
            Color hudPanelColor = _highContrastHud
                ? new Color(0f, 0f, 0f, 0.95f)
                : new Color(0.015f, 0.025f, 0.036f, 0.84f);
            DrawPanel(new Rect(x - pad * 0.6f, y - pad * 0.5f, width + pad * 1.2f, panelHeight), hudPanelColor);
            GUI.Label(new Rect(x, y, width, headerHeight), state.HeaderText, _titleStyle);
            y += headerHeight + 2f * scale;
            GUI.Label(new Rect(x, y, width, lineHeight), state.WalletText, _hudStyle);
            y += lineHeight;
            GUI.Label(new Rect(x, y, width * 0.65f, lineHeight), state.BagText, _hudStyle);
            float barWidth = Mathf.Clamp(width * 0.30f, 68f * scale, 120f * scale);
            DrawBar(new Rect(x + width - barWidth, y + lineHeight * 0.30f, barWidth, Mathf.Max(5f, 7f * scale)), state.BagFillRatio, new Color(0.16f, 0.76f, 1f));
            y += lineHeight;
            GUI.Label(new Rect(x, y, width, lineHeight), state.VaultText, _hudStyle);
            y += lineHeight;
            GUI.Label(new Rect(x, y, width, lineHeight), state.CaratsText, _hudStyle);
            y += lineHeight;
            GUI.Label(new Rect(x, y, width, lineHeight), state.ToolText, _hudStyle);

            // Top-right compact controls pill — clear of hands, red carpet, and bottom-right watermark.
            float maxHintWidth = Screen.width - (x + width + pad * 2.2f);
            if (maxHintWidth >= 140f)
            {
                string hintText = maxHintWidth >= 290f * scale ? state.ControlsHintText : "ESC Menu · E Use · F5 Save";
                float hintWidth = Mathf.Min(maxHintWidth, 350f * scale);
                float hintHeight = 26f * scale;
                Rect hintRect = new Rect(Screen.width - hintWidth - 12f * scale, 10f * scale, hintWidth, hintHeight);
                Color hintBg = _highContrastHud
                    ? new Color(0f, 0f, 0f, 0.94f)
                    : new Color(0.015f, 0.025f, 0.036f, 0.80f);
                DrawPanel(hintRect, hintBg);
                GUI.Label(hintRect, hintText, _smallStyle);
            }
        }

        private void DrawCrosshair(VerticalSliceHudState state)
        {
            float centerX = Screen.width * 0.5f;
            float centerY = Screen.height * 0.5f;
            Color color = state.CrosshairTargetValid ? new Color(0.35f, 1f, 0.58f, 0.95f) : new Color(1f, 1f, 1f, 0.72f);
            DrawSolid(new Rect(centerX - 9f, centerY - 1f, 18f, 2f), color);
            DrawSolid(new Rect(centerX - 1f, centerY - 9f, 2f, 18f), color);
        }

        private void DrawPrompt(VerticalSliceHudState state)
        {
            string prompt = state.PromptText;
            float scale = GetUiScale();
            float width = Mathf.Min(Screen.width * 0.72f, 580f * scale);
            float height = (prompt.IndexOf('\n') >= 0 ? 56f : 34f) * scale;
            // Positioned below the crosshair and well above the player gloves, red floor trim, and watermark.
            Rect rect = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.62f, width, height);
            Color promptPanelColor = _highContrastHud
                ? new Color(0f, 0f, 0f, 0.94f)
                : new Color(0.010f, 0.018f, 0.026f, 0.84f);
            DrawPanel(rect, promptPanelColor);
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
                $"{VerticalSliceHudPresenter.FormatCount(_simulation.LifetimeExtractedGems)} gems stolen  ·  {VerticalSliceHudPresenter.FormatMoney(_simulation.Economy.LifetimeFencedCents)} fenced  ·  {_simulation.Facets.CutCount}/{FacetCatalog.TotalFacetCount} facets cut  ·  {elapsedHours:00}:{elapsedMinutes:00}:{elapsedRemainderSeconds:00}",
                _promptStyle);
            GUI.Label(
                new Rect(rect.x + 40f * scale, rect.y + 140f * scale, rect.width - 80f * scale, 30f * scale),
                "F10 twice starts a new heist",
                _smallStyle);
        }

        private void DrawStatusMessage(VerticalSliceHudState state)
        {
            if (!state.HasActiveStatus)
            {
                return;
            }

            float scale = GetUiScale();
            float width = Mathf.Min(Screen.width - 100f * scale, 760f * scale);
            float height = 42f * scale;
            Rect rect = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.15f, width, height);
            DrawPanel(rect, new Color(0.04f, 0.018f, 0.002f, 0.72f));
            GUI.Label(rect, state.StatusMessage, _messageStyle);
        }

        internal static void DrawPanel(Rect rect, Color color)
        {
            DrawSolid(rect, color);
            DrawSolid(new Rect(rect.x, rect.y, rect.width, 1f), new Color(1f, 0.72f, 0.18f, 0.32f));
        }

        private static void DrawBar(Rect rect, float fill, Color color)
        {
            DrawSolid(rect, new Color(0.42f, 0.58f, 0.70f, 0.80f));
            Rect inner = new Rect(rect.x + 1f, rect.y + 1f, Mathf.Max(0f, rect.width - 2f), Mathf.Max(1f, rect.height - 2f));
            DrawSolid(inner, new Color(0.08f, 0.13f, 0.19f, 0.96f));
            DrawSolid(new Rect(inner.x, inner.y, inner.width * Mathf.Clamp01(fill), inner.height), color);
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
    }
}
