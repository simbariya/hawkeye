using Hawkeye.Engine.Services.Entity;
using Hawkeye.Engine.Services.Pets;

namespace Hawkeye.Tests;

/// <summary>
/// Pets and the Black Cloud Merchant (v0.2.53; owner, 2026-12-06: "a pet feature in extras, with an option to turn
/// notifications on if the BCM shows a pet ... you don't have"). Real messages from the owner's recording (no names in
/// them): his shop's Pets tab, checked against his screenshot, and the two purchases that tied shop items to pets.
/// </summary>
public sealed class PetTests : IDisposable
{
    // The Pets tab as opened 2026-12-06 14:37: ten pets at 100,000 less 10 to 50% (screenshot: four at 90,000, three at
    // 80,000, two at 70,000, one at 50,000), list refreshing at 15:00 UTC. Three items have the odd extra byte before them.
    private const string PetsTab =
        "EB029156680A36D50100E0CADF1F0100000000000000025DA08601000000000070110100000000007514D501009BCADF1F0100000000000000005DA086010000000000905F0100000000007CD501000FCBDF1F0100000000000000035DA08601000000000050C300000000000010D5010097CADF1F0100000000000000005DA086010000000000905F010000000000D1D4010051CADF1F0100000000000000015DA08601000000000080380100000000007570D50100D0CADF1F0100000000000000015DA08601000000000080380100000000001FD50100A6CADF1F0100000000000000025DA086010000000000701101000000000050D50100B2CADF1F0100000000000000005DA086010000000000905F010000000000F7D401007BCADF1F0100000000000000005DA086010000000000905F01000000000005E6D401006ACADF1F0100000000000000015DA08601000000000080380100000000008075DE4BA201000000000000";

    private readonly string path = Path.Combine(Path.GetTempPath(), $"hawkeye-pets-{Guid.NewGuid():N}.json");

    public void Dispose() { if (File.Exists(path)) File.Delete(path); }

    private static byte[] Hex(string h) => Convert.FromHexString(h);

    /// <summary>A collection message in the game's layout: [len][op][4 bytes][varint n] n x (pet, pet, level), [varint m] m x (pet, souls).</summary>
    private static byte[] Collection(params (int Pet, int Level, int Souls)[] pets)
    {
        var b = new List<byte> { 0xD3, 0x2D, 0x00, 0x90, 0xE5, 0x04, 0x00, 0x00 };
        void Varint(int v) { while (v >= 0x80) { b.Add((byte)(v | 0x80)); v >>= 7; } b.Add((byte)v); }
        Varint(pets.Length);
        foreach (var p in pets) { b.AddRange(BitConverter.GetBytes(p.Pet)); b.AddRange(BitConverter.GetBytes(p.Pet)); b.AddRange(BitConverter.GetBytes(p.Level)); }
        Varint(pets.Length);
        foreach (var p in pets) { b.AddRange(BitConverter.GetBytes(p.Pet)); b.AddRange(BitConverter.GetBytes(p.Souls)); }
        b.AddRange(new byte[20]);
        return b.ToArray();
    }

    [Fact]
    public void TheShopsPetsTab_ReadsAsTheScreenshotShowed()
    {
        var tab = PetParser.ParseShop(Hex(PetsTab))!;

        Assert.Equal(PetParser.TabPets, tab.Tab);
        Assert.Equal(10, tab.Items.Count);
        Assert.All(tab.Items, i => Assert.Equal(100_000, i.ListPrice));
        Assert.Equal(new long[] { 50_000, 70_000, 70_000, 80_000, 80_000, 80_000, 90_000, 90_000, 90_000, 90_000 },
            tab.Items.Select(i => i.Price).Order());
        Assert.Equal(new DateTime(2026, 12, 6, 15, 0, 0, DateTimeKind.Utc), tab.RefreshUtc);
        Assert.All(tab.Items, i => Assert.True(PetItems.IsPetItem(i.ItemId)));
        // The screenshot's names: every item of this tab is now known.
        Assert.Equal(["Drana Mutant", "Drana Swarm", "Elite Guardite", "Elite Ursus", "Lesser Wind Spirit", "Pino Worker",
                      "Pretor Veil Administrator", "Spirit King's Bodyguard Warrior", "Starturtle", "Varg Berserker"],
            tab.Items.Select(i => PetTracker.NameOf(PetItems.Known(i.ItemId)!.Value)).Order());
        var guardite = tab.Items.Single(i => PetItems.Known(i.ItemId) == 1206);
        Assert.Equal(50_000, guardite.Price);                    // "Elite Guard..." at 50,000 in the screenshot
    }

