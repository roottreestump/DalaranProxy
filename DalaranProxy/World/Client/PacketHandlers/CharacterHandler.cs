using DalaranProxy.Enums;
using DalaranProxy.World.Enums;
using DalaranProxy.World.Objects;
using DalaranProxy.World.Server.Packets;
using System;
using System.Collections.Generic;

namespace DalaranProxy.World.Client
{
    public partial class WorldClient
    {
        // Handlers for SMSG opcodes coming from the legacy world server
        [PacketHandler(Opcode.SMSG_ENUM_CHARACTERS_RESULT)]
        void HandleEnumCharactersResult(WorldPacket packet)
        {
            EnumCharactersResult charEnum = new();
            charEnum.Success = true;
            charEnum.IsDeletedCharacters = false;
            charEnum.IsNewPlayerRestrictionSkipped = false;
            charEnum.IsNewPlayerRestricted = false;
            charEnum.IsNewPlayer = false;
            charEnum.IsTrialAccountRestricted = false;

            GetSession().GameState.OwnCharacters.Clear();

            byte count = packet.ReadUInt8();
            for (byte i = 0; i < count; i++)
            {
                EnumCharactersResult.CharacterInfo char1 = new EnumCharactersResult.CharacterInfo();
                PlayerCache cache = new PlayerCache();
                char1.Guid = packet.ReadGuid().To128(GetSession().GameState);
                char1.Name = cache.Name = packet.ReadCString();
                char1.RaceId = cache.RaceId = (Race)packet.ReadUInt8();
                char1.ClassId = cache.ClassId = (Class)packet.ReadUInt8();
                char1.SexId = cache.SexId = (Gender)packet.ReadUInt8();

                byte skin = packet.ReadUInt8();
                byte face = packet.ReadUInt8();
                byte hairStyle = packet.ReadUInt8();
                byte hairColor = packet.ReadUInt8();
                byte facialHair = packet.ReadUInt8();
                char1.Customizations = CharacterCustomizations.ConvertLegacyCustomizationsToModern((Race)char1.RaceId, (Gender)char1.SexId, skin, face, hairStyle, hairColor, facialHair);

                char1.ExperienceLevel = cache.Level = packet.ReadUInt8();
                if (char1.ExperienceLevel > charEnum.MaxCharacterLevel)
                    charEnum.MaxCharacterLevel = char1.ExperienceLevel;

                GetSession().GameState.UpdatePlayerCache(char1.Guid, cache);

                char1.ZoneId = packet.ReadInt32();
                char1.MapId = packet.ReadInt32();
                char1.PreloadPos = packet.ReadVector3();
                uint guildId = packet.ReadUInt32();
                GetSession().GameState.StorePlayerGuildId(char1.Guid, guildId);
                char1.GuildGuid = WowGuid128.Create(HighGuidType703.Guild, guildId);
                char1.Flags = (CharacterFlags)packet.ReadUInt32();

                char1.Flags2 = packet.ReadUInt32(); // Customization Flags

                char1.FirstLogin = packet.ReadUInt8() != 0;
                char1.PetCreatureDisplayId = packet.ReadUInt32();
                char1.PetExperienceLevel = packet.ReadUInt32();
                char1.PetCreatureFamilyId = packet.ReadUInt32();

                for (int j = EquipmentSlot.Start; j < EquipmentSlot.End; j++)
                {
                    char1.VisualItems[j].DisplayId = packet.ReadUInt32();
                    char1.VisualItems[j].InvType = packet.ReadUInt8();

                    char1.VisualItems[j].DisplayEnchantId = packet.ReadUInt32();
                }

                int bagCount = 4;
                for (int j = 0; j < bagCount; j++)
                {
                    char1.VisualItems[EquipmentSlot.Bag1 + j].DisplayId = packet.ReadUInt32();
                    char1.VisualItems[EquipmentSlot.Bag1 + j].InvType = packet.ReadUInt8();

                    char1.VisualItems[EquipmentSlot.Bag1 + j].DisplayEnchantId = packet.ReadUInt32();
                }

                // placeholders
                char1.Flags2 = 0;
                char1.Flags3 = 0;
                char1.Flags4 = 0;
                char1.ProfessionIds[0] = 0;
                char1.ProfessionIds[1] = 0;
                char1.LastPlayedTime = (ulong) Time.UnixTime;
                char1.SpecID = 0;
                char1.Unknown703 = 55;
                char1.LastLoginVersion = 11201;
                char1.OverrideSelectScreenFileDataID = 0;
                char1.BoostInProgress = false;
                char1.unkWod61x = 0;
                char1.PersonalTabard = new();
                charEnum.Characters.Add(char1);

                GetSession().GameState.OwnCharacters.Add(new OwnCharacterInfo
                {
                    AccountId = GetSession().GameAccountInfo.WoWAccountGuid,
                    CharacterGuid = char1.Guid,
                    Realm = GetSession().Realm,
                    LastLoginUnixSec = char1.LastPlayedTime,
                    Name = char1.Name,
                    RaceId = char1.RaceId,
                    ClassId = char1.ClassId,
                    SexId = char1.SexId,
                    Level = char1.ExperienceLevel,
                });
            }


            for (byte i = (byte)Race.Human; i < (byte)Race.Goblin; i++)
            {
                charEnum.RaceUnlockData.Add(new EnumCharactersResult.RaceUnlock((Race)i, true, true, true, false));
            }
            charEnum.RaceUnlockData.Add(new EnumCharactersResult.RaceUnlock(Race.BloodElf, true, true, true, false));
            charEnum.RaceUnlockData.Add(new EnumCharactersResult.RaceUnlock(Race.Draenei, true, true, true, false));
            SendPacketToClient(charEnum);
        }

