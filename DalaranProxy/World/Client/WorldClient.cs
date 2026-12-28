using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using DalaranProxy.Enums;
using System.Numerics;
using Framework.Constants;
using Framework.Cryptography;
using Framework;
using Framework.IO;
using Framework.Logging;
using DalaranProxy.World.Enums;
using System.Reflection;
using System.Threading.Tasks;
using Framework.Networking;
using DalaranProxy.World.Server;

namespace DalaranProxy.World.Client
{
    public partial class WorldClient
    {
        Socket _clientSocket;
        bool? _isSuccessful;
        uint _queuePosition;
        string _username;
        Realm _realm;
        LegacyWorldCrypt _worldCrypt;
        Dictionary<Opcode, Action<WorldPacket>> _packetHandlers;
        GlobalSessionData _globalSession;
        System.Threading.Mutex _sendMutex = new System.Threading.Mutex();
        private TaskCompletionSource<bool> _connectTcs;

        // packet order is not always the same as new client, sometimes we need to delay packet until another one
        Dictionary<Opcode, List<WorldPacket>> _delayedPacketsToServer;
        Dictionary<Opcode, List<ServerPacket>> _delayedPacketsToClient;

        public WorldClient()
        {
            InitializePacketHandlers();
        }

        public GlobalSessionData GetSession()
        {
            return _globalSession;
        }

        public GlobalSessionData Session => _globalSession;

        public bool ConnectToWorldServer(Realm realm, GlobalSessionData globalSession)
        {
            _worldCrypt = null;
            _realm = realm;
            _globalSession = globalSession;
            _username = globalSession.Username;
            _isSuccessful = null;
            _delayedPacketsToServer = new Dictionary<Opcode, List<WorldPacket>>();
            _delayedPacketsToClient = new Dictionary<Opcode, List<ServerPacket>>();
            _connectTcs = new TaskCompletionSource<bool>();

            Log.Print(LogType.Network, "Connecting to world server...");
            try
            {
                var ip = NetworkUtils.ResolveOrDirectIPv4(realm.ExternalAddress);
                Log.Print(LogType.Network, $"World Server address {realm.ExternalAddress}:{realm.Port} resolved as {ip}:{realm.Port}");
                _clientSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                var endPoint = new IPEndPoint(ip, realm.Port);
                _clientSocket.BeginConnect(endPoint, ConnectCallback, null);
            }
            catch (Exception ex)
            {
                Log.Print(LogType.Error, $"Socket Error: {ex.Message}");
                _isSuccessful = false;
                _connectTcs.TrySetResult(false);
            }

            const int ConnectTimeoutSeconds = 30;
            if (!_connectTcs.Task.Wait(TimeSpan.FromSeconds(ConnectTimeoutSeconds)))
            {
                Log.Print(LogType.Error, "Connection timeout");
                return false;
            }
            return _connectTcs.Task.Result;
        }

        public bool IsAuthenticated()
        {
            return _isSuccessful == true;
        }

        private void InitializeEncryption(byte[] sessionKey)
        {
            switch (Settings.ServerBuild)
            {
                case ClientVersionBuild.V1_12_1_5875:
                case ClientVersionBuild.V1_12_2_6005:
                case ClientVersionBuild.V1_12_3_6141:
                    _worldCrypt = new VanillaWorldCrypt();
                    break;
                case ClientVersionBuild.V2_4_3_8606:
                    _worldCrypt = new TbcWorldCrypt();
                    break;
                case ClientVersionBuild.V3_3_5_12340:
                    _worldCrypt = new WotlkWorldCrypt();
                    break;
            }

            if (_worldCrypt != null)
                _worldCrypt.Initialize(sessionKey);
        }

        public void Disconnect()
        {
            if (!IsConnected())
                return;

            _clientSocket.Shutdown(SocketShutdown.Both);
            _clientSocket.Disconnect(false);

            if (GetSession().WorldClient == this)
                GetSession().WorldClient = null;
        }

        public bool IsConnected()
        {
            return _clientSocket != null && _clientSocket.Connected;
        }

