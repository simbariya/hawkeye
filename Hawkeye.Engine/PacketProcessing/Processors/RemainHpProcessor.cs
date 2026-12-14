using Hawkeye.Engine.Extensions;
using Hawkeye.Engine.PacketProcessing.Routing;
using Hawkeye.Engine.Services.Entity;

namespace Hawkeye.Engine.PacketProcessing.Processors
{
    [PacketOpcode(PacketOpcodes.RemainHp)]
    internal class RemainHpProcessor(EntityTracker entityTracker) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (RemainHp.Parse(packet.Data) is not { } hp) return;
            if (hp.Max is { } max) entityTracker.UpdateTargetEntityHpTotal(hp.Entity, max);
            if (hp.Current is { } current) entityTracker.UpdateTargetEntityHpCurrent(hp.Entity, current);
        }
    }

    /// <summary>
    /// 0x8D00 is an entity's values changing, not only HP: `[entity varint][kind]`, then for kind 2 a count and that
    /// many `[id][u64]`. For mobs it is always kind 2, with id 0 the current HP and id 7 the max HP (2026-12-12: 90,000
    /// mob messages in the owner's recordings, no other layout). Some bosses raise their max after they appear: 17,544,000
    /// at spawn, then id 7 = 20,175,600 and the current HP at that. Kinds 1 and 3 (4-byte values) come for players only
    /// and are skipped: until v0.2.69 they were read as HP from the wrong bytes. The game sends a mob's HP to everyone
    /// near it, not only to whoever has it in target (a mob the owner never hit got 188 of them while others fought it).
    /// </summary>
    public static class RemainHp
    {
        public readonly record struct Values(int Entity, long? Current, long? Max);

        public static Values? Parse(byte[] data)
        {
            int o = data.ReadVarInt(0).Length;
            if (o <= 0) return null;
            o += 2;                                   // the opcode
            var entity = data.ReadVarInt(o);
            if (entity.Length <= 0) return null;
            o += entity.Length;
            var kind = data.ReadVarInt(o);
            if (kind.Length <= 0 || kind.Value != 2) return null;
            o += kind.Length;
            var count = data.ReadVarInt(o);
            if (count.Length <= 0 || count.Value is < 1 or > 16) return null;
            o += count.Length;

            long? current = null, max = null;
            for (int i = 0; i < count.Value; i++)
            {
                var id = data.ReadVarInt(o);
                if (id.Length <= 0) return null;
                o += id.Length;
                if (o + 8 > data.Length) return null;
                var value = data.ReadUInt64Le(o);
                o += 8;
                if (value > long.MaxValue) return null;
                if (id.Value == 0) current = (long)value;
                else if (id.Value == 7) max = (long)value;
            }
            return current is null && max is null ? null : new Values(entity.Value, current, max);
        }
    }
}
