#nullable enable

using StealEveryGem.Core.Random;

namespace StealEveryGem.Audio
{
    /// <summary>Small shuffle-bag selector that avoids exact back-to-back variant repetition without heap allocation.</summary>
    public sealed class AudioVariantSelector
    {
        private readonly int[] _bag = new int[8];
        private int _variantCount;
        private int _position;
        private int _lastVariant = -1;

        public void Reset(int variantCount)
        {
            _variantCount = variantCount < 1 ? 1 : variantCount > 8 ? 8 : variantCount;
            _position = _variantCount;
            _lastVariant = -1;
            for (int i = 0; i < _variantCount; i++)
            {
                _bag[i] = i;
            }
        }

        public int Next(IRandomSource random)
        {
            if (_variantCount <= 1)
            {
                _lastVariant = 0;
                return 0;
            }

            if (_position >= _variantCount)
            {
                Shuffle(random);
                if (_bag[0] == _lastVariant)
                {
                    int swapIndex = 1 + random.NextInt32(0, _variantCount - 1);
                    (_bag[0], _bag[swapIndex]) = (_bag[swapIndex], _bag[0]);
                }

                _position = 0;
            }

            int variant = _bag[_position++];
            _lastVariant = variant;
            return variant;
        }

        private void Shuffle(IRandomSource random)
        {
            for (int i = _variantCount - 1; i > 0; i--)
            {
                int j = random.NextInt32(0, i + 1);
                (_bag[i], _bag[j]) = (_bag[j], _bag[i]);
            }
        }
    }
}
