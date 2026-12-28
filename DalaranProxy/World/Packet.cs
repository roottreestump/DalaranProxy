/*
 * Copyright (C) 2012-2020 CypherCore <http://github.com/CypherCore>
 * 
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <http://www.gnu.org/licenses/>.
 */

using Framework.IO;
using Framework.Constants;
using System;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Client;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using DalaranProxy.World.Server.Packets;

namespace DalaranProxy.World
{
    public abstract class ClientPacket : IDisposable
    {
        protected ClientPacket(WorldPacket worldPacket)
        {
            _worldPacket = worldPacket;
        }

        public abstract void Read();

        public void Dispose()
        {
            _worldPacket.Dispose();
        }

        public uint GetOpcode() { return _worldPacket.GetOpcode(); }
        public Opcode GetUniversalOpcode()
        {
            return ModernVersion.GetUniversalOpcode(GetOpcode());
        }

        public void LogPacket(ref ISniffFile modernSniffFile)
        {
            if (!Framework.Settings.PacketsLog)
                return;

            if (modernSniffFile == null)
            {
                modernSniffFile = new ModernSniffFile("modern", (ushort)Framework.Settings.ClientBuild);
                modernSniffFile.WriteHeader();
            }
            modernSniffFile.WritePacket(GetOpcode(), true, _worldPacket.GetData());
        }

        protected WorldPacket _worldPacket;
    }

    public abstract class ServerPacket
    {
        protected ServerPacket(Opcode universalOpcode)
        {
            connectionType = ConnectionType.Realm;

            // 0 = the modern client has no such opcode; WorldSocket.SendPacket drops those.
            _universalOpcode = universalOpcode;
            _worldPacket = new WorldPacket(ModernVersion.GetCurrentOpcode(universalOpcode));
        }

        protected ServerPacket(Opcode universalOpcode, ConnectionType type = ConnectionType.Realm)
        {
            connectionType = type;

            // 0 = the modern client has no such opcode; WorldSocket.SendPacket drops those.
            _universalOpcode = universalOpcode;
            _worldPacket = new WorldPacket(ModernVersion.GetCurrentOpcode(universalOpcode));
        }

        public void Clear()
        {
            _worldPacket.Clear();
            buffer = null;
        }

        public uint GetOpcode()
        {
            return _worldPacket.GetOpcode();
        }
        public Opcode GetUniversalOpcode()
        {
            return _universalOpcode;
        }

        readonly Opcode _universalOpcode;

        public byte[] GetData()
        {
            return buffer;
        }

        public void LogPacket(ref ISniffFile modernSniffFile)
        {
            if (!Framework.Settings.PacketsLog)
                return;

            if (modernSniffFile == null)
            {
                modernSniffFile = new ModernSniffFile("modern", (ushort)Framework.Settings.ClientBuild);
                modernSniffFile.WriteHeader();
            }
            modernSniffFile.WritePacket(GetOpcode(), false, GetData());
        }

        public abstract void Write();

        public void WritePacketData()
        {
            if (buffer != null)
                return;

            Write();

            buffer = _worldPacket.GetData();
            _worldPacket.Dispose();
        }

        public ConnectionType GetConnection() { return connectionType; }

        byte[] buffer;
        ConnectionType connectionType;
        protected WorldPacket _worldPacket;
    }

    public class WorldPacket : ByteBuffer
    {
        public WorldPacket(uint opcode = 0)
        {
            this.opcode = opcode;
        }

        // 0 = the legacy server has no such opcode; WorldClient.SendPacketToServer drops those.
        public WorldPacket(Opcode opcode)
        {
            this.opcode = LegacyVersion.GetCurrentOpcode(opcode);
            if (this.opcode == 0)
                MissingOpcode = opcode;
        }

        public WorldPacket(uint opcode, byte[] data) : base(data)
        {
            this.opcode = opcode;
        }

        // The universal opcode this packet was created for when the legacy server has none.
        public Opcode MissingOpcode { get; }

