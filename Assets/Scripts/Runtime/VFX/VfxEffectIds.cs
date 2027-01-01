#nullable enable

using System;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Stable presentation effect identifiers. Simulation lanes may request these through VisualEffectRequestedEvent;
    /// the VFX lane owns their interpretation and may version visuals without changing gameplay contracts.
    /// </summary>
    public static class VfxEffectIds
    {
        public const string GenericBurst = "vfx.generic.burst";
        public const string ScoopBurst = "vfx.scoop.burst";
        public const string VacuumBurst = "vfx.vacuum.burst";
        public const string Sparkle = "vfx.sparkle";
        public const string GemClatter = "vfx.gem.clatter";
        public const string ExcavationCrater = "vfx.excavation.crater";
        public const string ExcavationDust = "vfx.excavation.dust";
        public const string LayerTransition = "vfx.layer.transition";
        public const string HatchReveal = "vfx.hatch.reveal";
        public const string SalePour = "vfx.sale.pour";
        public const string MachineSparks = "vfx.machine.sparks";
        public const string MachineSteam = "vfx.machine.steam";
        public const string RareGemReveal = "vfx.rare.reveal";
        public const string GeodeCrack = "vfx.geode.crack";
        public const string FacetGlint = "vfx.facet.glint";
        public const string PurchaseFlash = "vfx.purchase.flash";
        public const string ToolSwitchFlash = "vfx.tool.switch";

        public const string CameraShakeSmall = "camera.shake.small";
        public const string CameraShakeMedium = "camera.shake.medium";
        public const string CameraShakeLarge = "camera.shake.large";
        public const string CameraHitStop = "camera.hitstop";
        public const string CameraFovPunch = "camera.fov.punch";
        public const string CameraFovSurge = "camera.fov.surge";
        public const string CameraLayerThump = "camera.layer.thump";
        public const string CameraHatchSlam = "camera.hatch.slam";
        public const string CameraBagFull = "camera.bag.full";
        public const string CameraSaleKick = "camera.sale.kick";

        public static readonly string[] AllEffectIds =
        {
            GenericBurst,
            ScoopBurst,
            VacuumBurst,
            Sparkle,
            GemClatter,
            ExcavationCrater,
            ExcavationDust,
            LayerTransition,
            HatchReveal,
            SalePour,
            MachineSparks,
            MachineSteam,
            RareGemReveal,
            GeodeCrack,
            FacetGlint,
            PurchaseFlash,
            ToolSwitchFlash
        };

        public static readonly string[] AllCameraImpulseIds =
        {
            CameraShakeSmall,
            CameraShakeMedium,
            CameraShakeLarge,
            CameraHitStop,
            CameraFovPunch,
            CameraFovSurge,
            CameraLayerThump,
            CameraHatchSlam,
            CameraBagFull,
            CameraSaleKick
        };

        public static int StableTextHash32(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }

            unchecked
            {
                uint hash = 2166136261U;
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= 16777619U;
                }

                return (int)(hash & 0x7FFFFFFFU);
            }
        }

        public static bool IsKnownEffectId(string effectId)
        {
            for (int i = 0; i < AllEffectIds.Length; i++)
            {
                if (string.Equals(AllEffectIds[i], effectId, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsKnownCameraImpulseId(string impulseId)
        {
            for (int i = 0; i < AllCameraImpulseIds.Length; i++)
            {
                if (string.Equals(AllCameraImpulseIds[i], impulseId, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
