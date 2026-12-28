using System;
using System.IO;

namespace DalaranProxy.World
{
    /// <summary>
    /// Legacy sniff file format (PKT v0x0301) compatible with AzerothCore's packet logging.
    /// Uses SMSG/CMSG direction markers and includes connection metadata.
    /// </summary>
    public class LegacySniffFile: ISniffFile
    {
        private BinaryWriter _fileWriter;
        private uint _gameVersion;
        private uint _startTicks;
        private uint _startUnixTime;
        private System.Threading.Mutex _mutex = new();

        public LegacySniffFile(string fileName, ushort build)
        {
            string dir = "PacketsLog";
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            string file = fileName + "_" + build + "_" + Framework.Settings.ApplicationStartTime + ".pkt";
            string path = Path.Combine(dir, file);
            // Every session logs to its own file; several clients can be connected at once.
            for (int i = 2; File.Exists(path); i++)
                path = Path.Combine(dir, Path.GetFileNameWithoutExtension(file) + "_" + i + ".pkt");

            _fileWriter = new BinaryWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read));
            _startTicks = (uint)Environment.TickCount;
            _startUnixTime = (uint)Framework.Settings.ApplicationStartTime;
            _gameVersion = build;
        }

        /// <summary>
        /// Writes PKT v0x0301 file header (66 bytes)
        /// </summary>
        public void WriteHeader()
        {
            // Signature: "PKT" (3 bytes)
            _fileWriter.Write((byte)'P');
            _fileWriter.Write((byte)'K');
            _fileWriter.Write((byte)'T');

            // FormatVersion: 0x0301 (2 bytes, little-endian -> 01 03)
            _fileWriter.Write((ushort)0x0301);

            // SnifferId: 'T' (1 byte)
            _fileWriter.Write((byte)'T');

            _fileWriter.Write(_gameVersion);

            // Locale: "enUS" (4 bytes)
            _fileWriter.Write((byte)'e');
            _fileWriter.Write((byte)'n');
            _fileWriter.Write((byte)'U');
            _fileWriter.Write((byte)'S');

            // SessionKey: 40 bytes of zeros
            for (int i = 0; i < 40; i++)
                _fileWriter.Write((byte)0);

            // SniffStartUnixtime: 4 bytes
            _fileWriter.Write(_startUnixTime);

            // SniffStartTicks: 4 bytes
            _fileWriter.Write(_startTicks);

            // OptionalDataSize: 4 bytes (0 for file header)
            _fileWriter.Write((uint)0);

            _fileWriter.Flush();
        }

       /// <summary>
        /// Writes a packet in AzerothCore's legacy format (44-byte header + data)
        /// </summary>
        public void WritePacket(uint opcode, bool isFromClient, byte[] data)
        {
            _mutex.WaitOne();
            try
            {
                // Direction: 4 bytes
                // CLIENT_TO_SERVER = 0x47534D43 ("CMSG")
                // SERVER_TO_CLIENT = 0x47534D53 ("SMSG")
                uint direction = isFromClient ? 0x47534D43u : 0x47534D53u;
                _fileWriter.Write(direction);

                // ConnectionId: 4 bytes (always 0)
                _fileWriter.Write((uint)0);

                // ArrivalTicks: 4 bytes
                _fileWriter.Write((uint)Environment.TickCount);

                // OptionalDataSize: 4 bytes (20 = sizeof(OptionalData))
                _fileWriter.Write((uint)20);



                uint dataLength = (uint)data.Length + (uint)(isFromClient ? 4 : 2);
                _fileWriter.Write(dataLength);

                byte[] ipBytes = new byte[16];
                ipBytes[0] = 127;
                ipBytes[1] = 0;
                ipBytes[2] = 0;
                ipBytes[3] = 1;

                for (var i = 4; i < 16; i++)
                {
                    ipBytes[i] = 0;
                }
                _fileWriter.Write(ipBytes);

                const uint LegacyWorldServerPort = 8085;
                _fileWriter.Write(LegacyWorldServerPort);

                _fileWriter.Write(opcode);

                if (isFromClient)
                {
                    _fileWriter.Write(data);
                }
                else
                {
                    if (data.Length > 2)
                    {
                        _fileWriter.Write(data, 2, data.Length - 2);
                    }
                }


                _fileWriter.Flush();
            }
            finally
            {
                _mutex.ReleaseMutex();
            }
        }

        public void CloseFile()
        {
            _fileWriter?.Close();
        }
    }
}