        public WorldPacket(byte[] data) : base(data)
        {
            opcode = ReadUInt16();
        }

        public KeyValuePair<int, bool> ReadEntry()
        {
            // Entries masked with 0x80000000 are invalid entries OR used to tell apart NPCs and GOs

            const uint EntryValueMask = 0x7FFFFFFF;
            var entry = ReadUInt32();
            var realEntry = entry & EntryValueMask;

            return new KeyValuePair<int, bool>((int)realEntry, realEntry != entry);
        }

        public WowGuid64 ReadGuid()
        {
            var guid = new WowGuid64(ReadUInt64());
            return guid;
        }

        public WowGuid64 ReadPackedGuid()
        {
            var guid = new WowGuid64(ReadPackedUInt64(ReadUInt8()));
            return guid;
        }

        public WowGuid128 ReadPackedGuid128()
        {
            var loLength = ReadUInt8();
            var hiLength = ReadUInt8();
            var low = ReadPackedUInt64(loLength);
            return new WowGuid128(ReadPackedUInt64(hiLength), low);
        }

        private ulong ReadPackedUInt64(byte length)
        {
            if (length == 0)
                return 0;

            var guid = 0ul;

            for (var i = 0; i < 8; i++)
                if ((1 << i & length) != 0)
                    guid |= (ulong)ReadUInt8() << (i * 8);

            return guid;
        }

        public UpdateField ReadUpdateField()
        {
            uint val = ReadUInt32();

            var field = new UpdateField(val);
            return field;
        }

        public WorldPacket Inflate(int inflatedSize)
        {
            var arr = ReadToEnd();
            var newarr = new byte[inflatedSize];

            using (var stream = new ZLibStream(new System.IO.MemoryStream(arr), CompressionMode.Decompress))
            {
                int read = 0;
                while (read < inflatedSize)
                {
                    int count = stream.Read(newarr, read, inflatedSize - read);
                    if (count == 0)
                        break;
                    read += count;
                }
            }

            // Cannot use "using" here
            var pkt = new WorldPacket(GetOpcode(), newarr);
            pkt.SetReceiveTime(GetReceivedTime());
            return pkt;
        }

        public void WriteGuid(WowGuid64 guid)
        {
            WriteUInt64(guid.GetLowValue());
        }

        public void WritePackedGuid(WowGuid64 guid)
        {
            WritePackedUInt64(guid.Low);
        }

        public void WritePackedGuid128(WowGuid128 guid)
        {
            if (guid.IsEmpty())
            {
                WriteUInt8(0);
                WriteUInt8(0);
                return;
            }

            byte lowMask, highMask;
            byte[] lowPacked, highPacked;

            var loSize = PackUInt64(guid.GetLowValue(), out lowMask, out lowPacked);
            var hiSize = PackUInt64(guid.GetHighValue(), out highMask, out highPacked);

            WriteUInt8(lowMask);
            WriteUInt8(highMask);
            WriteBytes(lowPacked, loSize);
            WriteBytes(highPacked, hiSize);
        }

        public string PackedGuid128ToString(WowGuid128 guid)
        {

            byte[] final;

            if (guid.IsEmpty())
            {
                final = new byte[2];
                final[0] = 0;
                final[1] = 0;

                string retn = BitConverter.ToString(final).Replace("-", "");
                return retn;
            }

            byte lowMask, highMask;
            byte[] lowPacked, highPacked;

            var loSize = PackUInt64(guid.GetLowValue(), out lowMask, out lowPacked);
            var hiSize = PackUInt64(guid.GetHighValue(), out highMask, out highPacked);

            var totalSize = 2 + loSize + hiSize;
            final = new byte[totalSize];

            final[0] = lowMask;
            final[1] = highMask;

            uint offset = 2;
            for (var i = 0; i < loSize; i++)
            {
                final[offset+i] = lowPacked[i];
            }

            offset += loSize;

            for (var i = 0; i < hiSize; i++)
            {
                final[offset+i] = highPacked[i];
            }
            string hex = BitConverter.ToString(final).Replace("-", "");
            return hex;
        }