        [PacketHandler(Opcode.SMSG_CREATE_CHAR)]
        void HandleCreateChar(WorldPacket packet)
        {
            byte result = packet.ReadUInt8();

            CreateChar createChar = new CreateChar();
            createChar.Guid = new WowGuid128();
            createChar.Code = ModernVersion.ConvertResponseCodesValue(result);
            SendPacketToClient(createChar);
        }

        [PacketHandler(Opcode.SMSG_DELETE_CHAR)]
        void HandleDeleteChar(WorldPacket packet)
        {
            byte result = packet.ReadUInt8();

            DeleteChar deleteChar = new DeleteChar();
            deleteChar.Code = ModernVersion.ConvertResponseCodesValue(result);
            SendPacketToClient(deleteChar);
        }

        [PacketHandler(Opcode.SMSG_QUERY_PLAYER_NAME_RESPONSE)]
        void HandleQueryPlayerNameResponse(WorldPacket packet)
        {
            // Should we cache this, and send multiple names?

            var nameResponse = new PlayerNameResponseResult();
            var response = new QueryPlayerNamesResponse();
            nameResponse.Player = nameResponse.Data.GuidActual = packet.ReadPackedGuid().To128(GetSession().GameState);
            var fail = packet.ReadBool();
            if (fail)
            {
                nameResponse.Result = (byte)Enums.V3_4_3_54261.ResponseCodes.Failure;
                response.Players.Add(nameResponse);
                SendPacketToClient(response);
                return;
            }

            PlayerCache cache = new PlayerCache();
            nameResponse.Data.Name = cache.Name = packet.ReadCString();
            packet.ReadCString(); // realm name
            nameResponse.Data.RaceID = cache.RaceId = (Race)packet.ReadUInt8();
            nameResponse.Data.Sex = cache.SexId = (Gender)packet.ReadUInt8();
            nameResponse.Data.ClassID = cache.ClassId =(Class)packet.ReadUInt8();

            if (GetSession().GameState.CachedPlayers.ContainsKey(nameResponse.Player))
                nameResponse.Data.Level = GetSession().GameState.CachedPlayers[nameResponse.Player].Level;
            if (nameResponse.Data.Level == 0)
                nameResponse.Data.Level = 1;

            GetSession().GameState.UpdatePlayerCache(nameResponse.Player, cache);
            if (packet.ReadBool())
            {
                for (var i = 0; i < PlayerConst.MaxDeclinedNameCases; i++)
                    nameResponse.Data.DeclinedNames.name[i] = packet.ReadCString();
            }

            nameResponse.Data.IsDeleted = false;
            nameResponse.Data.AccountID = GetSession().GetGameAccountGuidForPlayer(nameResponse.Player);
            nameResponse.Data.BnetAccountID = GetSession().GetBnetAccountGuidForPlayer(nameResponse.Player);
            nameResponse.Data.VirtualRealmAddress = GetSession().RealmId.GetAddress();

            response.Players.Add(nameResponse);

            SendPacketToClient(response);
        }

