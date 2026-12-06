using System.Text.Json;
using Hawkeye.Engine.Services.Entity;
using Hawkeye.Engine.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hawkeye.Engine.Services.Pets
{
    /// <summary>A pet on sale in a character's Black Cloud Merchant.</summary>
    public sealed class PetOffer
    {
        public int Listing { get; set; }
        public int ItemId { get; set; }
        /// <summary>The pet it gives; 0 = not known yet (<see cref="PetItems"/>).</summary>
        public int Pet { get; set; }
        public int Tab { get; set; }
        /// <summary>Discount tier as the game sends it: 0 = 10%, 1 = 20%, 2 = 30%, 3 = 50%.</summary>
        public int Tier { get; set; }
        public long ListPrice { get; set; }
        public long Price { get; set; }
        /// <summary>Bought on this character this round (the game shows "Sold Out").</summary>
        public bool Bought { get; set; }
        /// <summary>
        /// Its card in the tab, from 1, and the tab's item count (v0.2.55): the game lays the cards out in listing order, left
        /// to right, top row first (the owner's Pets tab screenshot: 10 of 10 in that order, six on top and four below).
        /// </summary>
        public int Slot { get; set; }
        public int Count { get; set; }
    }

    /// <summary>The pets in one character's Black Cloud Merchant, as last seen (the shop is different on every character).</summary>
    public sealed class CharacterShop
    {
        public string Name { get; set; } = string.Empty;
        /// <summary>When the shop was last opened with Hawkeye running (local time).</summary>
        public DateTime SeenAt { get; set; }
        /// <summary>When that list is replaced by a new one (UTC, on the hour).</summary>
        public DateTime RefreshUtc { get; set; }
        public List<PetOffer> Pets { get; set; } = new();
    }

    /// <summary>What is saved in %AppData%\Hawkeye\pets.json.</summary>
    public sealed class PetData
    {
        public Dictionary<int, PetState> Pets { get; set; } = new();
        /// <summary>When the collection was last read from the game (local time).</summary>
        public DateTime PetsAt { get; set; }
        public List<CharacterShop> Shops { get; set; } = new();
        /// <summary>Shop item: pet, learned from your purchases and your picks (v0.2.54; <see cref="PetItems"/>).</summary>
        public Dictionary<int, int> ItemPets { get; set; } = new();
        /// <summary>Items in <see cref="ItemPets"/> that are your picks, so they can be changed (v0.2.55; null in older files).</summary>
        public List<int>? Picked { get; set; }
    }

    /// <summary>
    /// Pet collection and Black Cloud Merchant (v0.2.53; owner, 2026-12-06: "a pet feature in extras, with an option to turn
    /// notifications on if the BCM shows a pet ... you don't have"). The collection (shared by every character) comes at
    /// each login and zone change; a character's shop only when its tabs are opened. Raises <see cref="NeededPetOffered"/>
    /// when an opened tab has a pet below level 3 that this character has not bought, once per pet per shop round.
    /// Names come from <see cref="PetCatalog"/> (v0.2.54); which pet a shop item gives from <see cref="PetItems"/>, a
    /// purchase (the souls message right after it names the pet) or the user's pick.
    /// </summary>
    public sealed class PetTracker
    {
        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

        /// <summary>A purchase's souls message comes within this time of the purchase.</summary>
        private static readonly TimeSpan BuyWindow = TimeSpan.FromSeconds(5);
        private (int Item, DateTime At)? lastBuy;

        private readonly EntityTracker entities;
        private readonly ILogger logger;
        private readonly string path;
        private readonly Func<DateTime> now;
        private readonly Lock gate = new();
        private readonly HashSet<string> alerted = new();
        private PetData data;

        public event EventHandler? Changed;

        /// <summary>A tab just opened shows pets you still need: character name and those pets. Off the packet thread.</summary>
        public event Action<string, IReadOnlyList<PetOffer>>? NeededPetOffered;

        public PetTracker(EntityTracker entities, ILogger<PetTracker> logger)
            : this(entities, Path.Combine(SettingsService.DataDirectory, "pets.json"), logger, null) { }

        public PetTracker(EntityTracker entities, string path, ILogger? logger = null, Func<DateTime>? clock = null)
        {
            this.entities = entities;
            this.path = path;
            this.logger = logger ?? NullLogger.Instance;
            now = clock ?? (() => DateTime.Now);
            data = Load();
            entities.CurrentUserNamed += OnNamed;
            // 0.2.54 learned links only from picks or purchases and kept no record of which: all count as picks (changeable).
            data.Picked ??= data.ItemPets.Keys.ToList();
            // A link checked since (PetItems.Checked) replaces an old pick of the same item.
            foreach (int item in data.Picked.Where(PetItems.Checked.ContainsKey).ToList())
            {
                data.Picked.Remove(item);
                data.ItemPets.Remove(item);
            }
            // Offers saved by an older version (0.2.53 linked items by a formula that is wrong above pet 1103) relinked now.
            foreach (var item in data.Shops.SelectMany(s => s.Pets).Select(o => o.ItemId).Distinct().ToList()) Relink(item);
            // Saved before cards were numbered (0.2.54): a whole Pets tab (all ten cards are pets) can be numbered now.
            foreach (var shop in data.Shops)
            {
                var tab = shop.Pets.Where(o => o.Tab == PetParser.TabPets).ToList();
                if (tab.Count != 10 || tab.Any(o => o.Slot != 0)) continue;
                int i = 0;
                foreach (var o in tab.OrderBy(o => (uint)o.Listing)) { o.Slot = ++i; o.Count = 10; }
            }
        }

        /// <summary>
        /// The shop tab opened last: whose shop, which tab, when (UTC). Also refreshed by a purchase (the shop is still open).
        /// The game sends nothing when the shop closes, so the card labels (v0.2.56) time out from this.
        /// </summary>
        public (string Shop, int Tab, DateTime AtUtc)? LastTab { get; private set; }

        public IReadOnlyDictionary<int, PetState> Pets { get { lock (gate) return new Dictionary<int, PetState>(data.Pets); } }
        public DateTime PetsAt { get { lock (gate) return data.PetsAt; } }

        public IReadOnlyList<CharacterShop> Shops
        {
            get
            {
                lock (gate) return data.Shops.Select(s => new CharacterShop
                {
                    Name = s.Name, SeenAt = s.SeenAt, RefreshUtc = s.RefreshUtc,
                    Pets = s.Pets.Select(Copy).ToList(),
                }).ToList();
            }
        }

        /// <summary>The pet's English name (<see cref="PetCatalog"/>), or "Pet n" for one not in it.</summary>
        public static string NameOf(int pet) => PetCatalog.All.TryGetValue(pet, out var p) ? p.Name : $"Pet {pet}";

        /// <summary>The pet a shop item gives: learned, else <see cref="PetItems.Known"/>; 0 when unknown.</summary>
        public int PetForItem(int item)
        {
            lock (gate) if (data.ItemPets.TryGetValue(item, out int pet)) return pet;
            return PetItems.Known(item) ?? 0;
        }

        /// <summary>The user says which pet a shop item gives (Extras > Pets). Pet 0 forgets the pick.</summary>
        public void Teach(int item, int pet)
        {
            lock (gate)
            {
                data.Picked ??= new();
                data.Picked.Remove(item);
                if (pet == 0) data.ItemPets.Remove(item);
                else
                {
                    data.ItemPets[item] = pet;
                    data.Picked.Add(item);
                }
                Relink(item);
            }
            logger.LogInformation("[PETS] item {Item} is pet {Pet} (picked)", item, pet);
            Saved();
        }

        // Every saved offer of this item takes the item's current pet (call inside the lock).
        private void Relink(int item)
        {
            int pet = data.ItemPets.TryGetValue(item, out int p) ? p : PetItems.Known(item) ?? 0;
            foreach (var o in data.Shops.SelectMany(s => s.Pets).Where(o => o.ItemId == item)) o.Pet = pet;
        }

        /// <summary>This item's pet is your pick (changeable), not from the table or a purchase.</summary>
        public bool IsPicked(int item)
        {
            lock (gate) return data.Picked?.Contains(item) == true;
        }

        /// <summary>A pet you still need: not owned, or below level 3. False for an unknown pet (0).</summary>
        public bool Needs(int pet)
        {
            if (pet == 0) return false;
            lock (gate) return !data.Pets.TryGetValue(pet, out var s) || s.Level < 3;
        }

        public PetState StateOf(int pet)
        {
            lock (gate) return data.Pets.TryGetValue(pet, out var s) ? s : default;
        }

        public void OnCollection(Dictionary<int, PetState> pets)
        {
            lock (gate)
            {
                data.Pets = pets;
                data.PetsAt = now();
            }
            logger.LogInformation("[PETS] collection: {Count} pets, {Max} at level 3", pets.Count, pets.Values.Count(p => p.Level >= 3));
            Saved();
        }

        /// <summary>Souls added; right after a shop purchase this also tells which pet that item gives.</summary>
        public void OnSoulsAdded(IReadOnlyList<(int Pet, int Value)> pairs)
        {
            if (pairs.Count == 1)
                lock (gate)
                    if (lastBuy is { } buy && now() - buy.At <= BuyWindow && PetItems.IsPetItem(buy.Item))
                    {
                        lastBuy = null;
                        data.Picked?.Remove(buy.Item);   // the game's word beats a pick
                        if (!data.ItemPets.TryGetValue(buy.Item, out int old) || old != pairs[0].Pet)
                        {
                            data.ItemPets[buy.Item] = pairs[0].Pet;
                            Relink(buy.Item);
                            logger.LogInformation("[PETS] item {Item} is pet {Pet} (learned from a purchase)", buy.Item, pairs[0].Pet);
                        }
                    }
            Apply(pairs, (s, v) => s with { Souls = s.Souls + v }, "+{0} souls");
        }

        public void OnSoulsNow(IEnumerable<(int Pet, int Value)> pairs) => Apply(pairs, (s, v) => s with { Souls = v }, "{0} souls now");
        public void OnLevels(IEnumerable<(int Pet, int Value)> pairs) => Apply(pairs, (s, v) => s with { Level = Math.Clamp(v, 0, 3) }, "level {0} now");

        private void Apply(IEnumerable<(int Pet, int Value)> pairs, Func<PetState, int, PetState> change, string what)
        {
            bool any = false;
            lock (gate)
                foreach (var (pet, value) in pairs)
                {
                    var s = data.Pets.TryGetValue(pet, out var old) ? old : new PetState(1, 0);
                    data.Pets[pet] = change(s, value);
                    logger.LogInformation("[PETS] pet {Pet}: " + what.Replace("{0}", "{Value}"), pet, value);
                    any = true;
                }
            if (any) Saved();
        }

        /// <summary>The character the shop belongs to: the one you are on ("?" until the game names it).</summary>
        private string ShopOwner()
        {
            var name = entities.CurrentUserName;
            return string.IsNullOrEmpty(name) || name.StartsWith("Player_") ? "?" : name;
        }

        /// <summary>A shop was opened this run before the game named you (Hawkeye started mid-game).</summary>
        private bool unnamedThisRun;

        /// <summary>
        /// The game names you (v0.2.57; owner: "im on ranger and it says new list not checked": Hawkeye was restarted
        /// for an update, so the shop he opened went to "Unknown character"): a shop opened this run under "?" is yours.
        /// </summary>
        private void OnNamed(string name)
        {
            lock (gate)
            {
                if (!unnamedThisRun || data.Shops.FirstOrDefault(s => s.Name == "?") is not { } unknown) return;
                unnamedThisRun = false;
                var mine = data.Shops.FirstOrDefault(s => s.Name == name);
                if (mine is null) unknown.Name = name;
                else
                {
                    if (unknown.RefreshUtc > mine.RefreshUtc) mine.Pets = unknown.Pets;
                    else if (unknown.RefreshUtc == mine.RefreshUtc)
                    {
                        var tabs = unknown.Pets.Select(o => o.Tab).ToHashSet();
                        mine.Pets.RemoveAll(o => tabs.Contains(o.Tab));
                        mine.Pets.AddRange(unknown.Pets);
                    }
                    if (unknown.RefreshUtc >= mine.RefreshUtc)
                    {
                        mine.RefreshUtc = unknown.RefreshUtc;
                        if (unknown.SeenAt > mine.SeenAt) mine.SeenAt = unknown.SeenAt;
                    }
                    data.Shops.Remove(unknown);
                }
                if (LastTab is { Shop: "?" } open) LastTab = open with { Shop = name };
            }
            logger.LogInformation("[PETS] the shop opened before you were named is {Name}'s", name);
            Saved();
        }

        public void OnShopTab(ShopTab tab)
        {
            var name = ShopOwner();
            if (name == "?") unnamedThisRun = true;
            var needed = new List<PetOffer>();
            lock (gate)
            {
                var shop = data.Shops.FirstOrDefault(s => s.Name == name);
                if (shop is null) data.Shops.Add(shop = new CharacterShop { Name = name });
                if (shop.RefreshUtc != tab.RefreshUtc) shop.Pets.Clear();
                shop.RefreshUtc = tab.RefreshUtc;
                shop.SeenAt = now();
                var bought = shop.Pets.Where(o => o.Bought).Select(o => o.Listing).ToHashSet();
                shop.Pets.RemoveAll(o => o.Tab == tab.Tab);
                foreach (var item in tab.Items)
                {
                    if (!PetItems.IsPetItem(item.ItemId)) continue;
                    int pet = data.ItemPets.TryGetValue(item.ItemId, out int learned) ? learned : PetItems.Known(item.ItemId) ?? 0;
                    var offer = new PetOffer
                    {
                        Listing = item.Listing, ItemId = item.ItemId, Pet = pet, Tab = tab.Tab, Tier = item.Tier,
                        ListPrice = item.ListPrice, Price = item.Price, Bought = bought.Contains(item.Listing),
                        Slot = 1 + tab.Items.Count(x => (uint)x.Listing < (uint)item.Listing), Count = tab.Items.Count,
                    };
                    shop.Pets.Add(offer);
                    bool need = pet != 0 && (!data.Pets.TryGetValue(pet, out var s) || s.Level < 3);
                    if (need && !offer.Bought && alerted.Add($"{name}|{tab.RefreshUtc:O}|{item.Listing}")) needed.Add(Copy(offer));
                }
            }
            LastTab = (name, tab.Tab, now().ToUniversalTime());
            logger.LogInformation("[PETS] {Name}: shop tab {Tab:X2}, {Count} items, {Needed} pets you need", name, tab.Tab, tab.Items.Count, needed.Count);
            Saved();
            if (needed.Count > 0) ThreadPool.QueueUserWorkItem(_ => NeededPetOffered?.Invoke(name, needed));
        }

        public void OnPurchase(int tab, int listing)
        {
            var name = ShopOwner();
            lock (gate)
            {
                var offer = data.Shops.FirstOrDefault(s => s.Name == name)?.Pets.FirstOrDefault(o => o.Listing == listing && o.Tab == tab);
                if (offer is null) return;
                offer.Bought = true;
                lastBuy = (offer.ItemId, now());
                if (LastTab is { } open && open.Shop == name) LastTab = open with { AtUtc = now().ToUniversalTime() };
            }
            logger.LogInformation("[PETS] {Name}: bought shop item {Listing}", name, listing);
            Saved();
        }

        private void Saved()
        {
            QueueSave();
            ThreadPool.QueueUserWorkItem(_ => Changed?.Invoke(this, EventArgs.Empty));
        }

        private PetData Load()
        {
            try
            {
                return File.Exists(path) ? JsonSerializer.Deserialize<PetData>(File.ReadAllText(path), Json) ?? new() : new();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not read {Path}; starting with no pets", path);
                return new();
            }
        }

        private readonly Lock saveGate = new();
        private Task lastSave = Task.CompletedTask;

        private void QueueSave()
        {
            lock (saveGate) lastSave = lastSave.ContinueWith(_ => Save(), TaskScheduler.Default);
        }

        /// <summary>Waits until the latest save has been written (call before the app exits).</summary>
        public Task FlushAsync()
        {
            lock (saveGate) return lastSave;
        }

        // Writes the LATEST data, one save at a time (same scheme as OdyleTracker.Save).
        private void Save()
        {
            try
            {
                string text;
                lock (gate) text = JsonSerializer.Serialize(data, Json);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, text);
                File.Move(tmp, path, overwrite: true);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not save {Path}", path);
            }
        }

        private static PetOffer Copy(PetOffer o) => new()
        {
            Listing = o.Listing, ItemId = o.ItemId, Pet = o.Pet, Tab = o.Tab, Tier = o.Tier,
            ListPrice = o.ListPrice, Price = o.Price, Bought = o.Bought, Slot = o.Slot, Count = o.Count,
        };
    }
}