        public void WritePackedGuid(WowGuid128 guid)
        {
            WritePackedGuid128(guid);
        }

        public void WritePackedUInt64(ulong guid)
        {
            byte mask;
            byte[] packed;
            var packedSize = PackUInt64(guid, out mask, out packed);

            WriteUInt8(mask);
            WriteBytes(packed, packedSize);
        }

        uint PackUInt64(ulong value, out byte mask, out byte[] result)
        {
            uint resultSize = 0;
            mask = 0;
            result = new byte[8];

            for (byte i = 0; value != 0; ++i)
            {
                if ((value & 0xFF) != 0)
                {
                    mask |= (byte)(1 << i);
                    result[resultSize++] = (byte)(value & 0xFF);
                }

                value >>= 8;
            }

            return resultSize;
        }

        public void WriteBytes(WorldPacket data)
        {
            FlushBits();
            WriteBytes(data.GetData());
        }

        public uint GetOpcode() { return opcode; }
        public Opcode GetUniversalOpcode(bool isModern)
        {
            if (isModern)
                return ModernVersion.GetUniversalOpcode(GetOpcode());
            else
                return LegacyVersion.GetUniversalOpcode(GetOpcode());
        }

        public long GetReceivedTime() { return m_receivedTime; }
        public void SetReceiveTime(long receivedTime) { m_receivedTime = receivedTime; }

        uint opcode;
        long m_receivedTime;

        public void LogPacket(ref ISniffFile sniffFile, bool isFromClient)
        {
            if (!Framework.Settings.PacketsLog)
                return;

            if (sniffFile == null)
            {
                sniffFile = new LegacySniffFile("azerothcore", (ushort)Framework.Settings.ServerBuild);
                sniffFile.WriteHeader();
            }
            sniffFile.WritePacket(GetOpcode(), isFromClient, GetData());
        }
    }

    public class PacketHeader
    {
        public int Size;
        public byte[] Tag = new byte[12];

        public void Read(byte[] buffer)
        {
            Size = BitConverter.ToInt32(buffer, 0);
            Buffer.BlockCopy(buffer, 4, Tag, 0, 12);
        }

        public void Write(ByteBuffer byteBuffer)
        {
            byteBuffer.WriteInt32(Size);
            byteBuffer.WriteBytes(Tag, 12);
        }

        const int MaxPacketSize = 0x40000;

        public bool IsValidSize() { return Size < MaxPacketSize; }
    }

    public class LegacyServerPacketHeader
    {
        public const int StructSize = sizeof(ushort) + sizeof(ushort);
        // 3.3.5 sends sizes above 0x7FFF as three bytes, with this bit set in the first one.
        public const byte LargePacketFlag = 0x80;
        public int Size;
        public ushort Opcode;
        // buffer: StructSize bytes, or one more for a large packet
        public void Read(byte[] buffer)
        {
            int pos = 0;
            Size = buffer.Length > StructSize ? (buffer[pos++] & ~LargePacketFlag) << 16 : 0;
            Size |= buffer[pos++] << 8;
            Size |= buffer[pos++];
            Opcode = BitConverter.ToUInt16(buffer, pos);
        }
    };

    public class LegacyClientPacketHeader
    {
        public const int StructSize = sizeof(ushort) + sizeof(uint);
        public ushort Size;
        public uint Opcode;
        public void Read(byte[] buffer)
        {
            Size = BitConverter.ToUInt16(buffer, 0);
            Opcode = BitConverter.ToUInt32(buffer, sizeof(ushort));
        }
        public void Write(ByteBuffer byteBuffer)
        {
            byteBuffer.WriteUInt16(Framework.Util.NetworkUtility.EndianConvert(Size));
            byteBuffer.WriteUInt32(Opcode);
        }
    };
}
