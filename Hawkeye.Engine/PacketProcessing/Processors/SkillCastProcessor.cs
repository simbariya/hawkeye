using Hawkeye.Core.GameData.Services;
using Hawkeye.Core.Models;
using Hawkeye.Engine.PacketProcessing.Routing;
using Hawkeye.Engine.PacketProcessing.Shared;
using Hawkeye.Engine.Services.Session;

namespace Hawkeye.Engine.PacketProcessing.Processors
{
    [PacketOpcode(PacketOpcodes.SkillCast)]
    public class SkillCastProcessor(CombatSessionManager sessionManager, Hawkeye.Engine.Services.Arena.ArenaTracker? arena = null) : IOpcodeProcessor
    {
        private const byte MaskHas01 = 0x01;
        private const byte MaskHasUnknown02 = 0x02;
        private const byte MaskHasAutoloadCount = 0x04;
        private const byte MaskHasAutoloadTime= 0x08;
        private const byte MaskHasUnknown10 = 0x10;
        private const byte MaskHasCount = 0x20;

        private readonly GameDataProvider gameData = GameDataProvider.Instance;
        public void Process(Packet packet)
        {
            var r = new PacketReader(packet.Data);

            r.ReadVarInt(); //len
            r.ReadU16(); //opcode

            var sourceId = r.ReadVarInt();
            var mask = r.ReadU8();
            var skillId = r.ReadU32();
            r.ReadU8(); //uid1  

            if ((mask & MaskHas01) != 0) r.ReadU8();
            ReadTargetInfo(r);

            r.ReadVarInt(); //unknown
            r.ReadU8(); //unknown

            if ((mask & MaskHasUnknown02) != 0) r.ReadVarInt(); //unknown
            var cooldownMilliseconds = r.ReadVarInt();

            // A skill with charges (v0.2.74): cooldown 0, then the charges left after this cast (missing = 0) and the time
            // until the next one comes back. Checked on Focused Block in the 2026-12-22 recording (see SkillCharges).
            if (cooldownMilliseconds < 1 && (mask & MaskHasAutoloadTime) != 0)
            {
                int left = (mask & MaskHasAutoloadCount) != 0 ? r.ReadU8() : 0;
                int nextMs = (int)r.ReadVarInt();
                var charged = gameData.GetSkillOrDefault((int)skillId);
                sessionManager.RegisterSkillCastEvent(new SkillCastEvent
                {
                    Name = charged.Name,
                    IconUrl = charged.Icon,
                    SkillId = charged.Id,
                    EntityId = (int)sourceId,
                    Cd = TimeSpan.Zero,
                    ChargesLeft = left,
                    NextCharge = TimeSpan.FromMilliseconds(nextMs),
                });
                return;
            }

            if (cooldownMilliseconds < 1)
            {
                // A potion: no cooldown in the message, the length is known (v0.2.38). Starts the timer for every
                // potion that shares it, so a tracked Superior Healing Potion also counts down after a plain one.
                if (Hawkeye.Engine.Services.Timed.PotionCooldowns.Cooldown((int)skillId) is { } potionCd)
                    foreach (var id in Hawkeye.Engine.Services.Timed.PotionCooldowns.SharingWith((int)skillId))
                    {
                        var potion = gameData.GetSkillOrDefault(id);
                        sessionManager.RegisterSkillCastEvent(new SkillCastEvent
                        {
                            Name = potion.Name, IconUrl = potion.Icon, SkillId = potion.Id != 0 ? potion.Id : id, EntityId = (int)sourceId, Cd = potionCd,
                        });
                    }
                return;
            }

            if ((mask & MaskHasAutoloadCount) != 0) r.ReadU8(); //autoloadCount
            if ((mask & MaskHasAutoloadTime) != 0) r.ReadVarInt(); //autoloadTime
            if ((mask & MaskHasUnknown10) != 0) r.ReadBit(); //unknown bit
            if ((mask & MaskHasCount) != 0) r.ReadVarInt(); //count

            var skill = gameData.GetSkillOrDefault((int)skillId);

            // An enemy's Defiance in the arena; the cast carries their real cooldown (v0.2.26).
            arena?.OnSkillCast((int)sourceId, skill.Name, TimeSpan.FromMilliseconds(cooldownMilliseconds));

            sessionManager.RegisterSkillCastEvent(new SkillCastEvent()
            {
                Name = skill.Name,
                IconUrl = skill.Icon,
                SkillId = skill.Id,
                EntityId = (int)sourceId,
                Cd = TimeSpan.FromMilliseconds(cooldownMilliseconds)

            });


        }

        private void ReadTargetInfo(PacketReader r)
        {
            var mask = r.ReadU8();
            r.ReadVarInt(); // key
            if ((mask & 0x01) != 0) r.ReadU32();
            r.Skip(4); //yaw 
            if ((mask & 0x02) != 0) r.Skip(12); //location 
        }

    }
}
