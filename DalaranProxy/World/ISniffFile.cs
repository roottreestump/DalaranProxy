namespace DalaranProxy.World;

public interface ISniffFile
{
        public void WriteHeader();
        public void WritePacket(uint opcode, bool isFromClient, byte[] data);
        public void CloseFile();
}
