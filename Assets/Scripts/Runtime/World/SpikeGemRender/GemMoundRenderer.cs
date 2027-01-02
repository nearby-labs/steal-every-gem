using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.World.SpikeGemRender
{
    /// <summary>Draws <see cref="GemMoundSurface"/> as one renderer with one material and one texture fetch.</summary>
    internal sealed class GemMoundRenderer : IDisposable
    {
        public const string ShaderName = "StealEveryGem/ProceduralGemMound";

        private readonly GemDensityField _field;
        private readonly GemMoundSurface _surface;
        private readonly GameObject _root;
        private readonly MeshRenderer _renderer;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly Texture2D _crustTexture;
        private long _builtRemaining;

        private GemMoundRenderer(Transform parent, GemDensityField field, IReadOnlyList<GemLayerVisual> layers, GemMoundSettings settings, Shader shader)
        {
            _field = field;
            _surface = new GemMoundSurface(field, layers, settings);
            _crustTexture = new Texture2D(GemCrustTextureBaker.Size, GemCrustTextureBaker.Size, TextureFormat.RGBA32, true, true)
            {
                name = "GemCrust_Procedural",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
            _crustTexture.SetPixels32(GemCrustTextureBaker.Bake(field.Settings.Seed));
            _crustTexture.Apply(true, true);
            _material = new Material(shader)
            {
                name = "GemMound_Runtime",
                hideFlags = HideFlags.HideAndDontSave
            };
            _material.SetTexture("_CrustMap", _crustTexture);

            _mesh = new Mesh
            {
                name = "GemMound_Procedural",
                hideFlags = HideFlags.HideAndDontSave
            };
            _mesh.MarkDynamic();
            Upload();
            _mesh.SetTriangles(_surface.Triangles, 0);
            _mesh.RecalculateBounds();

            _root = new GameObject("GemMound");
            _root.transform.SetParent(parent, false);
            _root.transform.position = Vector3.zero;
            _root.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = _root.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _builtRemaining = field.RemainingCount;
            _renderer.enabled = _builtRemaining > 0L;
        }

        public GemMoundSurface Surface => _surface;

        public bool Visible
        {
            set => _renderer.enabled = value && _field.RemainingCount > 0L;
        }

        public static GemMoundRenderer TryCreate(Transform parent, GemDensityField field, IReadOnlyList<GemLayerVisual> layers, GemMoundSettings settings)
        {
            var shader = settings.Enabled ? Shader.Find(ShaderName) : null;
            return shader != null ? new GemMoundRenderer(parent, field, layers, settings, shader) : null;
        }

        /// <summary>Forces a rebuild even when a restored save holds the same total in different cells.</summary>
        public void Invalidate()
        {
            _builtRemaining = -1L;
        }

        /// <summary>Returns true when the surface moved, in which case seated gems must be replanned.</summary>
        public bool RefreshIfChanged()
        {
            if (_builtRemaining == _field.RemainingCount)
            {
                return false;
            }

            _builtRemaining = _field.RemainingCount;
            _surface.Refresh();
            Upload();
            _mesh.RecalculateBounds();
            return true;
        }

        public void Dispose()
        {
            DestroyObject(_root);
            DestroyObject(_mesh);
            DestroyObject(_material);
            DestroyObject(_crustTexture);
        }

        private void Upload()
        {
            _mesh.SetVertices(_surface.Vertices);
            _mesh.SetNormals(_surface.Normals);
            _mesh.SetColors(_surface.EvenLayers);
            _mesh.SetUVs(0, _surface.OddLayers);
        }

        private static void DestroyObject(UnityEngine.Object value)
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(value);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(value);
            }
        }
    }
}
