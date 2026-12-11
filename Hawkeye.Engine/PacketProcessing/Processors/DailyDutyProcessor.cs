using Hawkeye.Engine.PacketProcessing.Routing;
using Hawkeye.Engine.Services.Checklist;
using Hawkeye.Engine.Services.Entity;
using Microsoft.Extensions.Logging;

namespace Hawkeye.Engine.PacketProcessing.Processors
{
    /// <summary>The Daily Duty board (0x8D1C, v0.2.68): fills the checklist's Daily Duty column with the count done today.</summary>
    [PacketOpcode(PacketOpcodes.DailyDutyBoard)]
    public sealed class DailyDutyProcessor(EntityTracker entities, WeeklyChecklist checklist, ILogger<DailyDutyProcessor> logger) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (DailyDutyParser.Parse(packet.Data) is not { } board) return;
            var name = entities.CurrentUserName;
            if (string.IsNullOrEmpty(name))
                logger.LogInformation("[DUTY] {Done} done: not counted (you are not named yet)", board.Done);
            else
                checklist.OnGameDailyDuty(name, board.Done, board.ExpiresUtc);
        }
    }
}
