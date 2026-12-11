using Hawkeye.Engine.PacketProcessing.Routing;
using Hawkeye.Engine.Services.Checklist;
using Hawkeye.Engine.Services.Odyle;

namespace Hawkeye.Engine.PacketProcessing.Processors
{
    /// <summary>The Daily Duty board (0x8D1C, v0.2.68): fills the checklist's Daily Duty column with the count done today.</summary>
    /// <remarks>Through <see cref="OdyleTracker.OnDailyDutyBoard"/>, which knows whose board it is (it comes before the name at a login).</remarks>
    [PacketOpcode(PacketOpcodes.DailyDutyBoard)]
    public sealed class DailyDutyProcessor(OdyleTracker odyle) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (DailyDutyParser.Parse(packet.Data) is { } board) odyle.OnDailyDutyBoard(board);
        }
    }
}
