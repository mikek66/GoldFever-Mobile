namespace GoldFever.World;

public static partial class Items
{
    private static Dictionary<ItemKind, ItemInfo>? _map;
    private static ItemInfo[]? _byKind;

    private static Dictionary<ItemKind, ItemInfo> Map
        => _map ??= All.ToDictionary(i => i.Kind);

    private static ItemInfo[] ByKind
    {
        get
        {
            if (_byKind != null) return _byKind;
            int max = All.Max(i => (int)i.Kind);
            ItemInfo[] arr = new ItemInfo[max + 1];
            foreach (ItemInfo info in All) arr[(int)info.Kind] = info;
            _byKind = arr;
            return arr;
        }
    }

    public static ItemInfo Get(ItemKind kind) => Map[kind];
    public static ItemInfo Get(int kind) => ByKind[kind];
    public static bool IsLoot(ItemKind k) => !Map[k].IsSupply;
    public static bool IsSupply(ItemKind k) => Map[k].IsSupply;
    public static int SellValue(ItemKind k) => Map[k].IsSupply ? 0 : Map[k].Value;
    public static int BuyPrice(ItemKind k) => Map[k].IsSupply ? Map[k].Value : 0;

    /// <summary>
    /// What the trading post pays for a supply it sold you: the full shelf price, so returning
    /// spare ladders or bread never costs the miner anything.
    /// </summary>
    public static int BuyBackPrice(ItemKind k) => Map[k].IsSupply ? Map[k].Value : 0;
}

public sealed class Inventory
{
    private readonly Dictionary<ItemKind, int> _counts = new();

    public int Capacity { get; set; }

    /// <summary>
    /// Slots in use. Pieces of the same kind stack <see cref="ItemInfo.StackMax"/> to a slot (ten
    /// ores, ten ladders or ceiling supports, five gems), and every extra stack opens one more
    /// slot; bread, TNT, oil, planks and pumps stack one to a slot, artifacts take two.
    /// </summary>
    public int UsedSlots
    {
        get
        {
            int total = 0;
            foreach (KeyValuePair<ItemKind, int> kv in _counts) total += SlotsFor(kv.Key, kv.Value);
            return total;
        }
    }

    public int Count(ItemKind k) => _counts.TryGetValue(k, out int c) ? c : 0;

    public IEnumerable<KeyValuePair<ItemKind, int>> Stacks
        => _counts.Where(kv => kv.Value > 0).OrderBy(kv => (int)kv.Key);

    /// <summary>Slots <paramref name="count"/> pieces of one kind need: one stack's worth each.</summary>
    public static int SlotsFor(ItemKind k, int count)
    {
        if (count <= 0) return 0;
        ItemInfo info = Items.Get(k);
        int perStack = Math.Max(1, info.StackMax);
        return (count + perStack - 1) / perStack * info.Slots;
    }

    /// <summary>
    /// True when <paramref name="n"/> more pieces fit. Pieces that top up a half-full stack cost
    /// nothing, so a full pack can still swallow the rest of an open stack.
    /// </summary>
    public bool CanAdd(ItemKind k, int n = 1)
    {
        if (n <= 0) return true;
        int have = Count(k);
        return UsedSlots - SlotsFor(k, have) + SlotsFor(k, have + n) <= Capacity;
    }

    public bool Add(ItemKind k, int n = 1)
    {
        if (n <= 0 || !CanAdd(k, n)) return false;
        _counts[k] = Count(k) + n;
        return true;
    }

    public bool Remove(ItemKind k, int n = 1)
    {
        if (n <= 0 || Count(k) < n) return false;
        _counts[k] = Count(k) - n;
        return true;
    }

    /// <summary>
    /// Puts a stack back exactly as it was saved. This skips the capacity check on purpose: the
    /// counts come from a pack that was legal when the shift was written, and a full pack has to
    /// come back full (every piece of loot the miner was carrying has to survive the round trip).
    /// </summary>
    public void Restore(ItemKind k, int n)
    {
        if (n <= 0) return;
        _counts[k] = n;
    }

    public int LootCount => _counts.Where(kv => kv.Value > 0 && Items.IsLoot(kv.Key)).Sum(kv => kv.Value);

    public int LootValue()
    {
        int total = 0;
        foreach (KeyValuePair<ItemKind, int> kv in _counts)
            if (kv.Value > 0 && Items.IsLoot(kv.Key)) total += Items.SellValue(kv.Key) * kv.Value;
        return total;
    }

    /// <summary>Sells every piece of loot and returns the cash earned.</summary>
    public int SellAllLoot()
    {
        int total = LootValue();
        foreach (ItemKind k in _counts.Where(kv => kv.Value > 0 && Items.IsLoot(kv.Key)).Select(kv => kv.Key).ToList())
            Remove(k, Count(k));
        return total;
    }

