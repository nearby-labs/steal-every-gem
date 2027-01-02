#nullable enable

using System;
using StealEveryGem.Core.Random;

namespace StealEveryGem.Audio
{
    public static partial class ProceduralSoundRenderer
    {
        public const float MusicTempoBpm = 96.0f;
        public const int MusicBars = 8;
        public const double MusicBeatSeconds = 60.0 / MusicTempoBpm;
        public const double MusicBarSeconds = MusicBeatSeconds * 4.0;
        public const double MusicLoopSeconds = MusicBars * MusicBarSeconds;

        private static readonly int[] BassRoots = { 38, 38, 41, 36, 38, 43, 45, 36 };
        private static readonly int[] PluckPattern = { 0, 2, 4, 7, 6, 4, 2, 0 };
        private static readonly int[] PluckBarShifts = { 0, 0, -2, -4, 0, 1, 3, -2 };

        private static void RenderMusicStem(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            int chamberIndex = Math.Max(0, recipe.Variant);
            switch (recipe.Subtype)
            {
                case 0:
                    RenderPulseStem(buffer, random, chamberIndex);
                    break;
                case 1:
                    RenderPluckStem(buffer, random, chamberIndex);
                    break;
                case 2:
                    RenderGrooveStem(buffer, random, chamberIndex);
                    break;
                case 3:
                    RenderMachineryStem(buffer, random, chamberIndex);
                    break;
                case 4:
                    RenderSparkleStem(buffer, random, chamberIndex);
                    break;
                case 5:
                    RenderFinaleStem(buffer, random, chamberIndex);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(recipe.Subtype), recipe.Subtype, "Unknown music layer subtype.");
            }
        }

        private static int GetChamberTransposition(int chamberIndex)
        {
            return chamberIndex == 1 ? -2 : chamberIndex >= 2 ? 3 : 0;
        }

        private static void RenderPulseStem(PcmBuffer buffer, XorShift64Random random, int chamberIndex)
        {
            int transposition = GetChamberTransposition(chamberIndex);
            for (int bar = 0; bar < MusicBars; bar++)
            {
                double barStart = bar * MusicBarSeconds;
                int rootMidi = BassRoots[bar] + transposition;
                float root = AudioMath.MidiToFrequency(rootMidi);
                AddBassNote(buffer, barStart, root, MusicBeatSeconds * 1.55, 0.34f, -0.05f);
                AddBassNote(buffer, barStart + MusicBeatSeconds * 2.0, root * 1.498f, MusicBeatSeconds * 1.15, 0.22f, 0.05f);
                if ((bar & 1) == 1)
                {
                    AddBassNote(buffer, barStart + MusicBeatSeconds * 3.5, root * 2.0f, MusicBeatSeconds * 0.42, 0.12f, 0.0f);
                }

                AddKick(buffer, barStart, 0.18f, 0.0f, true, 0.25f);
                if (bar >= 2)
                {
                    AddKick(buffer, barStart + MusicBeatSeconds * 2.0, 0.14f, 0.0f, true, 0.22f);
                }
            }

            AddCircularNoise(buffer, random, 0.012f, 0.08f, 0.2f, 0.0f);
        }

        private static void AddBassNote(PcmBuffer buffer, double start, float frequency, double duration, float amplitude, float pan)
        {
            AddSineTone(buffer, start, frequency, (float)duration, amplitude, 0.018f, Math.Min(0.16f, (float)duration * 0.35f), pan, true);
            AddSineTone(buffer, start, frequency * 2.0f, (float)duration, amplitude * 0.16f, 0.012f, Math.Min(0.12f, (float)duration * 0.28f), pan, true);
        }