        [PacketHandler(Opcode.SMSG_LOGIN_VERIFY_WORLD)]
        void HandleLoginVerifyWorld(WorldPacket packet)
        {
            LoginVerifyWorld verify = new LoginVerifyWorld();
            verify.MapID = packet.ReadUInt32();
            GetSession().GameState.CurrentMapId = verify.MapID;
            verify.Pos.X = packet.ReadFloat();
            verify.Pos.Y = packet.ReadFloat();
            verify.Pos.Z = packet.ReadFloat();
            verify.Pos.Orientation = packet.ReadFloat();
            SendPacketToClient(verify);

            GetSession().GameState.IsInWorld = true;

            WorldServerInfo info = new();
            const uint KalimdorMapId = 1;
            const uint DungeonGroupSize = 5;
            if (verify.MapID > KalimdorMapId)
            {
                info.DifficultyID = (uint)DifficultyModern.Normal;
                info.InstanceGroupSize = DungeonGroupSize;
            }
            SendPacketToClient(info);

            SetAllTaskProgress tasks = new();
            SendPacketToClient(tasks);

            InitialSetup setup = new();
            setup.ServerExpansionLevel = (byte)(LegacyVersion.ExpansionVersion - 1);
            SendPacketToClient(setup);

            LoadCUFProfiles cuf = new();
            cuf.Data = GetSession().AccountDataMgr.LoadCUFProfiles();
            SendPacketToClient(cuf);
        }

        [PacketHandler(Opcode.SMSG_CHARACTER_LOGIN_FAILED)]
        void HandleCharacterLoginFailed(WorldPacket packet)
        {
            CharacterLoginFailed failed = new CharacterLoginFailed();
            failed.Code = (Framework.Constants.LoginFailureReason)packet.ReadUInt8();
            SendPacketToClient(failed);

            GetSession().GameState.IsInWorld = false;
        }

        [PacketHandler(Opcode.SMSG_UPDATE_ACTION_BUTTONS)]
        void HandleUpdateActionButtons(WorldPacket packet)
        {
            const byte ActionButtonsStateClear = 2;
            const int LegacyMaxActionButtons = 144;
            byte type = packet.ReadUInt8();
            if (type == ActionButtonsStateClear)
                return;

            List<int> buttons = new List<int>();

            for (int i = 0; i < LegacyMaxActionButtons; i++)
                buttons.Add(packet.ReadInt32());

            GetSession().GameState.ActionButtons = buttons;
        }

        [PacketHandler(Opcode.SMSG_LOGOUT_RESPONSE)]
        void HandleLogoutResponse(WorldPacket packet)
        {
            LogoutResponse logout = new LogoutResponse();
            logout.LogoutResult = packet.ReadInt32();
            logout.Instant = packet.ReadBool();
            SendPacketToClient(logout);
        }

        [PacketHandler(Opcode.SMSG_LOGOUT_COMPLETE)]
        void HandleLogoutComplete(WorldPacket packet)
        {
            LogoutComplete logout = new LogoutComplete();
            SendPacketToClient(logout);

            GetSession().GameState = GameSessionData.CreateNewGameSessionData(GetSession());
            GetSession().InstanceSocket.CloseSocket();
            GetSession().InstanceSocket = null;
        }

