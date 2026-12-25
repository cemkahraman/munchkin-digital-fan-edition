using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Munchkin.Foundation.Contracts;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;

namespace Munchkin.Infrastructure.Networking
{
    /// <summary>Direct IPv4 and Unity Relay transport setup. Composition and lifetime belong to Bootstrap.</summary>
    public sealed class TransportSessionConnector : ITransportSessionConnector
    {
        private readonly NetworkManager _manager;
        private readonly UnityTransport _transport;

        public TransportSessionConnector(NetworkManager manager)
        {
            _manager = manager ?? throw new ArgumentNullException(nameof(manager));
            _transport = manager.NetworkConfig.NetworkTransport as UnityTransport ??
                throw new ArgumentException("UnityTransport is required.", nameof(manager));
        }

        public string ActiveJoinCode { get; private set; } = string.Empty;
        public bool IsBusy => _manager.IsListening || _manager.ShutdownInProgress;
        public bool IsHost => _manager.IsHost;

        public static bool IsValidEndpoint(string address, ushort port) =>
            port != 0 && IPAddress.TryParse(address, out IPAddress ip) &&
            ip.AddressFamily == AddressFamily.InterNetwork;

        public static bool IsValidJoinCode(string joinCode)
        {
            string normalized = NormalizeJoinCode(joinCode);
            return normalized.Length >= 4 && normalized.Length <= 12;
        }

        public static string NormalizeJoinCode(string joinCode) =>
            (joinCode ?? string.Empty).Trim().ToUpperInvariant();

        private static async Task EnsureRelayAuthenticatedAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        public bool StartHostDirectIp(string bindIp, ushort port)
        {
            if (IsBusy || !IsValidEndpoint(bindIp, port))
                return false;
            ActiveJoinCode = string.Empty;
            _transport.SetConnectionData("127.0.0.1", port, bindIp);
            return _manager.StartHost();
        }

        public bool StartClientDirectIp(string serverIp, ushort port)
        {
            if (IsBusy || !IsValidEndpoint(serverIp, port) || serverIp == "0.0.0.0")
                return false;
            ActiveJoinCode = string.Empty;
            _transport.SetConnectionData(serverIp, port);
            return _manager.StartClient();
        }

        public async Task<string> StartHostRelayAsync()
        {
            if (IsBusy)
                return null;
            await EnsureRelayAuthenticatedAsync();
            // Up to 5 remote clients + 1 host = 6 total players.
            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(5);
            string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
            _transport.SetRelayServerData(allocation.ToRelayServerData("dtls"));
            if (!_manager.StartHost())
                return null;
            ActiveJoinCode = joinCode;
            return joinCode;
        }

        public async Task<bool> StartClientRelayAsync(string joinCode)
        {
            string normalized = NormalizeJoinCode(joinCode);
            if (IsBusy || !IsValidJoinCode(normalized))
                return false;
            await EnsureRelayAuthenticatedAsync();
            JoinAllocation join = await RelayService.Instance.JoinAllocationAsync(normalized);
            _transport.SetRelayServerData(join.ToRelayServerData("dtls"));
            if (!_manager.StartClient())
                return false;
            ActiveJoinCode = normalized;
            return true;
        }

        public void Disconnect()
        {
            ActiveJoinCode = string.Empty;
            _manager.Shutdown();
        }
    }
}
