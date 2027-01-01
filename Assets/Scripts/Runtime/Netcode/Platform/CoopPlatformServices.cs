#nullable enable

using System;
using System.Text;

namespace StealEveryGem.Netcode
{
    public enum CoopPlatformFeature
    {
        StableIdentity = 0,
        DirectUdpHosting = 1,
        DirectUdpJoin = 2,
        LocalLoopback = 3,
        FriendInvites = 4,
        LobbyDiscovery = 5,
        RichPresence = 6,
        RelayNatTraversal = 7,
        PlatformAuthentication = 8
    }

    public readonly struct CoopPlatformCapabilityStatus
    {
        public CoopPlatformCapabilityStatus(bool available, string reason)
        {
            Available = available;
            Reason = reason ?? string.Empty;
        }

        public bool Available { get; }

        public string Reason { get; }

        public static CoopPlatformCapabilityStatus Ready()
        {
            return new CoopPlatformCapabilityStatus(true, string.Empty);
        }

        public static CoopPlatformCapabilityStatus Unavailable(string reason)
        {
            return new CoopPlatformCapabilityStatus(false, reason);
        }
    }

    /// <summary>
    /// Narrow platform boundary for identity, invitations, presence, discovery, and NAT traversal. Networking never
    /// depends on volatile platform connection ids as authoritative player identity.
    /// </summary>
    public interface ICoopPlatformServices
    {
        string ProviderName { get; }

        CoopPlatformCapabilityStatus GetCapabilityStatus(CoopPlatformFeature feature);

        bool TryGetLocalStablePlayerKey(out CoopPlayerKey key);

        string DescribeConstraints();
    }

    /// <summary>Explicit unavailable provider used when neither Steam nor Unity Gaming Services integration is installed.</summary>
    public sealed class UnavailableCoopPlatformServices : ICoopPlatformServices
    {
        private readonly string _providerName;
        private readonly string _dependencyReason;

        public UnavailableCoopPlatformServices(string providerName, string dependencyReason)
        {
            _providerName = string.IsNullOrWhiteSpace(providerName) ? "Unavailable" : providerName;
            _dependencyReason = dependencyReason ?? "Platform integration dependency is not installed.";
        }

        public string ProviderName => _providerName;

        public CoopPlatformCapabilityStatus GetCapabilityStatus(CoopPlatformFeature feature)
        {
            switch (feature)
            {
                case CoopPlatformFeature.DirectUdpHosting:
                case CoopPlatformFeature.DirectUdpJoin:
                case CoopPlatformFeature.LocalLoopback:
                    return CoopPlatformCapabilityStatus.Ready();
                case CoopPlatformFeature.StableIdentity:
                    return CoopPlatformCapabilityStatus.Unavailable(_dependencyReason + " Supply a configured local stable key or integrate a platform identity provider.");
                case CoopPlatformFeature.FriendInvites:
                case CoopPlatformFeature.LobbyDiscovery:
                case CoopPlatformFeature.RichPresence:
                case CoopPlatformFeature.RelayNatTraversal:
                case CoopPlatformFeature.PlatformAuthentication:
                    return CoopPlatformCapabilityStatus.Unavailable(_dependencyReason);
                default:
                    return CoopPlatformCapabilityStatus.Unavailable("Unknown platform feature.");
            }
        }

        public bool TryGetLocalStablePlayerKey(out CoopPlayerKey key)
        {
            key = CoopPlayerKey.Invalid;
            return false;
        }

        public string DescribeConstraints()
        {
            var builder = new StringBuilder(256);
            builder.Append(_providerName).Append(" constraints: ");
            foreach (CoopPlatformFeature feature in Enum.GetValues(typeof(CoopPlatformFeature)))
            {
                CoopPlatformCapabilityStatus status = GetCapabilityStatus(feature);
                builder.Append(feature).Append(status.Available ? "=available" : "=unavailable");
                if (!status.Available && !string.IsNullOrEmpty(status.Reason))
                {
                    builder.Append(" (").Append(status.Reason).Append(')');
                }

                builder.Append("; ");
            }

            return builder.ToString();
        }
    }

    /// <summary>Development/direct-connect provider with an explicitly configured stable key. It does not emulate Steam or UGS social features.</summary>
    public sealed class ConfiguredLocalCoopPlatformServices : ICoopPlatformServices
    {
        private readonly CoopPlayerKey _key;

        public ConfiguredLocalCoopPlatformServices(CoopPlayerKey key)
        {
            if (!key.IsValid)
            {
                throw new ArgumentException("A valid configured stable player key is required.", nameof(key));
            }

            _key = key;
        }

        public string ProviderName => "configured-local";

        public CoopPlatformCapabilityStatus GetCapabilityStatus(CoopPlatformFeature feature)
        {
            switch (feature)
            {
                case CoopPlatformFeature.StableIdentity:
                case CoopPlatformFeature.DirectUdpHosting:
                case CoopPlatformFeature.DirectUdpJoin:
                case CoopPlatformFeature.LocalLoopback:
                    return CoopPlatformCapabilityStatus.Ready();
                case CoopPlatformFeature.FriendInvites:
                    return CoopPlatformCapabilityStatus.Unavailable("Steamworks/Facepunch or another invite integration is not present in Packages/manifest.json; friend invites are unavailable.");
                case CoopPlatformFeature.LobbyDiscovery:
                    return CoopPlatformCapabilityStatus.Unavailable("Unity Lobby and Steam lobby packages are not present in Packages/manifest.json; internet lobby discovery is unavailable.");
                case CoopPlatformFeature.RichPresence:
                    return CoopPlatformCapabilityStatus.Unavailable("Steam rich presence integration is not installed.");
                case CoopPlatformFeature.RelayNatTraversal:
                    return CoopPlatformCapabilityStatus.Unavailable("Unity Relay and Steam Networking Sockets integrations are not installed; use direct UDP/port forwarding or loopback.");
                case CoopPlatformFeature.PlatformAuthentication:
                    return CoopPlatformCapabilityStatus.Unavailable("Unity Authentication/Steam authentication packages are not installed; configured development keys are local trust only and must not be used for untrusted internet sessions.");
                default:
                    return CoopPlatformCapabilityStatus.Unavailable("Unknown platform feature.");
            }
        }

        public bool TryGetLocalStablePlayerKey(out CoopPlayerKey key)
        {
            key = _key;
            return true;
        }

        public string DescribeConstraints()
        {
            return "configured-local supports stable development identity, direct UDP host/join, and loopback only. Steam invites/lobbies/presence/auth and Unity Authentication/Lobby/Relay are unavailable because their packages are not installed.";
        }
    }

    public static class CoopPlatformUnavailableProviders
    {
        public static UnavailableCoopPlatformServices CreateSteamUnavailable()
        {
            return new UnavailableCoopPlatformServices(
                "steam-unavailable",
                "No Steamworks.NET/Facepunch.Steamworks package or Steam platform abstraction implementation is installed, so Steam auth tickets, lobby join, friend invites, rich presence, and Steam Networking Sockets cannot be used.");
        }

        public static UnavailableCoopPlatformServices CreateUnityGamingServicesUnavailable()
        {
            return new UnavailableCoopPlatformServices(
                "unity-gaming-services-unavailable",
                "Unity Authentication, Lobby, Relay, and Multiplayer Services packages are not installed in Packages/manifest.json.");
        }
    }
}