        [PacketHandler(Opcode.SMSG_LOGOUT_CANCEL_ACK)]
        void HandleLogoutCancelAck(WorldPacket packet)
        {
            LogoutCancelAck logout = new LogoutCancelAck();
            SendPacketToClient(logout);
        }

        [PacketHandler(Opcode.SMSG_LOG_XP_GAIN)]
        void HandleLogXPGain(WorldPacket packet)
        {
            LogXPGain log = new();
            log.Victim = packet.ReadGuid().To128(GetSession().GameState);
            log.Original = packet.ReadInt32();
            log.Reason = (PlayerLogXPReason)packet.ReadUInt8();
            if (log.Reason == PlayerLogXPReason.Kill)
            {
                log.Amount = packet.ReadInt32();
                log.GroupBonus = packet.ReadFloat();
            }
            if (packet.CanRead())
                log.RAFBonus = packet.ReadUInt8();
            SendPacketToClient(log);
        }

        [PacketHandler(Opcode.SMSG_PLAYED_TIME)]
        void HandlePlayedTime(WorldPacket packet)
        {
            PlayedTime played = new();
            played.TotalTime = packet.ReadUInt32();
            played.LevelTime = packet.ReadUInt32();
            played.TriggerEvent = packet.ReadBool();
            SendPacketToClient(played);
        }

        [PacketHandler(Opcode.SMSG_LEVEL_UP_INFO)]
        void HandleLevelUpInfo(WorldPacket packet)
        {
            LevelUpInfo info = new LevelUpInfo();
            info.Level = packet.ReadInt32();
            info.HealthDelta = packet.ReadInt32();

            int legacyPowerCount = LegacyVersion.GetPowersCount();
            for (var i = 0; i < legacyPowerCount; i++)
                info.PowerDelta[i] = packet.ReadInt32();

            const int ModernPowerDeltaCount = 10;
            const int MaxStats = 5;
            for (var i = legacyPowerCount; i < ModernPowerDeltaCount; i++)
                info.PowerDelta[i] = 0;

            for (var i = 0; i < MaxStats; i++)
                info.StatDelta[i] = packet.ReadInt32();

            info.NumNewPvpTalentSlots = 0;
            info.NumNewTalents = 0;

            SendPacketToClient(info);
        }

        [PacketHandler(Opcode.SMSG_UPDATE_COMBO_POINTS)]
        void HandleUpdateComboPoints(WorldPacket packet)
        {
            ObjectUpdate updateData = new ObjectUpdate(GetSession().GameState.CurrentPlayerGuid, UpdateTypeModern.Values, GetSession());
            updateData.ActivePlayerData.ComboTarget = packet.ReadPackedGuid().To128(GetSession().GameState);
            byte comboPoints = packet.ReadUInt8();
            sbyte powerSlot = ClassPowerTypes.GetPowerSlotForClass(GetSession().GameState.GetUnitClass(GetSession().GameState.CurrentPlayerGuid), PowerType.ComboPoints);
            if (powerSlot >= 0)
                updateData.UnitData.Power[powerSlot] = comboPoints;

            UpdateObject updatePacket = new UpdateObject(GetSession());
            updatePacket.ObjectUpdates.Add(updateData);
            SendPacketToClient(updatePacket);
        }