        public uint GetQueuePosition()
        {
            return _queuePosition;
        }

        private void ConnectCallback(IAsyncResult AR)
        {
            try
            {
                Log.Print(LogType.Network, "Connection established!");

                _clientSocket.EndConnect(AR);
                _clientSocket.ReceiveBufferSize = 65535;

                Task.Run(ReceiveLoop);
            }
            catch (Exception ex)
            {
                Log.Print(LogType.Error, $"Connect Error: {ex.Message}");
                if (_isSuccessful == null)
                {
                    _isSuccessful = false;
                    _connectTcs.TrySetResult(false);
                }
            }
        }

        private async Task<bool> ReceiveBufferFully(ArraySegment<byte> bufferToFill)
        {
            int alreadyReceived = 0;
            while (alreadyReceived < bufferToFill.Count)
            {
                var tmpArrayBuffer = new ArraySegment<byte>(bufferToFill.Array!, alreadyReceived + bufferToFill.Offset, bufferToFill.Count - alreadyReceived);
                int receive = await _clientSocket.ReceiveAsync(tmpArrayBuffer, SocketFlags.None);
                if (receive == 0)
                    return false;
                alreadyReceived += receive;
            }

            return true;
        }

        private async Task ReceiveLoop()
        {
            try
            {
                while (true)
                {
                    byte[] headerBuffer = new byte[LegacyServerPacketHeader.StructSize];
                    if (!await ReceiveBufferFully(headerBuffer))
                    {
                        Log.PrintNet(LogType.Error, LogNetDir.S2P, "Socket Closed By GameWorldServer (header)");
                        if (_isSuccessful == null)
                        {
                            _isSuccessful = false;
                            _connectTcs.TrySetResult(false);
                        }
                        else if (GetSession().WorldClient == this)
                            GetSession().OnDisconnect();
                        return;
                    }

                    if (_worldCrypt != null)
                        _worldCrypt.Decrypt(headerBuffer, LegacyServerPacketHeader.StructSize);

                    if (_worldCrypt is WotlkWorldCrypt && (headerBuffer[0] & LegacyServerPacketHeader.LargePacketFlag) != 0)
                    {
                        byte[] lastByte = new byte[1];
                        if (!await ReceiveBufferFully(lastByte))
                            throw new System.IO.EndOfStreamException("Socket closed in a large packet's header");
                        _worldCrypt.Decrypt(lastByte, 1);
                        headerBuffer = [.. headerBuffer, lastByte[0]];
                    }

                    LegacyServerPacketHeader header = new LegacyServerPacketHeader();
                    header.Read(headerBuffer);
                    int packetSize = header.Size;

                    if (packetSize != 0)
                    {
                        byte[] buffer = new byte[packetSize];

                        // copy the opcode into the new buffer
                        buffer[0] = headerBuffer[^2];
                        buffer[1] = headerBuffer[^1];

                        if (!await ReceiveBufferFully(new ArraySegment<byte>(buffer, 2, buffer.Length - 2)))
                        {
                            Log.PrintNet(LogType.Error, LogNetDir.S2P, "Socket Closed By GameWorldServer (payload)");
                            if (_isSuccessful == null)
                                _isSuccessful = false;
                            else if (GetSession().WorldClient == this)
                                GetSession().OnDisconnect();
                            return;
                        }

                        WorldPacket packet = new WorldPacket(buffer);
                        packet.SetReceiveTime(Environment.TickCount);
                        HandlePacket(packet);
                    }
                }
            }
            catch(Exception e)
            {
                Log.PrintNet(LogType.Error, LogNetDir.S2P, $"Packet Read Error: {e.Message}{Environment.NewLine}{e.StackTrace}");
                if (_isSuccessful == null)
                    _isSuccessful = false;
                else
                {
                    Disconnect();
                    GetSession().OnDisconnect();
                }
            }
        }

