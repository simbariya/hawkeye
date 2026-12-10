using Hawkeye.Engine.PacketProcessing.Routing;
using Hawkeye.Engine.Services.Checklist;
using Hawkeye.Engine.Services.Odyle;

namespace Hawkeye.Engine.PacketProcessing.Processors
{
    /// <summary>The game's counters list (0x610B, at login/switch): Odyle is entry 1 (<see cref="OdyleParser"/>), Nightmare tickets counter 4 (<see cref="NightmareParser"/>), Daily Dungeon entries counter 101 (v0.2.65).</summary>
    [PacketOpcode(PacketOpcodes.Counters)]
    public sealed class CountersProcessor(OdyleTracker odyle) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (OdyleParser.ParseWithKey(packet.Data) is { } reading)
                odyle.OnReading(reading.Current, reading.Pool, reading.Key, NightmareParser.Parse(packet.Data),
                    NightmareParser.ParseCounter(packet.Data, NightmareParser.DailyDungeonNo));
        }
    }

    /// <summary>One counter changed (0x610C): Odyle spent on a cube (only with Odyle's key), or Nightmare tickets used (counter 4, v0.2.48).</summary>
    [PacketOpcode(PacketOpcodes.CounterUpdate)]
    public sealed class CounterUpdateProcessor(OdyleTracker odyle) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (OdyleParser.ParseUpdate(packet.Data, odyle.OdyleKey) is { } update)
                odyle.OnUpdate(update.Current, update.Pool);
            else if (NightmareParser.ParseUpdate(packet.Data) is { } tickets)
                odyle.OnNightmareUpdate(tickets.Current, tickets.Extra);
            else if (NightmareParser.ParseCounterUpdate(packet.Data, NightmareParser.DailyDungeonNo) is { } dungeon)
                odyle.OnDailyDungeonUpdate(dungeon.Current, dungeon.Extra);
        }
    }
}