    [Fact]
    public void ShopItemNumbers_FollowPetNumbersOnlyForTheOlderPets()
    {
        Assert.Equal(1093, PetItems.Known(534_760_092));   // Phantasmal Lakshmi: bought, then +5 souls to pet 1093
        Assert.Equal(1082, PetItems.Known(534_760_081));   // bought, then +5 souls to pet 1082
        Assert.Equal(1048, PetItems.Known(534_760_047));   // below Pretor Veil (1103): the same number, by rule
        Assert.Equal(1159, PetItems.Known(534_760_110));   // Parasite Swarm (the owner: "pet 1111 is Parasite Swarmer")
        Assert.Equal(1170, PetItems.Known(534_760_143));   // Kerubian, maxed: not "1144 at 24/75"
        Assert.Equal(1116, PetItems.Known(534_760_023));   // 1024 is no pet: it is 1116, learned from the owner's purchase (v0.2.66)
        Assert.Null(PetItems.Known(534_760_196));          // above 1103 and not linked yet (seen in a shop 2026-12-10)
        Assert.False(PetItems.IsPetItem(535_810_078));     // a Special tab item that is not a pet
        Assert.Equal(200, PetCatalog.All.Count);
    }

    [Fact]
    public void TheCollection_ReadsLevelsAndSouls()
    {
        var pets = PetParser.ParseCollection(Collection((1002, 3, 0), (1093, 2, 73), (1160, 1, 20)))!;

        Assert.Equal(3, pets.Count);
        Assert.Equal(new PetState(2, 73), pets[1093]);
        Assert.Equal(new PetState(1, 20), pets[1160]);
        Assert.Equal(new PetState(3, 0), pets[1002]);
    }

    [Fact]
    public void APurchase_AddsSouls_AndALevelUpSetsTheLevel()
    {
        Assert.Equal([(1082, 5)], PetParser.ParsePairs(Hex("0F0D90013A04000005000000")));
        Assert.Equal([(1093, 3)], PetParser.ParseLevels(Hex("1110900000014504000003000000")));
        Assert.Equal((0x68, 0x1D50B), PetParser.ParsePurchase(Hex("0D95560000680BD50100")));

        var t = new PetTracker(new EntityTracker(), path);
        t.OnCollection(PetParser.ParseCollection(Collection((1082, 2, 15), (1093, 2, 73)))!);
        t.OnSoulsAdded(PetParser.ParsePairs(Hex("0F0D90013A04000005000000")));
        t.OnLevels(PetParser.ParseLevels(Hex("1110900000014504000003000000")));

        Assert.Equal(new PetState(2, 20), t.StateOf(1082));
        Assert.Equal(3, t.StateOf(1093).Level);
        Assert.False(t.Needs(1093));
        Assert.True(t.Needs(1082));
    }

    [Fact]
    public void OpeningATab_AlertsOncePerRound_ForPetsYouStillNeed()
    {
        var t = new PetTracker(new EntityTracker(), path);
        // Pretor Veil (1103) at level 2; 1092 already at level 3; the rest of the tab not in the collection (not owned).
        t.OnCollection(PetParser.ParseCollection(Collection((1103, 2, 35), (1092, 3, 0)))!);
        var alerts = new List<IReadOnlyList<PetOffer>>();
        using var got = new ManualResetEventSlim();
        t.NeededPetOffered += (_, list) => { lock (alerts) alerts.Add(list); got.Set(); };

        var tab = PetParser.ParseShop(Hex(PetsTab))!;
        t.OnShopTab(tab);
        Assert.True(got.Wait(2000));
        Assert.Equal(9, alerts.Single().Count);                  // all but 1092
        Assert.Contains(alerts.Single(), o => o.Pet == 1103 && o.Price == 70_000);
        Assert.DoesNotContain(alerts.Single(), o => o.Pet == 1092);

        got.Reset();
        t.OnShopTab(tab);                                        // the same tab again, same round: no second alert
        Assert.False(got.Wait(300));

        var shop = t.Shops.Single();
        Assert.Equal(10, shop.Pets.Count);
        Assert.Equal(tab.RefreshUtc, shop.RefreshUtc);
    }

    [Fact]
    public void APurchase_TeachesWhichPetTheItemGives_AndItIsKept()
    {
        var t = new PetTracker(new EntityTracker(), path);
        var tab = PetParser.ParseShop(Hex(PetsTab))!;
        t.OnShopTab(tab);
        var first = tab.Items[0];                                // item 534,760,160
        t.Teach(first.ItemId, 1002);                             // a wrong pick...
        Assert.Equal(1002, t.Shops.Single().Pets.Single(o => o.Listing == first.Listing).Pet);

        t.OnPurchase(tab.Tab, first.Listing);                    // ...then a purchase: the souls go to Drana Swarm
        t.OnSoulsAdded([(1129, 5)]);
        t.FlushAsync().Wait(2000);

        var again = new PetTracker(new EntityTracker(), path);
        var offer = again.Shops.Single().Pets.Single(o => o.Listing == first.Listing);
        Assert.True(offer.Bought);
        Assert.Equal(1129, offer.Pet);
        Assert.Equal(1129, again.PetForItem(first.ItemId));
        Assert.Equal("Drana Swarm", PetTracker.NameOf(1129));
    }