        private void SendPacket(WorldPacket packet)
        {
            _sendMutex.WaitOne();
            try
            {
                ByteBuffer buffer = new ByteBuffer();
                LegacyClientPacketHeader header = new LegacyClientPacketHeader();

                header.Size = (ushort)(packet.GetSize() + sizeof(uint)); // size includes the opcode
                header.Opcode = packet.GetOpcode();
                header.Write(buffer);

                if (LegacyVersion.GetUniversalOpcode(header.Opcode) != Opcode.SMSG_ON_MONSTER_MOVE)
                {
                    Log.PrintNet(LogType.Debug, LogNetDir.P2S, $"Sending opcode {LegacyVersion.GetUniversalOpcode(header.Opcode)} ({header.Opcode}) with size {header.Size}.");
                }

                byte[] headerArray = buffer.GetData();
                if (_worldCrypt != null)
                    _worldCrypt.Encrypt(headerArray, LegacyClientPacketHeader.StructSize);
                buffer.Clear();
                buffer.WriteBytes(headerArray);

                buffer.WriteBytes(packet.GetData(), packet.GetSize());
                packet.LogPacket(ref GetSession().LegacySniff, true);
                _clientSocket.Send(buffer.GetData(), SocketFlags.None);
            }
            catch (Exception ex)
            {
                Log.PrintNet(LogType.Error, LogNetDir.P2S, $"Packet Write Error: {ex.Message}");
                if (_isSuccessful == null)
                    _isSuccessful = false;
            }
            _sendMutex.ReleaseMutex();
        }

        public void SendPacketToClient(ServerPacket packet, Opcode delayUntilOpcode = Opcode.MSG_NULL_ACTION)
        {
            Opcode opcode = packet.GetUniversalOpcode();
            if (delayUntilOpcode != Opcode.MSG_NULL_ACTION)
            {
                if (_delayedPacketsToClient.ContainsKey(delayUntilOpcode))
                    _delayedPacketsToClient[delayUntilOpcode].Add(packet);
                else
                {
                    List<ServerPacket> packets = new List<ServerPacket>();
                    packets.Add(packet);
                    _delayedPacketsToClient.Add(delayUntilOpcode, packets);
                }
                Log.PrintNet(LogType.Debug, LogNetDir.P2C, $"Enqueueing {packet.GetUniversalOpcode()} ({packet.GetOpcode()}). Waiting for {delayUntilOpcode}.");

                return; 
            }

            SendPacketToClientDirect(packet);
            SendDelayedPacketsToClientOnOpcode(opcode);

            // Pet spells held back until their pet exists on the client (see HandlePetSpellsMessage).
            if (_pendingPetSpells != null && packet is World.Server.Packets.UpdateObject && ClientKnowsPet(_pendingPetSpells.PetGUID))
            {
                var spells = _pendingPetSpells;
                _pendingPetSpells = null;
                SendPacketToClient(spells);
            }
        }

        World.Server.Packets.PetSpells _pendingPetSpells;

        bool ClientKnowsPet(WowGuid128 guid)
        {
            if (GetSession().GameState.PlayerSummonGuid != guid)
                return false;
            GetSession().GameState.ObjectCacheMutex.WaitOne();
            var known = GetSession().GameState.ObjectCacheModern.Contains(guid);
            GetSession().GameState.ObjectCacheMutex.ReleaseMutex();
            return known;
        }

        private Queue<ServerPacket> GetUninstancedPackets(ServerPacket packet)
        {
            if (packet.GetConnection() == ConnectionType.Realm)
            {
                return GetSession().GameState.PendingUninstancedRealmPackets;
            }
            return GetSession().GameState.PendingUninstancedPackets;
        }

        private bool IsSocketConnected(ServerPacket packet)
        {
            if (packet.GetConnection() == ConnectionType.Realm)
            {
                return GetSession().RealmSocket != null &&
                       GetSession().GameState.IsConnectedToRealm;
            }

            return GetSession().InstanceSocket != null &&
                   GetSession().GameState.IsConnectedToInstance;
        }


        private WorldSocket GetSocket(ServerPacket packet)
        {
            if (packet.GetConnection() == ConnectionType.Realm)
            {
                return GetSession().RealmSocket;
            }

            return GetSession().InstanceSocket;
        }

