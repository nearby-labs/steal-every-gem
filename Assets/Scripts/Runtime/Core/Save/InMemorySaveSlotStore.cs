#nullable enable

using System;
using System.Collections.Generic;

namespace StealEveryGem.Core.Save
{
    public sealed class InMemorySaveSlotStore : ISaveSlotStore
    {
        private readonly object _gate = new object();
        private readonly Dictionary<string, string> _slots = new Dictionary<string, string>(StringComparer.Ordinal);

        public bool Exists(string slotId)
        {
            slotId = SaveNaming.NormalizeSlotId(slotId);
            lock (_gate)
            {
                return _slots.ContainsKey(slotId);
            }
        }

        public void Write(string slotId, string envelopeJson)
        {
            slotId = SaveNaming.NormalizeSlotId(slotId);
            if (envelopeJson == null)
            {
                throw new ArgumentNullException(nameof(envelopeJson));
            }

            lock (_gate)
            {
                _slots[slotId] = envelopeJson;
            }
        }

        public string Read(string slotId)
        {
            slotId = SaveNaming.NormalizeSlotId(slotId);
            lock (_gate)
            {
                if (!_slots.TryGetValue(slotId, out string? json))
                {
                    throw new InvalidOperationException($"Save slot '{slotId}' does not exist.");
                }

                return json;
            }
        }

        public void Delete(string slotId)
        {
            slotId = SaveNaming.NormalizeSlotId(slotId);
            lock (_gate)
            {
                _slots.Remove(slotId);
            }
        }

        public IReadOnlyList<string> ListSlots()
        {
            lock (_gate)
            {
                var result = new List<string>(_slots.Keys);
                result.Sort(StringComparer.Ordinal);
                return result;
            }
        }
    }
}
