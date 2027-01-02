#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.VFX
{
    public sealed class VaultArchitectureInstance : IDisposable
    {
        internal VaultArchitectureInstance(GameObject root, VaultArchitectureSpec spec, VaultArchitectureMeshSet meshes, VaultArchitectureStats stats)
        {
            Root = root;
            Spec = spec;
            Meshes = meshes;
            Stats = stats;
        }

        public GameObject Root { get; private set; }
        public VaultArchitectureSpec Spec { get; }
        public VaultArchitectureMeshSet Meshes { get; }
        public VaultArchitectureStats Stats { get; }

        public void Dispose()
        {
            if (Root != null)
            {
                DestroyObject(Root);
                Root = null!;
            }

            Meshes.Dispose();
        }

        internal static void DestroyObject(UnityEngine.Object target)
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(target);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }
    }

    /// <summary>Runtime procedural vault architecture service. It generates six bounded static meshes per chamber.</summary>
    public sealed class VaultArchitectureGenerator : IVaultArchitecturePresentation, IDisposable
    {
        private readonly VaultArchitectureMaterialSet _materials;
        private readonly List<VaultArchitectureInstance> _instances = new List<VaultArchitectureInstance>();
        private bool _disposed;

        public VaultArchitectureGenerator()
            : this(VaultArtMaterialFactory.CreateArchitectureMaterials())
        {
        }

        public VaultArchitectureGenerator(VaultArchitectureMaterialSet materials)
        {
            _materials = materials ?? throw new ArgumentNullException(nameof(materials));
        }

        public IReadOnlyList<VaultArchitectureInstance> Instances => _instances;

        public VaultArchitectureInstance Generate(VaultArchitectureSpec spec, Transform? parent = null)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(VaultArchitectureGenerator));
            }

            if (!spec.Validate())
            {
                throw new ArgumentException("Vault architecture specification is invalid.", nameof(spec));
            }

            for (int i = _instances.Count - 1; i >= 0; i--)
            {
                if (_instances[i].Spec.Chamber == spec.Chamber)
                {
                    _instances[i].Dispose();
                    _instances.RemoveAt(i);
                }
            }

            VaultArchitectureMeshSet meshes = VaultArchitectureMeshBuilder.BuildAll(spec);
            var root = new GameObject($"VaultArchitecture_{spec.Chamber}");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }

            root.transform.position = spec.Center;
            root.transform.rotation = Quaternion.identity;

            AddMeshChild(root.transform, "StoneFloor", meshes.StoneFloor, _materials.Stone, true);
            AddMeshChild(root.transform, "EnamelWall", meshes.EnamelWall, _materials.Enamel, true);
            AddMeshChild(root.transform, "BrassDetails", meshes.BrassDetails, _materials.Brass, false);
            AddMeshChild(root.transform, "BlackMetal", meshes.BlackMetal, _materials.BlackMetal, false);
            AddMeshChild(root.transform, "Carpet", meshes.Carpet, _materials.Carpet, false);
            AddMeshChild(root.transform, "LampGlass", meshes.LampGlass, _materials.LampGlass, false);

            var instance = new VaultArchitectureInstance(root, spec, meshes, meshes.GetStats());
            _instances.Add(instance);
            return instance;
        }

        public void Clear()
        {
            for (int i = _instances.Count - 1; i >= 0; i--)
            {
                _instances[i].Dispose();
            }

            _instances.Clear();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            Clear();
            _materials.Dispose();
            _disposed = true;
        }

        private static void AddMeshChild(Transform parent, string name, Mesh mesh, Material material, bool addCollider)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            var filter = child.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            if (addCollider)
            {
                var collider = child.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                collider.convex = false;
            }
        }
    }
}
