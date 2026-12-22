using System;
using System.Net;
using System.Net.Sockets;
using Munchkin.Foundation.Contracts;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

namespace Munchkin.Infrastructure.Networking
{
    /// <summary>Direct IPv4 transport setup. Composition and lifetime belong to Bootstrap.</summary>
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

        public bool IsBusy => _manager.IsListening || _manager.ShutdownInProgress;
        public bool IsHost => _manager.IsHost;

        public static bool IsValidEndpoint(string address, ushort port) =>
            port != 0 && IPAddress.TryParse(address, out IPAddress ip) &&
            ip.AddressFamily == AddressFamily.InterNetwork;

        public bool StartHostDirectIp(string bindIp, ushort port)
        {
            if (IsBusy || !IsValidEndpoint(bindIp, port))
                return false;
            _transport.SetConnectionData("127.0.0.1", port, bindIp);
            return _manager.StartHost();
        }

        public bool StartClientDirectIp(string serverIp, ushort port)
        {
            if (IsBusy || !IsValidEndpoint(serverIp, port) || serverIp == "0.0.0.0")
                return false;
            _transport.SetConnectionData(serverIp, port);
            return _manager.StartClient();
        }

        public void Disconnect() => _manager.Shutdown();
    }
}