        [PacketHandler(Opcode.SMSG_INSPECT_RESULT)]
        [PacketHandler(Opcode.SMSG_INSPECT_TALENT)]
        void HandleInspectResult(WorldPacket packet)
        {
            InspectResult inspect = new InspectResult();
            if (packet.GetUniversalOpcode(false) == Opcode.SMSG_INSPECT_RESULT)
                inspect.DisplayInfo.GUID = packet.ReadGuid().To128(GetSession().GameState);
            else
                inspect.DisplayInfo.GUID = packet.ReadPackedGuid().To128(GetSession().GameState);

            PlayerCache cache;
            if (!GetSession().GameState.CachedPlayers.TryGetValue(inspect.DisplayInfo.GUID, out cache))
                return;

            inspect.DisplayInfo.Name = cache.Name;
            inspect.DisplayInfo.ClassId = cache.ClassId;
            inspect.DisplayInfo.RaceId = cache.RaceId;
            inspect.DisplayInfo.SexId = cache.SexId;

            #region Read talents

            var freeTalentPoints = packet.ReadUInt32();
            var specCount = packet.ReadUInt8();
            var activeSpec = packet.ReadUInt8();

            for (var i = 0; i < specCount; i++)
            {
                var talentIdCount = packet.ReadUInt8();

                for (var j = 0; j < talentIdCount; j++)
                {
                    var talentId = packet.ReadUInt32();
                    var talentRank = packet.ReadUInt8();
                }

                // read glyphs
                for (var j = 0; j < PlayerConst.MaxGlyphSlotIndex; j++)
                {
                    var probablyGlyphId = packet.ReadUInt16();
                }
            }

            #endregion

            #region Read info data

            var usedSlotMask =  packet.ReadUInt32();

            const int MAX_EQUIPMENT_SLOTS = 19;
            const int MAX_ENCHANT_SLOTS = 12;
            for (var i = 0; i < MAX_EQUIPMENT_SLOTS; i++)
            {
                var isSlotUsed = (usedSlotMask & (1 << i)) > 0;
                if (!isSlotUsed)
                {
                    continue;
                }
                var itemId = packet.ReadUInt32();
                var enchantMask = packet.ReadUInt16();

                for (var j = 0; j < MAX_ENCHANT_SLOTS; j++)
                {
                    var isEnchantUsed = (enchantMask & (1 << j)) > 0;
                    if (!isEnchantUsed)
                    {
                        continue;
                    }
                    var enchantId = packet.ReadUInt16();
                }

                var randomPropertyId = packet.ReadUInt16();
                var creatorId = packet.ReadPackedGuid();
                var itemSuffixFactor = packet.ReadUInt32();
            }

            #endregion

            var updates = GetSession().GameState.GetCachedObjectFieldsLegacy(inspect.DisplayInfo.GUID);
            if (updates != null)
            {
                int PLAYER_VISIBLE_ITEM_1_0 = LegacyVersion.GetUpdateField(PlayerField.PLAYER_VISIBLE_ITEM_1_0);
                if (PLAYER_VISIBLE_ITEM_1_0 >= 0) // vanilla and tbc
                {
                    byte offset = (byte)(16);
                    for (byte i = 0; i < EquipmentSlot.End; i++)
                    {
                        if (updates.ContainsKey(PLAYER_VISIBLE_ITEM_1_0 + i * offset))
                        {
                            uint itemId = updates[PLAYER_VISIBLE_ITEM_1_0 + i * offset].UInt32Value;
                            if (itemId != 0)
                            {
                                InspectItemData itemData = new InspectItemData();
                                itemData.Index = i;
                                itemData.Item.ItemID = itemId;
                                inspect.DisplayInfo.Items.Add(itemData);
                            }
                        }
                    }
                }
                int PLAYER_VISIBLE_ITEM_1_ENTRYID = LegacyVersion.GetUpdateField(PlayerField.PLAYER_VISIBLE_ITEM_1_ENTRYID);
                if (PLAYER_VISIBLE_ITEM_1_ENTRYID >= 0) // wotlk
                {
                    int offset = 2;
                    for (byte i = 0; i < EquipmentSlot.End; i++)
                    {
                        if (updates.ContainsKey(PLAYER_VISIBLE_ITEM_1_ENTRYID + i * offset))
                        {
                            uint itemId = updates[PLAYER_VISIBLE_ITEM_1_ENTRYID + i * offset].UInt32Value;
                            if (itemId != 0)
                            {
                                InspectItemData itemData = new InspectItemData();
                                itemData.Index = i;
                                itemData.Item.ItemID = itemId;
                                inspect.DisplayInfo.Items.Add(itemData);
                            }
                        }
                    }
                }
                int PLAYER_GUILDID = LegacyVersion.GetUpdateField(PlayerField.PLAYER_GUILDID);
                if (PLAYER_GUILDID >= 0 && updates.ContainsKey(PLAYER_GUILDID))
                {
                    inspect.GuildData = new InspectGuildData();
                    inspect.GuildData.GuildGUID = WowGuid128.Create(HighGuidType703.Guild, updates[PLAYER_GUILDID].UInt32Value);
                }
                int PLAYER_FIELD_BYTES = LegacyVersion.GetUpdateField(PlayerField.PLAYER_FIELD_BYTES);
                if (PLAYER_FIELD_BYTES >= 0 && updates.ContainsKey(PLAYER_FIELD_BYTES))
                {
                    inspect.LifetimeMaxRank = (byte)((updates[PLAYER_FIELD_BYTES].UInt32Value >> 24) & 0xFF);
                }
            }

            // TODO: format seems to be different in new client
            if (packet.GetUniversalOpcode(false) == Opcode.SMSG_INSPECT_TALENT)
            {
                uint talentsCount = packet.ReadUInt32();
                for (uint i = 0; i < talentsCount; i++)
                {
                    byte talent = packet.ReadUInt8();
                    if (i < 25)
                        inspect.Talents.Add(talent);
                }
            }

            SendPacketToClient(inspect);
        }

