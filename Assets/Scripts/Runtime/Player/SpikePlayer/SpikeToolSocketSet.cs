using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// Resolves the active first-person socket for each tool role. Missing roles fall
    /// back deterministically to centered/right-hand sockets so tools remain usable.
    /// </summary>
    public sealed class SpikeToolSocketSet : MonoBehaviour
    {
        [SerializeField] private List<SpikeToolViewSocket> sockets = new List<SpikeToolViewSocket>();

        public IReadOnlyList<SpikeToolViewSocket> Sockets => sockets;

        private void Awake()
        {
            RefreshSockets();
        }

        public void RefreshSockets()
        {
            sockets.RemoveAll(socket => socket == null);
            if (sockets.Count == 0)
            {
                sockets.AddRange(GetComponentsInChildren<SpikeToolViewSocket>(true));
            }
        }

        public void AddSocket(SpikeToolViewSocket socket)
        {
            if (socket == null || sockets.Contains(socket))
            {
                return;
            }

            sockets.Add(socket);
        }

        public SpikeToolViewSocket GetSocket(SpikeToolSocketRole role)
        {
            RefreshSockets();
            SpikeToolViewSocket fallback = null;
            for (int i = 0; i < sockets.Count; i++)
            {
                SpikeToolViewSocket socket = sockets[i];
                if (socket == null)
                {
                    continue;
                }

                if (socket.Role == role)
                {
                    return socket;
                }

                if (fallback == null && socket.Role == SpikeToolSocketRole.Centered)
                {
                    fallback = socket;
                }
            }

            if (fallback != null)
            {
                return fallback;
            }

            for (int i = 0; i < sockets.Count; i++)
            {
                if (sockets[i] != null)
                {
                    return sockets[i];
                }
            }

            return null;
        }
    }
}
