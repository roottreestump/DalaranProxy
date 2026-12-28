using Framework.Constants;
using DalaranProxy.Enums;
using DalaranProxy.World;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;

namespace DalaranProxy.World.Server
{
    public partial class WorldSocket
    {
        // Handlers for CMSG opcodes coming from the modern client
        [PacketHandler(Opcode.CMSG_PETITION_BUY)]
        void HandlePetitionBuy(PetitionBuy petition)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_PETITION_BUY);
            packet.WriteGuid(petition.Unit.To64(GetSession().GameState));
            packet.WriteUInt32(0);
            packet.WriteUInt64(0);
            packet.WriteCString(petition.Title);

            packet.WriteCString("");

            packet.WriteUInt32(0);
            packet.WriteUInt32(0);
            packet.WriteUInt32(0);
            packet.WriteUInt32(0);
            packet.WriteUInt32(0);
            packet.WriteUInt32(0);
            packet.WriteUInt32(0);

            packet.WriteUInt16(0);

            packet.WriteUInt32(0);
            packet.WriteUInt32(0);
            packet.WriteUInt32(0);
            for (var i = 0; i < 10; i++)
                packet.WriteCString("");

            packet.WriteUInt32(petition.Index);
            packet.WriteUInt32(0);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_PETITION_SHOW_SIGNATURES)]
        void HandlePetitionShowSignatures(PetitionShowSignatures petition)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_PETITION_SHOW_SIGNATURES);
            packet.WriteGuid(petition.Item.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_QUERY_PETITION)]
        void HandleQueryPetition(QueryPetition petition)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_QUERY_PETITION);
            packet.WriteUInt32(petition.PetitionID);
            packet.WriteGuid(petition.ItemGUID.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_PETITION_RENAME_GUILD)]
        void HandlePetitionRenameGuild(PetitionRenameGuild petition)
        {
            WorldPacket packet = new WorldPacket(Opcode.MSG_PETITION_RENAME);
            packet.WriteGuid(petition.PetitionGuid.To64(GetSession().GameState));
            packet.WriteCString(petition.NewGuildName);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_OFFER_PETITION)]
        void HandleOfferPetition(OfferPetition petition)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_OFFER_PETITION);
            packet.WriteUInt32(petition.UnkInt);
            packet.WriteGuid(petition.ItemGUID.To64(GetSession().GameState));
            packet.WriteGuid(petition.TargetPlayer.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_DECLINE_PETITION)]
        void HandleDeclinePetition(DeclinePetition petition)
        {
            WorldPacket packet = new WorldPacket(Opcode.MSG_PETITION_DECLINE);
            packet.WriteGuid(petition.PetitionGUID.To64(GetSession().GameState));
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_SIGN_PETITION)]
        void HandleSignPetition(SignPetition petition)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_SIGN_PETITION);
            packet.WriteGuid(petition.PetitionGUID.To64(GetSession().GameState));
            packet.WriteUInt8(petition.Choice);
            SendPacketToServer(packet);
        }

        [PacketHandler(Opcode.CMSG_TURN_IN_PETITION)]
        void HandleTurnInPetition(TurnInPetition petition)
        {
            WorldPacket packet = new WorldPacket(Opcode.CMSG_TURN_IN_PETITION);
            packet.WriteGuid(petition.Item.To64(GetSession().GameState));
            packet.WriteUInt32(petition.BackgroundColor);
            packet.WriteUInt32(petition.EmblemStyle);
            packet.WriteUInt32(petition.EmblemColor);
            packet.WriteUInt32(petition.BorderStyle);
            packet.WriteUInt32(petition.BorderColor);
            SendPacketToServer(packet);
        }
    }
}
