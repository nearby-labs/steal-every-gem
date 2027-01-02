#nullable enable

using System;

namespace StealEveryGem.Audio
{
    public enum AudioVolumeChannel
    {
        Master = 0,
        Music = 1,
        Ambience = 2,
        Effects = 3,
        Ui = 4,
        Machinery = 5,
        Drones = 6
    }

    /// <summary>Serializable user audio preferences. Gameplay simulation never depends on these values.</summary>
    [Serializable]
    public sealed class AudioSettingsSaveData
    {
        public float MasterVolume = 1.0f;
        public float MusicVolume = 0.78f;
        public float AmbienceVolume = 0.74f;
        public float EffectsVolume = 1.0f;
        public float UiVolume = 0.88f;
        public float MachineryVolume = 0.88f;
        public float DroneVolume = 0.82f;
        public bool MonoDownmix;
        public bool ReducedAudioIntensity;
        public bool CaptionsEnabled = true;
    }

    public readonly struct AudioSettingsSnapshot
    {
        public AudioSettingsSnapshot(
            float masterVolume,
            float musicVolume,
            float ambienceVolume,
            float effectsVolume,
            float uiVolume,
            float machineryVolume,
            float droneVolume,
            bool monoDownmix,
            bool reducedAudioIntensity,
            bool captionsEnabled)
        {
            MasterVolume = AudioMath.Clamp01(masterVolume);
            MusicVolume = AudioMath.Clamp01(musicVolume);
            AmbienceVolume = AudioMath.Clamp01(ambienceVolume);
            EffectsVolume = AudioMath.Clamp01(effectsVolume);
            UiVolume = AudioMath.Clamp01(uiVolume);
            MachineryVolume = AudioMath.Clamp01(machineryVolume);
            DroneVolume = AudioMath.Clamp01(droneVolume);
            MonoDownmix = monoDownmix;
            ReducedAudioIntensity = reducedAudioIntensity;
            CaptionsEnabled = captionsEnabled;
        }

        public float MasterVolume { get; }

        public float MusicVolume { get; }

        public float AmbienceVolume { get; }

        public float EffectsVolume { get; }

        public float UiVolume { get; }

        public float MachineryVolume { get; }

        public float DroneVolume { get; }

        public bool MonoDownmix { get; }

        public bool ReducedAudioIntensity { get; }

        public bool CaptionsEnabled { get; }

        public static AudioSettingsSnapshot Default => new AudioSettingsSnapshot(1.0f, 0.78f, 0.74f, 1.0f, 0.88f, 0.88f, 0.82f, false, false, true);

        public static AudioSettingsSnapshot FromSaveData(AudioSettingsSaveData data)
        {
            if (data == null)
            {
                return Default;
            }

            return new AudioSettingsSnapshot(
                data.MasterVolume,
                data.MusicVolume,
                data.AmbienceVolume,
                data.EffectsVolume,
                data.UiVolume,
                data.MachineryVolume,
                data.DroneVolume,
                data.MonoDownmix,
                data.ReducedAudioIntensity,
                data.CaptionsEnabled);
        }

        public AudioSettingsSaveData ToSaveData()
        {
            return new AudioSettingsSaveData
            {
                MasterVolume = MasterVolume,
                MusicVolume = MusicVolume,
                AmbienceVolume = AmbienceVolume,
                EffectsVolume = EffectsVolume,
                UiVolume = UiVolume,
                MachineryVolume = MachineryVolume,
                DroneVolume = DroneVolume,
                MonoDownmix = MonoDownmix,
                ReducedAudioIntensity = ReducedAudioIntensity,
                CaptionsEnabled = CaptionsEnabled
            };
        }

        public float GetChannelVolume(AudioVolumeChannel channel)
        {
            switch (channel)
            {
                case AudioVolumeChannel.Master: return MasterVolume;
                case AudioVolumeChannel.Music: return MusicVolume;
                case AudioVolumeChannel.Ambience: return AmbienceVolume;
                case AudioVolumeChannel.Effects: return EffectsVolume;
                case AudioVolumeChannel.Ui: return UiVolume;
                case AudioVolumeChannel.Machinery: return MachineryVolume;
                case AudioVolumeChannel.Drones: return DroneVolume;
                default: return 1.0f;
            }
        }
    }
}
