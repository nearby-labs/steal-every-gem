using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.World.SpikeVault
{
    /// <summary>
    /// Dresses the generated vault with collider-free architectural detail, station silhouettes, mood lighting and
    /// bounded sparkle motes. Geometry is merged into one mesh per surface and no extra lights are created.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VaultPresentation : MonoBehaviour
    {
        private const string PendantNamePrefix = "WarmPendant";

        private readonly List<UnityEngine.Object> ownedResources = new List<UnityEngine.Object>();
        private GameObject dressingRoot;

        public void Build(VaultArchitectureGenerator vault, VaultStationLayout stations, VaultPresentationProfile profile)
        {
            if (vault == null)
            {
                throw new ArgumentNullException(nameof(vault));
            }

            Clear();
            VaultPrototypeDefinition definition = vault.ActiveDefinition;
            dressingRoot = new GameObject("VaultPresentation");
            dressingRoot.transform.SetParent(transform, false);

            CreateDressing(VaultDressingGeometry.Build(definition, stations), profile);
            CreateSparkleMotes(definition, profile);
            ApplyLighting(vault, profile);
        }

        private void OnDestroy()
        {
            Clear();
        }

        private void CreateDressing(VaultDressingGeometry geometry, VaultPresentationProfile profile)
        {
            foreach (VaultSurface surface in geometry.Surfaces)
            {
                Mesh mesh = geometry.GetBuilder(surface).BuildMesh("VaultDressing_" + surface);
                mesh.hideFlags = HideFlags.HideAndDontSave;
                Material material = VaultSurfacePalette.CreateMaterial(surface);
                ownedResources.Add(mesh);
                ownedResources.Add(material);

                var surfaceObject = new GameObject("Dressing_" + surface);
                surfaceObject.transform.SetParent(dressingRoot.transform, false);
                surfaceObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer meshRenderer = surfaceObject.AddComponent<MeshRenderer>();
                meshRenderer.sharedMaterial = material;
                meshRenderer.shadowCastingMode = profile.CastShadows && VaultSurfacePalette.CastsShadow(surface)
                    ? ShadowCastingMode.On
                    : ShadowCastingMode.Off;
            }
        }

        private void CreateSparkleMotes(VaultPrototypeDefinition definition, VaultPresentationProfile profile)
        {
            Shader shader = Shader.Find("StealEveryGem/ProceduralParticleUnlit");
            if (shader == null)
            {
                return;
            }

            var motes = new GameObject("GemSparkleMotes");
            motes.transform.SetParent(dressingRoot.transform, false);
            motes.transform.localPosition = new Vector3(0f, 0.75f, 0f);
            ParticleSystem particles = motes.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = particles.main;
            main.loop = true;
            main.maxParticles = profile.MaxSparkleMotes;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.085f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.82f, 1f), new Color(1f, 0.78f, 0.95f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = profile.MaxSparkleMotes / 3.2f;

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(definition.pitSemiWidth * 1.4f, 1.1f, definition.pitSemiDepth * 1.4f);

            ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = new ParticleSystem.MinMaxCurve(0.09f);

            ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(
                1f,
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f)));

            var material = new Material(shader)
            {
                name = "GemSparkleMotes_Runtime",
                hideFlags = HideFlags.HideAndDontSave
            };
            ownedResources.Add(material);
            ParticleSystemRenderer particleRenderer = motes.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = material;
            particleRenderer.minParticleSize = 0.005f;
            particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
            particleRenderer.receiveShadows = false;
        }

        private static void ApplyLighting(VaultArchitectureGenerator vault, VaultPresentationProfile profile)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Scale(new Color(0.56f, 0.60f, 0.72f), profile.AmbientScale);
            RenderSettings.ambientEquatorColor = Scale(new Color(0.54f, 0.48f, 0.55f), profile.AmbientScale);
            RenderSettings.ambientGroundColor = Scale(new Color(0.50f, 0.41f, 0.38f), profile.AmbientScale);

            foreach (Light localLight in vault.GetComponentsInChildren<Light>(true))
            {
                if (localLight.name.StartsWith(PendantNamePrefix, StringComparison.Ordinal))
                {
                    localLight.enabled = profile.PendantLights;
                }
            }

            foreach (Light sceneLight in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (sceneLight.type != LightType.Directional)
                {
                    continue;
                }

                // Near-vertical, so it reads as skylight and the ceiling beams throw short, legible shadows.
                sceneLight.transform.rotation = Quaternion.Euler(68f, -24f, 0f);
                sceneLight.useColorTemperature = false;
                sceneLight.color = new Color(0.80f, 0.88f, 1f);
                sceneLight.intensity = 0.95f;
                sceneLight.shadows = profile.CastShadows ? LightShadows.Soft : LightShadows.None;
                sceneLight.shadowStrength = 0.72f;
            }
        }

        private static Color Scale(Color color, float scale)
        {
            return new Color(color.r * scale, color.g * scale, color.b * scale, 1f);
        }

        private void Clear()
        {
            DestroyOwned(dressingRoot);
            dressingRoot = null;
            foreach (UnityEngine.Object resource in ownedResources)
            {
                DestroyOwned(resource);
            }

            ownedResources.Clear();
        }

        private static void DestroyOwned(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }
    }
}
