using System.Net.Sockets;

namespace DalaranProxy.World.Server;

public class RealmSocket : WorldSocket
{
    public RealmSocket(Socket socket) : base(socket)
    {
    }
}