        private void SendPacketToClientDirect(ServerPacket packet)
        {

            var pendingPackets = GetUninstancedPackets(packet);

            if (!IsSocketConnected(packet))
            {
                lock (pendingPackets)
                {
                    if (!IsSocketConnected(packet))
                    {
                        pendingPackets.Enqueue(packet);
                        Log.PrintNet(LogType.Warn, LogNetDir.P2C, $"Can't send opcode {packet.GetUniversalOpcode()} ({packet.GetOpcode()}) before connecting! Queue");
                        return;
                    }
                }
            }

            // block these packets until connected to instance
            const int SocketConnectPollIntervalMs = 200;
            while (!IsSocketConnected(packet))
            {
                Log.PrintNet(LogType.Debug, LogNetDir.P2C, $"Waiting to send {packet.GetUniversalOpcode()} ({packet.GetOpcode()}).");
                System.Threading.Thread.Sleep(SocketConnectPollIntervalMs);
            }

            var socket = GetSocket(packet);
            if (pendingPackets.Count > 0)
            {
                lock (pendingPackets)
                {
                    while (pendingPackets.TryDequeue(out var oldPacket))
                    {
                        if (packet.GetUniversalOpcode() != Opcode.SMSG_ON_MONSTER_MOVE)
                        {
                            Log.PrintNet(LogType.Debug, LogNetDir.P2C, $"Send to client {packet.GetUniversalOpcode()} ({packet.GetOpcode()}).");
                        }
                        socket.SendPacket(oldPacket);
                    }
                }
            }

            if (packet.GetUniversalOpcode() != Opcode.SMSG_ON_MONSTER_MOVE)
            {
                Log.PrintNet(LogType.Debug, LogNetDir.P2C, $"Send to client {packet.GetUniversalOpcode()} ({packet.GetOpcode()}).");
            }
            socket.SendPacket(packet);
        }

        static readonly System.Collections.Concurrent.ConcurrentDictionary<Opcode, bool> MissingOpcodes = new();

        public void SendPacketToServer(WorldPacket packet, Opcode delayUntilOpcode = Opcode.MSG_NULL_ACTION)
        {
            if (packet.GetOpcode() == 0)
            {
                if (MissingOpcodes.TryAdd(packet.MissingOpcode, true))
                    Log.PrintNet(LogType.Warn, LogNetDir.P2S, $"{packet.MissingOpcode} doesn't exist for this server, not sending it.");
                return;
            }

            Opcode opcode = packet.GetUniversalOpcode(false);
            if (delayUntilOpcode != Opcode.MSG_NULL_ACTION)
            {
                if (_delayedPacketsToServer.ContainsKey(delayUntilOpcode))
                    _delayedPacketsToServer[delayUntilOpcode].Add(packet);
                else
                {
                    List<WorldPacket> packets = new List<WorldPacket>();
                    packets.Add(packet);
                    _delayedPacketsToServer.Add(delayUntilOpcode, packets);
                }
                return;
            }

            SendPacket(packet);
            SendDelayedPacketsToServerOnOpcode(opcode);
        }

        private void SendDelayedPacketsToServerOnOpcode(Opcode opcode)
        {
            if (_delayedPacketsToServer.ContainsKey(opcode))
            {
                List<WorldPacket> packets = _delayedPacketsToServer[opcode];
                for (int i = packets.Count - 1; i >= 0; i--)
                {
                    SendPacket(packets[i]);
                    packets.RemoveAt(i);
                }
            }
        }

        private void SendDelayedPacketsToClientOnOpcode(Opcode opcode)
        {
            if (_delayedPacketsToClient.ContainsKey(opcode))
            {
                List<ServerPacket> packets = _delayedPacketsToClient[opcode];
                for (int i = packets.Count - 1; i >= 0; i--)
                {
                    SendPacketToClientDirect(packets[i]);
                    packets.RemoveAt(i);
                }
            }
        }