        private static void RenderPluckStem(PcmBuffer buffer, XorShift64Random random, int chamberIndex)
        {
            double eighth = MusicBeatSeconds * 0.5;
            int baseMidi = 62 + GetChamberTransposition(chamberIndex);
            for (int bar = 0; bar < MusicBars; bar++)
            {
                for (int step = 0; step < PluckPattern.Length; step++)
                {
                    if (chamberIndex == 0 && (step == 3 || step == 5) && (bar & 1) == 1)
                    {
                        continue;
                    }

                    double start = bar * MusicBarSeconds + step * eighth;
                    int scalePosition = PluckPattern[step] + PluckBarShifts[bar] + (chamberIndex >= 2 ? (bar & 1) : 0);
                    int midi = GetDorianMidi(scalePosition, baseMidi);
                    float pan = ((step % 3) - 1) * 0.11f;
                    float amplitude = step == 0 ? 0.22f : 0.16f;
                    AddFmPluck(buffer, start, AudioMath.MidiToFrequency(midi), 0.58f, amplitude, 0.78f, pan, true);
                }

                if ((bar & 1) == 0)
                {
                    int answerMidi = GetDorianMidi(PluckBarShifts[bar] + 1, baseMidi - 12);
                    AddFmPluck(buffer, bar * MusicBarSeconds + MusicBeatSeconds * 3.5, AudioMath.MidiToFrequency(answerMidi), 0.7f, 0.1f, 0.65f, 0.06f, true);
                }
            }

            for (int i = 0; i < 5; i++)
            {
                double start = random.NextDouble() * MusicLoopSeconds;
                AddModalTick(buffer, random, start, 1568.0f + i * 73.0f, 0.18f, 0.018f, 0.95f, (i - 2.0f) * 0.12f, true);
            }
        }

        private static int GetDorianMidi(int scalePosition, int baseMidi)
        {
            int[] intervals = { 0, 2, 3, 5, 7, 9, 10 };
            int octave = (int)Math.Floor(scalePosition / (double)intervals.Length);
            int index = scalePosition - octave * intervals.Length;
            return baseMidi + octave * 12 + intervals[index];
        }

        private static void RenderGrooveStem(PcmBuffer buffer, XorShift64Random random, int chamberIndex)
        {
            for (int bar = 0; bar < MusicBars; bar++)
            {
                double barStart = bar * MusicBarSeconds;
                AddKick(buffer, barStart, 0.24f, 0.0f, true, 0.4f);
                AddKick(buffer, barStart + MusicBeatSeconds * 2.0, 0.19f, 0.0f, true, 0.38f);
                if ((bar & 2) == 2 || chamberIndex >= 2)
                {
                    AddKick(buffer, barStart + MusicBeatSeconds * 3.5, chamberIndex >= 2 ? 0.13f : 0.11f, 0.0f, true, 0.35f);
                }

                for (int eighth = 0; eighth < 8; eighth++)
                {
                    double start = barStart + eighth * MusicBeatSeconds * 0.5;
                    float amplitude = (eighth & 1) == 0 ? 0.045f : 0.07f;
                    float pan = ((eighth % 4) - 1.5f) * 0.06f;
                    AddNoiseBurst(buffer, random, start, 0.025f + (eighth & 1) * 0.015f, amplitude, 0.88f, pan, true, 0.15f);
                }

                AddNoiseBurst(buffer, random, barStart + MusicBeatSeconds, 0.055f, 0.11f, 0.64f, -0.08f, true, 0.35f);
                AddNoiseBurst(buffer, random, barStart + MusicBeatSeconds * 3.0, 0.07f, 0.12f, 0.66f, 0.08f, true, 0.35f);
            }
        }

        private static void RenderMachineryStem(PcmBuffer buffer, XorShift64Random random, int chamberIndex)
        {
            AddCircularNoise(buffer, random, 0.035f + chamberIndex * 0.008f, 0.16f, 0.28f, 0.0f);
            int transposition = GetChamberTransposition(chamberIndex);
            for (int bar = 0; bar < MusicBars; bar++)
            {
                double barStart = bar * MusicBarSeconds;
                int rootMidi = BassRoots[bar] - 12 + transposition;
                AddSineTone(buffer, barStart, AudioMath.MidiToFrequency(rootMidi), (float)MusicBarSeconds, 0.065f, 0.22f, 0.18f, 0.0f, true);
                AddMetallicHit(buffer, random, barStart + MusicBeatSeconds * 0.75, 210.0f + bar * 9.0f, 0.055f, 0.45f, -0.16f, true);
                AddMetallicHit(buffer, random, barStart + MusicBeatSeconds * 2.5, 170.0f + bar * 7.0f, 0.065f, 0.42f, 0.16f, true);
                if ((bar & 1) == 1 || chamberIndex >= 1)
                {
                    AddNoiseBurst(buffer, random, barStart + MusicBeatSeconds * 3.25, 0.09f, 0.055f, 0.34f, 0.0f, true, 0.8f);
                }
            }
        }

