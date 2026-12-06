using Hawkeye.Engine.PacketProcessing.Routing;
using Hawkeye.Engine.Services.Pets;

namespace Hawkeye.Engine.PacketProcessing.Processors
{
    /// <summary>Your pet collection (0x9000, at login and every zone change; v0.2.53). Layouts: <see cref="PetParser"/>.</summary>
    [PacketOpcode(PacketOpcodes.PetCollection)]
    public sealed class PetCollectionProcessor(PetTracker pets) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            if (PetParser.ParseCollection(packet.Data) is { Count: > 0 } collection) pets.OnCollection(collection);
        }
    }

    /// <summary>Souls gained (0x900D, e.g. +5 from a purchase), souls now (0x900E) and level now (0x9010).</summary>
    [PacketOpcode(PacketOpcodes.PetSoulsGained)]
    [PacketOpcode(PacketOpcodes.PetSoulsNow)]
    [PacketOpcode(PacketOpcodes.PetLevel)]
    public sealed class PetUpdateProcessor(PetTracker pets) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            var d = packet.Data;
            int p = 0;
            while (p < d.Length && (d[p] & 0x80) != 0) p++;
            if (p + 3 > d.Length) return;
            int op = d[p + 1] | (d[p + 2] << 8);
            switch (op)
            {
                case PacketOpcodes.PetSoulsGained: pets.OnSoulsAdded(PetParser.ParsePairs(d)); break;
                case PacketOpcodes.PetSoulsNow: pets.OnSoulsNow(PetParser.ParsePairs(d)); break;
                case PacketOpcodes.PetLevel: pets.OnLevels(PetParser.ParseLevels(d)); break;
            }
        }
    }

    /// <summary>A Black Cloud Merchant tab was opened (0x5691) or an item bought from it (0x5695).</summary>
    [PacketOpcode(PacketOpcodes.ShopTab)]
    [PacketOpcode(PacketOpcodes.ShopBought)]
    public sealed class ShopProcessor(PetTracker pets) : IOpcodeProcessor
    {
        public void Process(Packet packet)
        {
            var d = packet.Data;
            int p = 0;
            while (p < d.Length && (d[p] & 0x80) != 0) p++;
            if (p + 3 > d.Length) return;
            int op = d[p + 1] | (d[p + 2] << 8);
            if (op == PacketOpcodes.ShopTab)
            {
                if (PetParser.ParseShop(d) is { } tab) pets.OnShopTab(tab);
            }
            else if (PetParser.ParsePurchase(d) is { } bought) pets.OnPurchase(bought.Tab, bought.Listing);
        }
    }
}