        [PacketHandler(Opcode.MSG_INSPECT_HONOR_STATS)]
        void HandleInspectHonorStatsTBC(WorldPacket packet)
        {
            WowGuid128 playerGuid = packet.ReadGuid().To128(GetSession().GameState);
            byte lifetimeHighestRank = packet.ReadUInt8();
            ushort todayHonorableKills = packet.ReadUInt16();
            ushort yesterdayHonorableKills = packet.ReadUInt16();
            uint todayHonor = packet.ReadUInt32();
            uint yesterdayHonor = packet.ReadUInt32();
            uint lifetimeHonorableKills = packet.ReadUInt32();
            InspectHonorStatsResultTBC inspect = new InspectHonorStatsResultTBC();
            inspect.PlayerGUID = playerGuid;
            inspect.LifetimeHighestRank = lifetimeHighestRank;
            inspect.YesterdayHonorableKills = yesterdayHonorableKills;
            inspect.LifetimeHonorableKills = (ushort)lifetimeHonorableKills;
            SendPacketToClient(inspect);
        }

        [PacketHandler(Opcode.MSG_INSPECT_ARENA_TEAMS)]
        void HandleInspectArenaTeams(WorldPacket packet)
        {
            InspectPvP inspect = new InspectPvP();
            inspect.PlayerGUID = packet.ReadGuid().To128(GetSession().GameState);
            ArenaTeamInspectData team = new ArenaTeamInspectData();
            byte slot = packet.ReadUInt8();
            uint teamId = packet.ReadUInt32();
            team.TeamGuid = WowGuid128.Create(HighGuidType703.ArenaTeam, teamId);
            team.TeamRating = packet.ReadInt32();
            team.TeamGamesPlayed = packet.ReadInt32();
            team.TeamGamesWon = packet.ReadInt32();
            team.PersonalGamesPlayed = packet.ReadInt32();
            team.PersonalRating = packet.ReadInt32();
            GetSession().GameState.StoreArenaTeamDataForPlayer(inspect.PlayerGUID, slot, team);
            for (byte i = 0; i < 3; i++)
                inspect.ArenaTeams.Add(GetSession().GameState.GetArenaTeamDataForPlayer(inspect.PlayerGUID, slot));
            SendPacketToClient(inspect);
        }

        [PacketHandler(Opcode.SMSG_CHARACTER_RENAME_RESULT)]
        void HandleCharacterRenameResult(WorldPacket packet)
        {
            byte result = packet.ReadUInt8();

            CharacterRenameResult rename = new();
            rename.Result = ModernVersion.ConvertResponseCodesValue(result);
            if (rename.Result == (byte)Enums.V3_3_5_12340.ResponseCodes.Success)
            {
                rename.Guid = packet.ReadGuid().To128(GetSession().GameState);
                rename.Name = packet.ReadCString();
            }
            SendPacketToClient(rename);
        }
    }
}
