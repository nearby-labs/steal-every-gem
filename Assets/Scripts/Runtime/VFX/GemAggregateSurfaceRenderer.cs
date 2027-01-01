#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>Owns the at-most-one aggregate density mesh renderer per chamber.</summary>
    internal sealed class GemAggregateSurfaceRenderer : IDisposable
    {
        private sealed class ChamberSurface
        {
            public GameObject? Root;
            public MeshRenderer? Renderer;
            public MeshFilter? Filter;
            public Mesh? Mesh;
        }

        private readonly GemCatalog _catalog;
        private readonly GemVisualQualitySettings _settings;
        private readonly Material _material;
        private readonly Dictionary<ChamberId, ChamberSurface> _surfaces = new Dictionary<ChamberId, ChamberSurface>();
        private GameObject? _root;
        private bool _disposed;

        public GemAggregateSurfaceRenderer(GemCatalog catalog, GemVisualQualitySettings settings, Material material)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _material = material ?? throw new ArgumentNullException(nameof(material));
            _root = new GameObject("GemAggregateDensitySurfaces");
        }

        public int SurfaceCount => _surfaces.Count;

        public void Apply(GemDensityVisualBuildResult result)
        {
            if (_disposed || result == null)
            {
                return;
            }

            for (int i = 0; i < result.Chambers.Length; i++)
            {
                GemVisualChamberField field = result.Chambers[i];
                ChamberSurface surface = GetOrCreate(field.Chamber);
                Mesh rebuilt = GemAggregateSurfaceMesher.BuildMesh(field, _catalog, _settings, $"GemDensity_{field.Chamber}");
                rebuilt.hideFlags = HideFlags.HideAndDontSave;
                if (surface.Mesh != null)
                {
                    UnityEngine.Object.DestroyImmediate(surface.Mesh);
                }

                surface.Mesh = rebuilt;
                surface.Filter!.sharedMesh = rebuilt;
                surface.Root!.transform.position = field.Frame.Center;
                surface.Renderer!.enabled = field.RemainingCount > 0L;
            }
        }

        public void Clear()
        {
            foreach (KeyValuePair<ChamberId, ChamberSurface> pair in _surfaces)
            {
                if (pair.Value.Renderer != null)
                {
                    pair.Value.Renderer.enabled = false;
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            foreach (KeyValuePair<ChamberId, ChamberSurface> pair in _surfaces)
            {
                if (pair.Value.Mesh != null)
                {
                    UnityEngine.Object.DestroyImmediate(pair.Value.Mesh);
                }

                if (pair.Value.Root != null)
                {
                    VaultArchitectureInstance.DestroyObject(pair.Value.Root);
                }
            }

            _surfaces.Clear();
            if (_root != null)
            {
                VaultArchitectureInstance.DestroyObject(_root);
                _root = null;
            }

            _disposed = true;
        }

        private ChamberSurface GetOrCreate(ChamberId chamber)
        {
            if (_surfaces.TryGetValue(chamber, out ChamberSurface? surface))
            {
                return surface;
            }

            var root = new GameObject($"GemDensitySurface_{chamber}");
            root.transform.SetParent(_root!.transform, false);
            var filter = root.AddComponent<MeshFilter>();
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            surface = new ChamberSurface
            {
                Root = root,
                Filter = filter,
                Renderer = renderer
            };
            _surfaces.Add(chamber, surface);
            return surface;
        }
    }
}