        private void HandlePacket(WorldPacket packet)
        {
            packet.LogPacket(ref GetSession().LegacySniff, false);
            Opcode universalOpcode = packet.GetUniversalOpcode(false);
            if (universalOpcode != Opcode.SMSG_ON_MONSTER_MOVE)
            {
                Log.PrintNet(LogType.Debug, LogNetDir.S2P, $"Received opcode {universalOpcode} ({packet.GetOpcode()}).");
            }


            switch (universalOpcode)
            {
                case Opcode.SMSG_AUTH_CHALLENGE:
                    HandleAuthChallenge(packet);
                    break;
                case Opcode.SMSG_AUTH_RESPONSE:
                    HandleAuthResponse(packet);
                    break;
                case Opcode.SMSG_ADDON_INFO:
                    HandleTutorialFlags(packet);
                    break; // don't need to handle
                default:
                    if (_packetHandlers.ContainsKey(universalOpcode))
                    {
                        _packetHandlers[universalOpcode](packet);
                    }
                    else
                    {
                        Log.PrintNet(LogType.Warn, LogNetDir.S2P, $"No handler for opcode {universalOpcode} ({packet.GetOpcode()}) (Got unknown packet from WorldServer)");
                        if (_isSuccessful == null)
                            _isSuccessful = false;
                    }
                    break;
            }

            SendDelayedPacketsToServerOnOpcode(universalOpcode);
        }

        private void HandleAuthChallenge(WorldPacket packet)
        {
            Log.Print(LogType.Network, $"Received auth challenge");
            uint one = packet.ReadUInt32();

            uint seed = packet.ReadUInt32();
            BigInteger seed1 = packet.ReadBytes(16).ToBigInteger();
            BigInteger seed2 = packet.ReadBytes(16).ToBigInteger();

            var rand = System.Security.Cryptography.RandomNumberGenerator.Create();
            byte[] bytes = new byte[4];
            rand.GetBytes(bytes);
            BigInteger ourSeed = bytes.ToBigInteger();

            SendAuthResponse((uint)ourSeed, seed);
        }

        public void SendAuthResponse(uint clientSeed, uint serverSeed)
        {
            uint zero = 0;

            byte[] authResponse = HashAlgorithm.SHA1.Hash
            (
                Encoding.ASCII.GetBytes(_username.ToUpper()),
                BitConverter.GetBytes(zero),
                BitConverter.GetBytes(clientSeed),
                BitConverter.GetBytes(serverSeed),
                GetSession().AuthClient.GetSessionKey()
            );

            WorldPacket packet = new WorldPacket(Opcode.CMSG_AUTH_SESSION);
            packet.WriteUInt32((uint)Settings.ServerBuild);
            packet.WriteUInt32(_realm.Id.Index);
            packet.WriteBytes(_username.ToUpper().ToCString());

            packet.WriteUInt32(zero); // LoginServerType

            packet.WriteUInt32(clientSeed);
            packet.WriteUInt32(_realm.Id.Region);
            packet.WriteUInt32(_realm.Id.Site);
            packet.WriteUInt32(_realm.Id.Index);

            packet.WriteUInt64(zero); // DosResponse

            packet.WriteBytes(authResponse);

            // 3.3.5a layout: uncompressed size, then zlib of: addon count, 16 addons, current time (0).
            // AzerothCore rejects the login since b8a04fd6c (2026-12-05) if the count is missing.
            byte[] addonBytes = new byte[] { 216, 1, 0, 0, 120, 218, 117, 207, 61, 14, 194, 48, 12, 5, 224, 112, 3, 118, 184, 12, 101, 64, 149, 218, 133, 150, 25, 153, 196, 173, 172, 38, 78, 21, 92, 126, 58, 113, 66, 206, 68, 171, 14, 32, 37, 120, 253, 252, 158, 236, 181, 82, 42, 179, 52, 142, 16, 204, 121, 55, 104, 33, 207, 167, 92, 173, 220, 125, 91, 168, 95, 203, 64, 196, 98, 67, 104, 77, 73, 76, 14, 250, 212, 18, 177, 33, 110, 167, 130, 119, 100, 123, 239, 46, 32, 133, 111, 19, 185, 197, 106, 124, 72, 10, 3, 52, 146, 188, 233, 80, 86, 67, 184, 225, 51, 141, 3, 89, 147, 1, 119, 73, 205, 249, 218, 163, 158, 107, 55, 177, 9, 186, 202, 235, 14, 101, 249, 37, 78, 151, 160, 131, 159, 228, 21, 201, 17, 200, 76, 16, 34, 168, 193, 34, 167, 223, 168, 3, 24, 172, 58, 178, 246, 31, 19, 99, 72, 27, 57, 44, 129, 161, 197, 240, 213, 121, 62, 127, 174, 141, 211 };
            packet.WriteBytes(addonBytes);

            Log.Print(LogType.Network, $"Sending auth responce");
            SendPacket(packet);

            InitializeEncryption(GetSession().AuthClient.GetSessionKey());
        }

