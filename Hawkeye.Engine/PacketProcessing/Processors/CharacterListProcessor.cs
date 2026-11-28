using Hawkeye.Engine.PacketProcessing.Routing;
using Hawkeye.Engine.Services.Checklist;

namespace Hawkeye.Engine.PacketProcessing.Processors
{
    /// <summary>Your characters on the server you log into (0x3626, at login and every switch): rows for the weekly checklist.</summary>
    [PacketOpcode(PacketOpcodes.CharacterList)]
    public sealed class CharacterListProcessor(WeeklyChecklist checklist) : IOpcodeProcessor
    {
        public void Process(Packet packet) => checklist.OnCharacterList(CharacterListParser.Parse(packet.Data));
    }
}
