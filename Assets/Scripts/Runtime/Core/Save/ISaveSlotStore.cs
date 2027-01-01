#nullable enable

using System.Collections.Generic;

namespace StealEveryGem.Core.Save
{
    /// <summary>
    /// Persistence backend for serialized envelopes. Implementations must reject invalid slot ids.
    /// </summary>
    public interface ISaveSlotStore
    {
        bool Exists(string slotId);

        void Write(string slotId, string envelopeJson);

        string Read(string slotId);

        void Delete(string slotId);

        IReadOnlyList<string> ListSlots();
    }
}
