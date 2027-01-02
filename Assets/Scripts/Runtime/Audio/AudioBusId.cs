#nullable enable

using System;

namespace StealEveryGem.Audio
{
    public enum AudioBusId
    {
        Master = 0,
        Music = 1,
        MusicPulse = 2,
        MusicPluck = 3,
        MusicGroove = 4,
        MusicMachinery = 5,
        MusicSparkle = 6,
        MusicFinale = 7,
        Ambience = 8,
        AmbienceBeds = 9,
        AmbienceOneShots = 10,
        Gameplay = 11,
        Gems = 12,
        ToolsPlayer = 13,
        ToolsCoop = 14,
        Machines = 15,
        Drones = 16,
        Movement = 17,
        Ui = 18,
        Stingers = 19,
        AccessibilityCues = 20
    }

    public static class AudioBusHierarchy
    {
        public const int BusCount = (int)AudioBusId.AccessibilityCues + 1;

        public static AudioBusId GetParent(AudioBusId bus)
        {
            switch (bus)
            {
                case AudioBusId.Music:
                case AudioBusId.Ambience:
                case AudioBusId.Gameplay:
                case AudioBusId.Ui:
                case AudioBusId.Stingers:
                case AudioBusId.AccessibilityCues:
                    return AudioBusId.Master;
                case AudioBusId.MusicPulse:
                case AudioBusId.MusicPluck:
                case AudioBusId.MusicGroove:
                case AudioBusId.MusicMachinery:
                case AudioBusId.MusicSparkle:
                case AudioBusId.MusicFinale:
                    return AudioBusId.Music;
                case AudioBusId.AmbienceBeds:
                case AudioBusId.AmbienceOneShots:
                    return AudioBusId.Ambience;
                case AudioBusId.Gems:
                case AudioBusId.ToolsPlayer:
                case AudioBusId.ToolsCoop:
                case AudioBusId.Machines:
                case AudioBusId.Drones:
                case AudioBusId.Movement:
                    return AudioBusId.Gameplay;
                case AudioBusId.Master:
                default:
                    return AudioBusId.Master;
            }
        }

        public static string GetMixerPath(AudioBusId bus)
        {
            switch (bus)
            {
                case AudioBusId.Master: return "Master";
                case AudioBusId.Music: return "Master/Music";
                case AudioBusId.MusicPulse: return "Master/Music/Music_Pulse";
                case AudioBusId.MusicPluck: return "Master/Music/Music_Pluck";
                case AudioBusId.MusicGroove: return "Master/Music/Music_Groove";
                case AudioBusId.MusicMachinery: return "Master/Music/Music_Machinery";
                case AudioBusId.MusicSparkle: return "Master/Music/Music_Sparkle";
                case AudioBusId.MusicFinale: return "Master/Music/Music_Finale";
                case AudioBusId.Ambience: return "Master/Ambience";
                case AudioBusId.AmbienceBeds: return "Master/Ambience/Amb_Beds";
                case AudioBusId.AmbienceOneShots: return "Master/Ambience/Amb_OneShots";
                case AudioBusId.Gameplay: return "Master/Gameplay";
                case AudioBusId.Gems: return "Master/Gameplay/Gems";
                case AudioBusId.ToolsPlayer: return "Master/Gameplay/Tools_Player";
                case AudioBusId.ToolsCoop: return "Master/Gameplay/Tools_Coop";
                case AudioBusId.Machines: return "Master/Gameplay/Machines";
                case AudioBusId.Drones: return "Master/Gameplay/Drones";
                case AudioBusId.Movement: return "Master/Gameplay/Movement";
                case AudioBusId.Ui: return "Master/UI";
                case AudioBusId.Stingers: return "Master/Stingers";
                case AudioBusId.AccessibilityCues: return "Master/AccessibilityCues";
                default: throw new ArgumentOutOfRangeException(nameof(bus), bus, "Unknown audio bus.");
            }
        }

        public static string GetMixerGroupName(AudioBusId bus)
        {
            string path = GetMixerPath(bus);
            int slash = path.LastIndexOf('/');
            return slash >= 0 ? path.Substring(slash + 1) : path;
        }
    }

    /// <summary>
    /// Allocation-free gain matrix used as a runtime fallback and as a dynamic-mix layer on top of the mixer asset.
    /// Gains cascade through the same hierarchy exposed by the mixer.
    /// </summary>
    public sealed class AudioBusMatrix
    {
        private readonly float[] _userGains = new float[AudioBusHierarchy.BusCount];
        private readonly float[] _dynamicGains = new float[AudioBusHierarchy.BusCount];
        private readonly float[] _trimGains = new float[AudioBusHierarchy.BusCount];

        public AudioBusMatrix()
        {
            Reset();
        }

        public void Reset()
        {
            for (int i = 0; i < AudioBusHierarchy.BusCount; i++)
            {
                _userGains[i] = 1.0f;
                _dynamicGains[i] = 1.0f;
                _trimGains[i] = 1.0f;
            }
        }

        public void SetUserGain(AudioBusId bus, float linearGain)
        {
            _userGains[(int)bus] = AudioMath.Clamp01(linearGain);
        }

        public void SetDynamicGain(AudioBusId bus, float linearGain)
        {
            // Dynamic gain is usually a duck, but reward stingers intentionally use a small positive trim.
            _dynamicGains[(int)bus] = AudioMath.Clamp(linearGain, 0.0f, 1.25f);
        }

        public void SetTrimGain(AudioBusId bus, float linearGain)
        {
            _trimGains[(int)bus] = AudioMath.Clamp(linearGain, 0.0f, 2.0f);
        }

        public float GetUserGain(AudioBusId bus)
        {
            return _userGains[(int)bus];
        }

        public float GetDynamicGain(AudioBusId bus)
        {
            return _dynamicGains[(int)bus];
        }

        public float GetEffectiveGain(AudioBusId bus)
        {
            return GetEffectiveGain(bus, true, true);
        }

        public float GetEffectiveGain(AudioBusId bus, bool includeUserGain, bool includeDynamicGain)
        {
            float result = 1.0f;
            AudioBusId current = bus;
            for (int guard = 0; guard < 8; guard++)
            {
                int index = (int)current;
                float gain = _trimGains[index];
                if (includeUserGain)
                {
                    gain *= _userGains[index];
                }

                if (includeDynamicGain)
                {
                    gain *= _dynamicGains[index];
                }

                result *= gain;
                AudioBusId parent = AudioBusHierarchy.GetParent(current);
                if (parent == current)
                {
                    break;
                }

                current = parent;
            }

            return result;
        }
    }

    public static class AudioResourcePaths
    {
        public const string MixerResourcePath = "StealEveryGemMixer";
        public const string MixerAssetPath = "Assets/Audio/Resources/StealEveryGemMixer.mixer";
    }

    public static class AudioMixerParameterNames
    {
        public const string MasterVolume = "MasterVolume";
        public const string MusicVolume = "MusicVolume";
        public const string AmbienceVolume = "AmbienceVolume";
        public const string GameplayVolume = "GameplayVolume";
        public const string GemsVolume = "GemsVolume";
        public const string PlayerToolsVolume = "PlayerToolsVolume";
        public const string MachinesVolume = "MachinesVolume";
        public const string DronesVolume = "DronesVolume";
        public const string UiVolume = "UIVolume";
        public const string StingersVolume = "StingersVolume";
        public const string AccessibilityVolume = "AccessibilityVolume";
    }
}
