namespace Munchkin.Foundation.Contracts
{
    public interface ITransportSessionConnector
    {
        bool StartHostDirectIp(string bindIp, ushort port);
        bool StartClientDirectIp(string serverIp, ushort port);
        void Disconnect();
        bool IsBusy { get; }
        bool IsHost { get; }
    }
}
