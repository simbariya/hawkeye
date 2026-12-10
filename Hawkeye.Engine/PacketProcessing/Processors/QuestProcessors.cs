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
}
