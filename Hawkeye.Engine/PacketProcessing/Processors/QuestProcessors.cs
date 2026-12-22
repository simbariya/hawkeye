using Hawkeye.Engine.PacketProcessing.Routing;
using Hawkeye.Engine.Services.Checklist;
using Hawkeye.Engine.Services.Odyle;

namespace Hawkeye.Engine.PacketProcessing.Processors
{
    /// <summary>
    /// The game's quest counters at a login or switch (0x5683, v0.2.65): the ones a checklist column follows
    /// (<see cref="ChecklistActivities.QuestTracked"/>) wait with the Odyle reading for the character's name.
    /// </summary>
    [PacketOpcode(PacketOpcodes.QuestList)]
    public sealed class QuestListProcessor(OdyleTracker odyle) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (QuestProgressParser.Parse(packet.Data, ChecklistActivities.QuestTracked) is { Count: > 0 } list)
                odyle.OnQuestList(list);
        }
    }

    /// <summary>A quest counter moved (0x5684, e.g. an Odyle gathered): the character you are on.</summary>
    [PacketOpcode(PacketOpcodes.QuestUpdate)]
    public sealed class QuestUpdateProcessor(OdyleTracker odyle) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (QuestProgressParser.Parse(packet.Data, ChecklistActivities.QuestTracked) is { Count: > 0 } list)
                odyle.OnQuestUpdate(list);
        }
    }

    /// <summary>Purchase limits (0x568E, v0.2.72; e.g. Odyle bought from the shop): the ones a checklist column follows.</summary>
    [PacketOpcode(PacketOpcodes.ShopLimits)]
    public sealed class ShopLimitProcessor(OdyleTracker odyle) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (ShopLimitParser.Parse(packet.Data) is { Count: > 0 } limits
                && ShopLimitParser.ToQuests(limits, DateTime.UtcNow) is { Count: > 0 } list)
                odyle.OnGameCounters(list);
        }
    }

    /// <summary>Bound Kinah gained today (0xFFA7, v0.2.74), at each gain: the character you are on.</summary>
    [PacketOpcode(PacketOpcodes.BoundKinah)]
    public sealed class BoundKinahProcessor(OdyleTracker odyle) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (BoundKinahParser.Parse(packet.Data) is { } k) odyle.OnBoundKinah(k.Total, k.AtUtc);
        }
    }

    /// <summary>A morph done (0x8D8B, v0.2.72; e.g. 4 Odyle): its recipe's count this week, if a checklist column follows it.</summary>
    [PacketOpcode(PacketOpcodes.MorphDone)]
    public sealed class MorphDoneProcessor(OdyleTracker odyle) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (MorphParser.ParseDone(packet.Data) is { } done
                && MorphParser.ToQuests([(done.Recipe, MorphParser.DoneCount(done))], DateTime.UtcNow) is { Count: > 0 } list)
                odyle.OnGameCounters(list);
        }
    }

    /// <summary>The morph window's counts (0x8D8F, v0.2.72): the recipes a checklist column follows.</summary>
    [PacketOpcode(PacketOpcodes.MorphCounts)]
    public sealed class MorphCountsProcessor(OdyleTracker odyle) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (MorphParser.ParseCounts(packet.Data) is { } counts
                && MorphParser.ToQuests(counts, DateTime.UtcNow) is { Count: > 0 } list)
                odyle.OnGameCounters(list);
        }
    }
}
