using DalaranProxy.Enums;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;
using System.Collections.Generic;
using Framework.Logging;
using Game.Networking.Packets;
using CriteriaProgressPkt = Game.Networking.Packets.CriteriaProgressPkt;

namespace DalaranProxy.World.Client
{
    public partial class WorldClient
    {
        // Handlers for SMSG opcodes coming from the legacy world server
        [PacketHandler(Opcode.SMSG_ALL_ACHIEVEMENT_DATA)]
        void HandleAllAchievementData(WorldPacket packet)
        {
            var player = GetSession().GameState.CurrentPlayerGuid;
            // read until -1

            var achiMap = new Dictionary<int, uint>();

            var items = new List<EarnedAchievement>();
            var realm = GetSession().RealmManager.GetRealm(GetSession().RealmId);

            var probablyAchievementId = packet.ReadInt32();
            while (probablyAchievementId > -1)
            {
                var achievementTime = packet.ReadPackedTime();

                var ac = new EarnedAchievement
                {
                    Owner = player,
                    VirtualRealmAddress = realm.Id.GetAddress(),
                    Id = probablyAchievementId,
                    Date = new RealmTime(new UnixTime64(achievementTime)),
                };
                items.Add(ac);

                probablyAchievementId = packet.ReadInt32();
            }

            var criteria = new List<CriteriaProgressPkt>();

            var probablyCriteriaId = packet.ReadInt32();
            while (probablyCriteriaId > -1)
            {
                var counter = packet.ReadPackedGuid();
                var playerGuid = packet.ReadPackedGuid();
                var someZero = packet.ReadUInt32();
                var time1 = packet.ReadPackedTime();
                var time2 = packet.ReadUInt32();
                var time3 = packet.ReadUInt32();

                CriteriaProgressPkt progress = new();
                progress.Id = probablyCriteriaId;
                progress.Quantity = (long) counter.To128(GetSession().GameState).GetCounter();
                progress.Player = playerGuid.To128(GetSession().GameState);
                progress.Flags = 0;
                progress.Date = new RealmTime(new UnixTime64(time1));
                progress.TimeFromStart = 0;
                progress.TimeFromCreate = 0;
                criteria.Add(progress);

                probablyCriteriaId = packet.ReadInt32();
            }

            AllAchievementData achievementData = new();
            AllAchievements data = new();
            data.Earned = items;
            data.Progress = criteria;

            achievementData.Data = data;
            SendPacketToClient(achievementData);
        }


    }
}
