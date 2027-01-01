#nullable enable

using System;
using System.Collections.Generic;

namespace StealEveryGem.Data
{
    /// <summary>
    /// Immutable container for the catalog trio consumed by gameplay services.
    /// </summary>
    public sealed class GameCatalogSet
    {
        public GameCatalogSet(GemCatalog gems, ToolCatalog tools, VaultComplexDefinition vaultComplex)
        {
            Gems = gems ?? throw new ArgumentNullException(nameof(gems));
            Tools = tools ?? throw new ArgumentNullException(nameof(tools));
            VaultComplex = vaultComplex ?? throw new ArgumentNullException(nameof(vaultComplex));
        }

        public GemCatalog Gems { get; }

        public ToolCatalog Tools { get; }

        public VaultComplexDefinition VaultComplex { get; }

        public static GameCatalogSet CreateDefault()
        {
            return new GameCatalogSet(
                GemCatalog.CreateDefault(),
                ToolCatalog.CreateDefault(),
                VaultComplexDefinition.CreateDefault());
        }

        public bool Validate(List<string> errors)
        {
            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            Gems.Validate(errors);
            Tools.Validate(errors);
            VaultComplex.Validate(errors);

            for (int chamberIndex = 0; chamberIndex < VaultComplex.Chambers.Count; chamberIndex++)
            {
                ChamberDefinition chamber = VaultComplex.Chambers[chamberIndex];
                if (chamber == null)
                {
                    continue;
                }

                for (int layerIndex = 0; layerIndex < chamber.Layers.Count; layerIndex++)
                {
                    ChamberLayerDefinition layer = chamber.Layers[layerIndex];
                    if (layer == null)
                    {
                        continue;
                    }

                    GemDefinition gem;
                    if (!Gems.TryGet(layer.Gem, out gem))
                    {
                        errors.Add($"Chamber {chamber.Id} layer {layerIndex} references missing gem {layer.Gem}.");
                        continue;
                    }

                    if (gem.Chamber != chamber.Id)
                    {
                        errors.Add($"Gem {gem.Id} belongs to {gem.Chamber} but is used in {chamber.Id}.");
                    }

                    if (gem.LayerIndex != layerIndex)
                    {
                        errors.Add($"Gem {gem.Id} layer index {gem.LayerIndex} does not match chamber layer position {layerIndex}.");
                    }
                }
            }

            return errors.Count == 0;
        }
    }
}
