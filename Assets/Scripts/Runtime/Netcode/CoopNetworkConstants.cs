#nullable enable

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Protocol constants shared by the pure replication core and the Unity Netcode adapter.
    /// Values that affect gameplay or bandwidth are duplicated in CoopNetworkConfig so they can be tuned.
    /// </summary>
    public static class CoopNetworkConstants
    {
        public const int CurrentProtocolVersion = 1;
        public const int CurrentGenerationVersion = 1;
        public const int MaxPlayers = 4;
        public const int MaxGemTypes = 15;
        public const int MaxStableKeyLength = 64;
        public const int MaxDisplayNameLength = 64;
        public const int MaxBatchEvents = 64;
        public const int MaxBufferedClientEvents = 64;
        public const int SnapshotFormatVersion = 1;
        public const int SnapshotBlockHashBytes = 32;
        public const int DefaultFragmentPayloadBytes = 768;
        public const int DefaultEventPayloadBudgetBytes = 512;
        public const int DefaultEventJournalCapacity = 4096;
        public const int DefaultLedgerChunksPerSnapshotBlock = 64;
        public const string SessionType = "vault-run";

        public const string HelloMessageName = "seg.coop.hello.v1";
        public const string HelloResultMessageName = "seg.coop.hello-result.v1";
        public const string ClientCommandMessageName = "seg.coop.client-command.v1";
        public const string CommandResponseMessageName = "seg.coop.command-response.v1";
        public const string ExcavationBatchMessageName = "seg.coop.excavation-batch.v1";
        public const string SnapshotManifestMessageName = "seg.coop.snapshot-manifest.v1";
        public const string SnapshotFragmentMessageName = "seg.coop.snapshot-fragment.v1";
        public const string SnapshotAckMessageName = "seg.coop.snapshot-ack.v1";
        public const string SyncCompleteMessageName = "seg.coop.sync-complete.v1";
        public const string CheckpointMessageName = "seg.coop.checkpoint.v1";
        public const string StateUpdateMessageName = "seg.coop.state-update.v1";
    }
}