    /// <summary>Drops every piece of loot (used when the miner dies) and returns its value.</summary>
    public int LoseAllLoot()
    {
        int total = LootValue();
        foreach (ItemKind k in _counts.Where(kv => kv.Value > 0 && Items.IsLoot(kv.Key)).Select(kv => kv.Key).ToList())
            Remove(k, Count(k));
        return total;
    }
}

/// <summary>Upgrade tables for the miner's gear.</summary>
public static class Gear
{
    public const int MaxTier = 3;

    public static readonly double[] PickDamage = { 1.0, 1.7, 2.8, 4.6 };
    public static readonly double[] PickEnergy = { 1.05, 0.90, 0.75, 0.60 };
    public static readonly double[] PickCooldown = { 0.46, 0.43, 0.40, 0.37 };
    public static readonly string[] PickSprite = { "pick0", "pick1", "pick2", "pick3" };
    public static readonly string[] PickName = { "Worn Pick", "Iron Pick", "Steel Pick", "Gilded Pick" };
    public static readonly int[] PickCost = { 0, 180, 520, 1250 };
    public static readonly string[] PickDesc =
    {
        "One swing per cell in soft ground; struggles deep down.",
        "1.7 damage per swing and cheaper swings.",
        "2.8 damage per swing. Deep rock yields quickly.",
        "4.6 damage per swing and the cheapest swings of all.",
    };

    public static readonly int[] PackSlots = { 6, 10, 15, 22 };
    public static readonly string[] PackSprite = { "pack0", "pack1", "pack2", "pack3" };
    public static readonly string[] PackName = { "Canvas Satchel", "Field Pack", "Hauler Pack", "Expedition Rig" };
    public static readonly int[] PackCost = { 0, 150, 420, 980 };
    public static readonly string[] PackDesc =
    {
        "6 slots. Ores, ladders and ceiling supports stack ten to a slot, gems five; extra loot stays on the floor.",
        "10 slots.",
        "15 slots.",
        "22 slots.",
    };

    public static readonly double[] LightRadius = { 5.5, 7.2, 9.0, 11.0 };
    public static readonly double[] LightFuel = { 110, 175, 255, 365 };
    public static readonly string[] LightSprite = { "light0", "light1", "light2", "light3" };
    public static readonly string[] LightName = { "Candle", "Oil Lantern", "Head Lamp", "Storm Lantern" };
    public static readonly int[] LightCost = { 0, 200, 480, 1100 };
    public static readonly string[] LightDesc =
    {
        "Lights 5.5 tiles and burns for 110 seconds.",
        "Lights 7.2 tiles and burns for 175 seconds.",
        "Lights 9 tiles and burns for 255 seconds.",
        "Lights 11 tiles and burns for 365 seconds.",
    };

    public static readonly double[] MaxHealth = { 100, 135, 175, 225 };
    public static readonly string[] HealthSprite = { "heart_empty", "heart_half", "heart_full", "heart_gold" };
    public static readonly string[] HealthName = { "Scrawny", "Hardened", "Sturdy", "Unbreakable" };
    public static readonly int[] HealthCost = { 0, 170, 420, 880 };
    public static readonly string[] HealthDesc =
    {
        "100 health. Survives a distant blast.",
        "135 health.",
        "175 health.",
        "225 health.",
    };

    public const int MaxShelterTier = 8; // nine shelters on Sheet8: tier 0..8
    public const int ShelterEnergyPerTier = 6;

    public static readonly string[] ShelterName =
    {
        "Canvas Tent", "Lean-to", "Timber Shack", "Stone Cabin", "Miner's Cottage",
        "Old Storehouse", "Mountain Lodge", "Mine Boss Manor", "Gold Heart Estate",
    };

    public static readonly int[] ShelterCost = { 0, 150, 300, 470, 680, 950, 1300, 1750, 2400 };

    public static readonly string[] ShelterDesc =
    {
        "A dry patch of canvas. Morning energy: 100.",
        "A plank roof and a bedroll. Morning energy: 106.",
        "Walls, a door and a stove. Morning energy: 112.",
        "Stone keeps the damp out. Morning energy: 118.",
        "A proper cottage with a porch. Morning energy: 124.",
        "Two rooms and a warm hearth. Morning energy: 130.",
        "A lodge with a drying room for wet gear. Morning energy: 136.",
        "The mine boss's manor. Morning energy: 142.",
        "A gilded estate on the ridge. Morning energy: 148.",
    };

    public const int ElevatorCost = 480;
    public const int PumpCost = 360;
}
