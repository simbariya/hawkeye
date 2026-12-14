using Hawkeye.Engine.PacketProcessing.Routing;
using Hawkeye.Engine.Services.Checklist;
using Hawkeye.Engine.Services.Entity;
using Microsoft.Extensions.Logging;

namespace Hawkeye.Engine.PacketProcessing.Processors
{
    /// <summary>The Abyss Supply Requests board (0xE256, v0.2.65): learns which tab id is Emergency and which Weekly.</summary>
    [PacketOpcode(PacketOpcodes.SupplyBoard)]
    public sealed class SupplyBoardProcessor(SupplyBoard board) : IOpcodeProcessor
    {
        public void Process(Packet packet) => board.OnBoard(SupplyRequestParser.ParseBoard(packet.Data));
    }

    /// <summary>A full supply card's reward (0xE23F): +1 on the checklist's daily or weekly Supply Requests of the character you are on.</summary>
    [PacketOpcode(PacketOpcodes.SupplyReward)]
    public sealed class SupplyRewardProcessor(SupplyBoard board, EntityTracker entities, WeeklyChecklist checklist, ILogger<SupplyRewardProcessor> logger) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (SupplyRequestParser.ParseReward(packet.Data) is not { } reward) return;
            var name = entities.CurrentUserName;
            if (!string.IsNullOrEmpty(name) && board.ColumnFor(reward.Tab, reward.Card, name) is { } column)
                checklist.OnGameDelivered(name, column);
            else
                logger.LogInformation("[SUPPLY] full card {Card} on tab {Tab}: not counted ({Why})", reward.Card, reward.Tab,
                    !board.Known ? "no board seen yet: change zone once" : string.IsNullOrEmpty(name) ? "you are not named yet" : "not a daily or weekly tab, or counted already");
        }
    }
}