    [Fact]
    public void CardsAreNumberedInTheGamesOrder_AsTheScreenshotShowed()
    {
        // Screenshot, top row: Varg Berserker, Elite Ursus, Starturtle, Pino Worker, Lesser Wind Spirit, Pretor Veil;
        // bottom row: Drana Swarm, Drana Mutant, Spirit King's Bodyguard Warrior, Elite Guardite (listing order).
        var t = new PetTracker(new EntityTracker(), path);
        t.OnShopTab(PetParser.ParseShop(Hex(PetsTab))!);
        var bySlot = t.Shops.Single().Pets.OrderBy(o => o.Slot).Select(o => o.Pet).ToList();

        Assert.Equal([1018, 1043, 1060, 1088, 1092, 1103, 1129, 1179, 1178, 1206], bySlot);
        Assert.All(t.Shops.Single().Pets, o => Assert.Equal(10, o.Count));
    }

    [Fact]
    public void AShopOpenedBeforeYouAreNamed_BecomesYoursWhenTheGameNamesYou()
    {
        // Owner: "im on ranger and it says new list not checked" (Hawkeye restarted mid-game for an update).
        var entities = new EntityTracker();
        var t = new PetTracker(entities, path);
        var tab = PetParser.ParseShop(Hex(PetsTab))!;
        t.OnShopTab(tab);
        Assert.Equal("?", t.Shops.Single().Name);

        entities.SetSessionPlayerName(12526, "Ranger", 0, isUser: true);   // a zone change names you

        var shop = t.Shops.Single();
        Assert.Equal("Ranger", shop.Name);
        Assert.Equal(10, shop.Pets.Count);
        Assert.Equal("Ranger", t.LastTab!.Value.Shop);
    }

    [Fact]
    public void TheTabOpenedLast_IsKnownForTheCardLabels_AndAPurchaseKeepsItOpen()
    {
        var clock = new DateTime(2026, 12, 6, 16, 56, 40, DateTimeKind.Local);
        var t = new PetTracker(new EntityTracker(), path, clock: () => clock);
        Assert.Null(t.LastTab);

        var tab = PetParser.ParseShop(Hex(PetsTab))!;
        t.OnShopTab(tab);
        Assert.Equal(("?", PetParser.TabPets, clock.ToUniversalTime()), t.LastTab);

        clock = clock.AddSeconds(25);                             // a purchase 25 s later: the shop is still open
        t.OnPurchase(tab.Tab, tab.Items[0].Listing);
        Assert.Equal(clock.ToUniversalTime(), t.LastTab!.Value.AtUtc);
    }

    [Fact]
    public void APick_CanBeChangedOrCleared_AndACheckedLinkReplacesAnOldPick()
    {
        var t = new PetTracker(new EntityTracker(), path);
        t.Teach(534_760_196, 1135);
        Assert.True(t.IsPicked(534_760_196));
        t.Teach(534_760_196, 1217);                              // changed
        Assert.Equal(1217, t.PetForItem(534_760_196));
        t.Teach(534_760_196, 0);                                 // cleared
        Assert.False(t.IsPicked(534_760_196));
        Assert.Equal(0, t.PetForItem(534_760_196));

        t.Teach(534_760_187, 1135);                              // the owner's wrong pick (Ashen Dionae)...
        t.FlushAsync().Wait(2000);
        var again = new PetTracker(new EntityTracker(), path);   // ...gives way to the checked link on the next start
        Assert.Equal(1217, again.PetForItem(534_760_187));       // Congealed Drana
        Assert.False(again.IsPicked(534_760_187));
    }

    [Fact]
    public void AnUnknownShopPet_IsListedButNeverAlerted_UntilPicked()
    {
        var t = new PetTracker(new EntityTracker(), path);
        t.OnCollection(PetParser.ParseCollection(Collection((1103, 2, 35)))!);
        // The Pets tab with Pretor Veil's item renumbered to 534,760,196: not known.
        var tab = PetParser.ParseShop(Hex(PetsTab))!;
        var items = tab.Items.Select(i => i.ItemId == 534_760_102 ? i with { ItemId = 534_760_196 } : i).ToList();
        var renumbered = tab with { Items = items };
        var alerts = new List<IReadOnlyList<PetOffer>>();
        using var got = new ManualResetEventSlim();
        t.NeededPetOffered += (_, list) => { lock (alerts) alerts.Add(list); got.Set(); };

        t.OnShopTab(renumbered);
        Assert.True(got.Wait(2000));
        Assert.DoesNotContain(alerts.Single(), o => o.ItemId == 534_760_196);
        Assert.Equal(0, t.Shops.Single().Pets.Single(o => o.ItemId == 534_760_196).Pet);
        Assert.False(t.Needs(0));

        t.Teach(534_760_196, 1103);
        Assert.Equal(1103, t.Shops.Single().Pets.Single(o => o.ItemId == 534_760_196).Pet);
    }
}
