#nullable enable

using System.Collections.Generic;

namespace StealEveryGem.Core.Save
{
    public interface ISaveGameService
    {
        SaveOperationResult Save(string slotId, string? displayName = null);

        SaveOperationResult Load(string slotId);

        bool TryGetMetadata(string slotId, out SaveMetadata? metadata);

        IReadOnlyList<SaveSlotSummary> ListSlots();

        SaveOperationResult Delete(string slotId);
    }
}
