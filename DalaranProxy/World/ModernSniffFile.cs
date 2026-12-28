using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DalaranProxy.World
{
    public class ModernSniffFile: ISniffFile
    {
        public ModernSniffFile(string fileName, ushort build)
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
            _gameVersion = build;
        }
        BinaryWriter _fileWriter;
        ushort _gameVersion;
        System.Threading.Mutex _mutex = new System.Threading.Mutex();

        public void WriteHeader()
        {
            _fileWriter.Write('P');
            _fileWriter.Write('K');
            _fileWriter.Write('T');
            UInt16 sniffVersion = 0x201;
            _fileWriter.Write(sniffVersion);
            _fileWriter.Write(_gameVersion);

            for (int i = 0; i < 40; i++)
            {
                byte zero = 0;
                _fileWriter.Write(zero);
            }
        }

        public void WritePacket(uint opcode, bool isFromClient, byte[] data)
        {
            const byte DirectionServerToClient = 0xff;
            const byte DirectionClientToServer = 0x0;
            const int OpcodeSize = 2;
            _mutex.WaitOne();
            byte direction = !isFromClient ? DirectionServerToClient : DirectionClientToServer;
            _fileWriter.Write(direction);

            uint unixtime = (uint)Time.UnixTime;
            _fileWriter.Write(unixtime);
            _fileWriter.Write(Environment.TickCount);

            if (isFromClient)
            {
                uint packetSize = (uint)(data.Length - OpcodeSize + sizeof(uint));
                _fileWriter.Write(packetSize);
                _fileWriter.Write(opcode);

                for (int i = OpcodeSize; i < data.Length; i++)
                    _fileWriter.Write(data[i]);
            }
            else
            {
                uint packetSize = (uint)data.Length + sizeof(ushort);
                _fileWriter.Write(packetSize);
                ushort opcode2 = (ushort)opcode;
                _fileWriter.Write(opcode2);
                _fileWriter.Write(data);
            }
            _mutex.ReleaseMutex();
        }

        public void CloseFile()
        {
            _fileWriter.Close();
        }
    }
}
