#nullable enable

using System;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Thin Unity Netcode for GameObjects adapter. It only moves already-versioned byte payloads; authority,
    /// compression, snapshots, validation, and gameplay semantics remain in engine-independent netcode types.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public sealed class CoopNetcodeTransportAdapter : MonoBehaviour
    {
        private static readonly string[] MessageNames =
        {
            CoopNetworkConstants.HelloMessageName,
            CoopNetworkConstants.HelloResultMessageName,
            CoopNetworkConstants.ClientCommandMessageName,
            CoopNetworkConstants.CommandResponseMessageName,
            CoopNetworkConstants.ExcavationBatchMessageName,
            CoopNetworkConstants.SnapshotManifestMessageName,
            CoopNetworkConstants.SnapshotFragmentMessageName,
            CoopNetworkConstants.SnapshotAckMessageName,
            CoopNetworkConstants.SyncCompleteMessageName,
            CoopNetworkConstants.CheckpointMessageName,
            CoopNetworkConstants.StateUpdateMessageName
        };

        private readonly byte[] _receiveBuffer = new byte[96 * 1024];
        private NetworkManager? _manager;
        private UnityTransport? _transport;
        private bool _handlersRegistered;

        public event Action<ulong, string, byte[], int>? MessageReceived;

        public event Action<ulong>? ClientConnected;

        public event Action<ulong>? ClientDisconnected;

        public NetworkManager? Manager => _manager;

        public bool IsListening => _manager != null && _manager.IsListening;

        public bool IsHost => _manager != null && _manager.IsHost;

        public bool IsServer => _manager != null && _manager.IsServer;

        public bool IsClient => _manager != null && _manager.IsClient;

        public ulong LocalClientId => _manager == null ? 0UL : _manager.LocalClientId;

        private void Awake()
        {
            _manager = GetComponent<NetworkManager>();
            _transport = GetComponent<UnityTransport>();
            if (_transport == null)
            {
                _transport = gameObject.AddComponent<UnityTransport>();
            }

            if (_manager.NetworkConfig.NetworkTransport == null)
            {
                _manager.NetworkConfig.NetworkTransport = _transport;
            }

            _manager.OnClientConnectedCallback += HandleClientConnected;
            _manager.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        private void OnDestroy()
        {
            UnregisterHandlers();
            if (_manager != null)
            {
                _manager.OnClientConnectedCallback -= HandleClientConnected;
                _manager.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }

        public bool StartHostDirect(ushort port, string listenAddress = "0.0.0.0")
        {
            if (!PrepareTransport(null, port, listenAddress) || _manager == null)
            {
                return false;
            }

            bool started = _manager.StartHost();
            if (started)
            {
                RegisterHandlers();
            }

            return started;
        }

        public bool StartServerDirect(ushort port, string listenAddress = "0.0.0.0")
        {
            if (!PrepareTransport(null, port, listenAddress) || _manager == null)
            {
                return false;
            }

            bool started = _manager.StartServer();
            if (started)
            {
                RegisterHandlers();
            }

            return started;
        }

        public bool StartClientDirect(string address, ushort port)
        {
            if (!PrepareTransport(address, port, null) || _manager == null)
            {
                return false;
            }

            bool started = _manager.StartClient();
            if (started)
            {
                RegisterHandlers();
            }

            return started;
        }

        public void Shutdown()
        {
            UnregisterHandlers();
            if (_manager != null && _manager.IsListening)
            {
                _manager.Shutdown();
            }
        }

        public void SendToServer(string messageName, byte[] payload, int count, NetworkDelivery delivery = NetworkDelivery.ReliableSequenced)
        {
            if (_manager == null || !_manager.IsClient)
            {
                return;
            }

            using (var writer = CreateWriter(payload, count))
            {
                _manager.CustomMessagingManager.SendNamedMessage(messageName, NetworkManager.ServerClientId, writer, delivery);
            }
        }

        public void SendToClient(ulong clientId, string messageName, byte[] payload, int count, NetworkDelivery delivery = NetworkDelivery.ReliableSequenced)
        {
            if (_manager == null || !_manager.IsServer)
            {
                return;
            }

            using (var writer = CreateWriter(payload, count))
            {
                _manager.CustomMessagingManager.SendNamedMessage(messageName, clientId, writer, delivery);
            }
        }

        public void SendToAllClients(string messageName, byte[] payload, int count, NetworkDelivery delivery = NetworkDelivery.ReliableSequenced)
        {
            if (_manager == null || !_manager.IsServer)
            {
                return;
            }

            using (var writer = CreateWriter(payload, count))
            {
                _manager.CustomMessagingManager.SendNamedMessageToAll(messageName, writer, delivery);
            }
        }

        private static FastBufferWriter CreateWriter(byte[] payload, int count)
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            if (count < 0 || count > payload.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            var writer = new FastBufferWriter(count, Allocator.Temp);
            if (count > 0)
            {
                writer.WriteBytes(payload, count);
            }

            return writer;
        }

        private bool PrepareTransport(string? remoteAddress, ushort port, string? listenAddress)
        {
            if (_transport == null)
            {
                return false;
            }

            if (remoteAddress == null)
            {
                _transport.SetConnectionData(listenAddress ?? "0.0.0.0", port, listenAddress ?? "0.0.0.0");
            }
            else
            {
                _transport.SetConnectionData(remoteAddress, port);
            }

            return true;
        }

        private void RegisterHandlers()
        {
            if (_handlersRegistered || _manager == null)
            {
                return;
            }

            for (int i = 0; i < MessageNames.Length; i++)
            {
                string name = MessageNames[i];
                _manager.CustomMessagingManager.RegisterNamedMessageHandler(name, (sender, reader) => HandleNamedMessage(name, sender, reader));
            }

            _handlersRegistered = true;
        }

        private void UnregisterHandlers()
        {
            if (!_handlersRegistered || _manager == null)
            {
                return;
            }

            for (int i = 0; i < MessageNames.Length; i++)
            {
                _manager.CustomMessagingManager.UnregisterNamedMessageHandler(MessageNames[i]);
            }

            _handlersRegistered = false;
        }

        private void HandleNamedMessage(string name, ulong sender, FastBufferReader reader)
        {
            int length = Math.Min(reader.Length, _receiveBuffer.Length);
            if (length > 0)
            {
                byte[] buffer = _receiveBuffer;
                reader.ReadBytes(ref buffer, length);
            }

            MessageReceived?.Invoke(sender, name, _receiveBuffer, length);
        }

        private void HandleClientConnected(ulong clientId)
        {
            ClientConnected?.Invoke(clientId);
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            ClientDisconnected?.Invoke(clientId);
        }
    }
}