        private static void RenderSparkleStem(PcmBuffer buffer, XorShift64Random random, int chamberIndex)
        {
            double sixteenth = MusicBeatSeconds * 0.25;
            int transposition = GetChamberTransposition(chamberIndex);
            for (int bar = 0; bar < MusicBars; bar++)
            {
                int rootMidi = BassRoots[bar] + 24 + transposition;
                AddSineTone(buffer, bar * MusicBarSeconds, AudioMath.MidiToFrequency(rootMidi), (float)MusicBarSeconds, 0.045f, 0.5f, 0.4f, -0.12f, true, -5.0f);
                AddSineTone(buffer, bar * MusicBarSeconds, AudioMath.MidiToFrequency(rootMidi + 7), (float)MusicBarSeconds, 0.032f, 0.5f, 0.4f, 0.12f, true, 4.0f);

                int stepIncrement = chamberIndex >= 2 ? 1 : 2;
                for (int step = 0; step < 16; step += stepIncrement)
                {
                    if (stepIncrement == 1 && (step + bar) % 5 == 4)
                    {
                        continue;
                    }

                    int patternIndex = (step / 2 + bar) % PluckPattern.Length;
                    int scalePosition = PluckPattern[patternIndex] + PluckBarShifts[bar] + 7;
                    int midi = GetDorianMidi(scalePosition, 62);
                    double start = bar * MusicBarSeconds + step * sixteenth;
                    float pan = ((step % 8) - 3.5f) * 0.055f;
                    AddFmPluck(buffer, start, AudioMath.MidiToFrequency(midi), 0.32f, 0.055f, 0.9f, pan, true);
                }
            }
        }

        private static void RenderFinaleStem(PcmBuffer buffer, XorShift64Random random, int chamberIndex)
        {
            int transposition = GetChamberTransposition(chamberIndex);
            for (int bar = 0; bar < MusicBars; bar++)
            {
                double barStart = bar * MusicBarSeconds;
                int rootMidi = BassRoots[bar] + 12 + transposition;
                int[] chordOffsets = bar >= 6 ? new[] { 0, 7, 12, 16 } : new[] { 0, 7, 12 };
                for (int i = 0; i < chordOffsets.Length; i++)
                {
                    float frequency = AudioMath.MidiToFrequency(rootMidi + chordOffsets[i]);
                    float pan = (i - (chordOffsets.Length - 1) * 0.5f) * 0.11f;
                    AddSineTone(buffer, barStart, frequency, (float)(MusicBarSeconds * 0.92), 0.05f, 0.18f, 0.35f, pan, true, (i - 1) * 3.0f);
                }

                if (bar >= 4)
                {
                    int arpeggioMidi = GetDorianMidi(bar + 4, 74);
                    AddFmPluck(buffer, barStart + MusicBeatSeconds * 3.0, AudioMath.MidiToFrequency(arpeggioMidi), 0.48f, 0.12f, 0.9f, 0.05f, true);
                    AddFmPluck(buffer, barStart + MusicBeatSeconds * 3.5, AudioMath.MidiToFrequency(arpeggioMidi + 7), 0.5f, 0.1f, 0.9f, -0.05f, true);
                }
            }

            AddNoiseBurst(buffer, random, MusicLoopSeconds - 0.35, 0.35f, 0.035f, 0.85f, 0.0f, true, 0.2f);
        }
    }
}
