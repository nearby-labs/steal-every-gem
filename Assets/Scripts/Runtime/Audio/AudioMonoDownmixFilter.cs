#nullable enable

using UnityEngine;

namespace StealEveryGem.Audio
{
    /// <summary>
    /// Optional listener filter used for the mono accessibility preference. Attach to the active AudioListener object;
    /// the runtime attempts this automatically and also exposes the component for player-lane camera integration.
    /// </summary>
    public sealed class AudioMonoDownmixFilter : MonoBehaviour
    {
        public bool MonoEnabled;

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (!MonoEnabled || channels < 2 || data == null || data.Length == 0)
            {
                return;
            }

            int frames = data.Length / channels;
            for (int frame = 0; frame < frames; frame++)
            {
                int offset = frame * channels;
                float sum = 0.0f;
                for (int channel = 0; channel < channels; channel++)
                {
                    sum += data[offset + channel];
                }

                float mono = sum / channels;
                for (int channel = 0; channel < channels; channel++)
                {
                    data[offset + channel] = mono;
                }
            }
        }
    }
}
