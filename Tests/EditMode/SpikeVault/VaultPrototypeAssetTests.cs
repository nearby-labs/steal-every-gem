using NUnit.Framework;
using StealEveryGem.World.SpikeVault;
using UnityEditor;
using UnityEngine;

namespace StealEveryGem.Tests.SpikeVault
{
    public sealed class VaultPrototypeAssetTests
    {
        private const string ArtFolder = "Assets/Art/VaultPrototype";
        private const string DefinitionPath = ArtFolder + "/VaultPrototypeDefinition.asset";
        private const string PrefabPath = ArtFolder + "/VaultArchitectureSpike.prefab";

        [Test]
        public void AuthoredPrototypeDefinitionLoadsAndWiresArtReferences()
        {
            VaultPrototypeDefinition definition = AssetDatabase.LoadAssetAtPath<VaultPrototypeDefinition>(DefinitionPath);

            Assert.That(definition, Is.Not.Null);
            Assert.That(definition.lobbyWidth, Is.GreaterThan(definition.pitSemiWidth * 2f));
            Assert.That(definition.lobbyDepth, Is.GreaterThan(definition.pitSemiDepth * 2f));
            Assert.That(definition.checkerTexture, Is.Not.Null);
            Assert.That(definition.wallTileTexture, Is.Not.Null);
            Assert.That(definition.carpetTexture, Is.Not.Null);
            Assert.That(definition.bannerWeaveTexture, Is.Not.Null);
            Assert.That(definition.lobbyCheckerMaterial, Is.Not.Null);
            Assert.That(definition.wallTileMaterial, Is.Not.Null);
            Assert.That(definition.brassMaterial, Is.Not.Null);
            Assert.That(definition.blackMetalMaterial, Is.Not.Null);
            Assert.That(definition.carpetMaterial, Is.Not.Null);
            Assert.That(definition.carpetAccentMaterial, Is.Not.Null);
            Assert.That(definition.bannerRedMaterial, Is.Not.Null);
            Assert.That(definition.bannerPurpleMaterial, Is.Not.Null);
            Assert.That(definition.bannerGreenMaterial, Is.Not.Null);
            Assert.That(definition.ropeMaterial, Is.Not.Null);
            Assert.That(definition.skylightMaterial, Is.Not.Null);
            Assert.That(definition.hatchMaterial, Is.Not.Null);
            Assert.That(definition.pitFloorMaterial, Is.Not.Null);
        }

        [Test]
        public void ProceduralTextureAssetsLoadWithExpectedDimensions()
        {
            Texture2D checker = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "/T_VaultChecker.png");
            Texture2D wall = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "/T_VaultWallTile.png");
            Texture2D carpet = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "/T_VaultCarpet.png");
            Texture2D banner = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "/T_VaultBannerWeave.png");

            Assert.That(checker, Is.Not.Null);
            Assert.That(wall, Is.Not.Null);
            Assert.That(carpet, Is.Not.Null);
            Assert.That(banner, Is.Not.Null);
            Assert.That(checker.width, Is.EqualTo(256));
            Assert.That(checker.height, Is.EqualTo(256));
            Assert.That(wall.width, Is.EqualTo(256));
            Assert.That(carpet.width, Is.EqualTo(256));
            Assert.That(banner.width, Is.EqualTo(128));
        }

        [Test]
        public void SpikePrefabLoadsWithGeneratorWiredToAuthoredDefinition()
        {
            VaultPrototypeDefinition definition = AssetDatabase.LoadAssetAtPath<VaultPrototypeDefinition>(DefinitionPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

            Assert.That(prefab, Is.Not.Null);
            VaultArchitectureGenerator generator = prefab.GetComponent<VaultArchitectureGenerator>();
            Assert.That(generator, Is.Not.Null);
            Assert.That(generator.Definition, Is.SameAs(definition));
            Assert.That(generator.GenerateOnEnable, Is.True);
            Assert.That(generator.BuildColliders, Is.True);
        }
    }
}
