using System.Threading.Tasks;

namespace Munchkin.Foundation.Contracts
{
    public interface ITransportSessionConnector
    {
        string ActiveJoinCode { get; }
        bool StartHostDirectIp(string bindIp, ushort port);
        bool StartClientDirectIp(string serverIp, ushort port);
        Task<string> StartHostRelayAsync();
        Task<bool> StartClientRelayAsync(string joinCode);
        void Disconnect();
        bool IsBusy { get; }
        bool IsHost { get; }
    }
}
