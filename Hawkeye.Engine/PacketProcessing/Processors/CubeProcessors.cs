using Hawkeye.Engine.PacketProcessing.Routing;
using Hawkeye.Engine.Services.Alerts;

namespace Hawkeye.Engine.PacketProcessing.Processors
{
    /// <summary>An object came into view (0x3634): a hidden cube starts the "Cube nearby" alert (v0.2.66).</summary>
    [PacketOpcode(PacketOpcodes.ObjectAppeared)]
    public sealed class ObjectAppearedProcessor(CubeWatcher cubes) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (CubeWatcher.ParseAppear(packet.Data) is { } o) cubes.OnObjectAppeared(o.Entity, o.Code);
        }
    }

    /// <summary>An object left view (0x3635).</summary>
    [PacketOpcode(PacketOpcodes.ObjectLeftView)]
    public sealed class ObjectLeftViewProcessor(CubeWatcher cubes) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (CubeWatcher.ParseEntity(packet.Data) is { } e) cubes.OnObjectGone(e);
        }
    }

    /// <summary>An object's opening finished, by anyone (0x363A).</summary>
    [PacketOpcode(PacketOpcodes.ObjectOpened)]
    public sealed class ObjectOpenedProcessor(CubeWatcher cubes) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (CubeWatcher.ParseEntity(packet.Data) is { } e) cubes.OnObjectGone(e);
        }
    }

    /// <summary>An object was used up (0x8D6D).</summary>
    [PacketOpcode(PacketOpcodes.ObjectUsedUp)]
    public sealed class ObjectUsedUpProcessor(CubeWatcher cubes) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (CubeWatcher.ParseEntity(packet.Data) is { } e) cubes.OnObjectGone(e);
        }
    }
}