        private void HandleAuthResponse(WorldPacket packet)
        {
            AuthResult result = (AuthResult)packet.ReadUInt8();
            Log.Print(LogType.Network, $"Received auth response");

            if (_isSuccessful == null)
            {
                uint billingTimeRemaining = packet.ReadUInt32();
                byte billingFlags = packet.ReadUInt8();
                uint billingTimeRested = packet.ReadUInt32();
                byte expansion = packet.ReadUInt8();
            }

            if (result == AuthResult.AUTH_OK)
            {
                Log.Print(LogType.Network, "Authentication succeeded!");
                if (_queuePosition != 0 && GetSession().RealmSocket != null)
                {
                    _queuePosition = 0;
                    GetSession().RealmSocket.SendAuthWaitQue(_queuePosition);
                }
                _isSuccessful = true;
                _connectTcs.TrySetResult(true);
            }
            else if (result == AuthResult.AUTH_WAIT_QUEUE)
            {
                _queuePosition = packet.ReadUInt32();
                Log.Print(LogType.Network, $"Position in queue is {_queuePosition}.");
                if (_isSuccessful != null && GetSession().RealmSocket != null)
                    GetSession().RealmSocket.SendAuthWaitQue(_queuePosition);
                _isSuccessful = true;
                _connectTcs.TrySetResult(true);
            }
            else
            {
                Log.Print(LogType.Network, "Authentication failed!");
                _isSuccessful = false;
                _connectTcs.TrySetResult(false);
            }
        }

        public void SendPing(uint ping, uint latency)
        {
            if (!IsConnected() || _isSuccessful == false)
                return;

            WorldPacket packet = new WorldPacket(Opcode.CMSG_PING);
            packet.WriteUInt32(ping);
            packet.WriteUInt32(latency);
            SendPacket(packet);
        }

        public void InitializePacketHandlers()
        {
            _packetHandlers = new();

            foreach (var methodInfo in typeof(WorldClient).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic))
            {
                foreach (var msgAttr in methodInfo.GetCustomAttributes<PacketHandlerAttribute>())
                {
                    if (msgAttr == null)
                        continue;

                    if (msgAttr.Opcode == Opcode.MSG_NULL_ACTION)
                        continue;

                    if (_packetHandlers.ContainsKey(msgAttr.Opcode))
                    {
                        Log.Print(LogType.Error, $"Tried to override OpcodeHandler of {_packetHandlers[msgAttr.Opcode]} with {methodInfo.Name} (Opcode {msgAttr.Opcode})");
                        continue;
                    }

                    var parameters = methodInfo.GetParameters();
                    if (parameters.Length == 0)
                    {
                        Log.Print(LogType.Error, $"Method: {methodInfo.Name} Has no parameters");
                        continue;
                    }

                    if (parameters[0].ParameterType != typeof(WorldPacket))
                    {
                        Log.Print(LogType.Error, $"Method: {methodInfo.Name} has wrong BaseType");
                        continue;
                    }

                    var del = (Action<WorldPacket>)Delegate.CreateDelegate(typeof(Action<WorldPacket>), this, methodInfo);

                    _packetHandlers[msgAttr.Opcode] = del;
                }
            }
        }
    }
}
