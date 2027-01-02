using GoldFever.Core;

namespace GoldFever.World;

public enum ItemKind : byte
{
    Bread = 0,
    TNT = 1,
    Timber = 2,
    Oil = 3,
    Coal = 4,
    Copper = 5,
    Silver = 6,
    Gold = 7,
    Ruby = 8,
    Emerald = 9,
    Sapphire = 10,
    Amethyst = 11,
    Diamond = 12,
    Key = 13,
    StolenDiamonds = 14,
    Lantern = 15,
    Ladder = 16,
    Bridge = 17,
    Pump = 18,
    // epic treasures (Sheet10): the deeper half of the mine, richer the deeper they lie
    GoldBullion = 19,
    SilverIngots = 20,
    GoldCoins = 21,
    GoldSack = 22,
    Strongbox = 23,
    TreasureMap = 24,
    BrassCompass = 25,
    PocketWatch = 26,
    GoldenGoblet = 27,
    JeweledNecklace = 28,
    RoyalCrown = 29,
    JeweledChest = 30,
    ElevatorShaft = 31,
}

public sealed class ItemInfo
{
    public required ItemKind Kind { get; init; }
    public required string Name { get; init; }
    public required int Value { get; init; }       // buy price for supplies, sell price for loot
    public required int Slots { get; init; }
    /// <summary>Pieces that share one stack: a stack of them costs the item's <see cref="Slots"/> once.</summary>
    public int StackMax { get; init; } = 1;
    public required bool IsSupply { get; init; }
    public required int MinDepth { get; init; }    // depth (tiles) where it starts appearing
    public required string[] Sprites { get; init; }
    public required string Icon { get; init; }
    public required string Description { get; init; }
    public required (byte r, byte g, byte b) Tint { get; init; }
    public double Weight { get; init; } = 1;       // relative spawn weight
    /// <summary>True for the Sheet10 epic treasures, which only lie in the deep half of the mine.</summary>
    public bool Epic { get; init; }
}

/// <summary>Catalogue of everything the miner can carry.</summary>
public static partial class Items
{
    /// <summary>Ore chunks that ride in one backpack slot.</summary>
    public const int OreStack = 10;

    /// <summary>Gems that ride in one backpack slot.</summary>
    public const int GemStack = 5;

    /// <summary>Ladders and ceiling supports that ride in one backpack slot.</summary>
    public const int SupplyStack = 10;

    public static readonly ItemInfo[] All =
    {
        new()
        {
            Kind = ItemKind.Bread, Name = "Bread Roll", Value = C.BreadPrice, Slots = 1, IsSupply = true,
            MinDepth = 0, Sprites = new[] { "bread2", "bread1" }, Icon = "bread2",
            Description = $"Restores {C.BreadEnergy:0} energy.", Tint = (222, 178, 104),
        },
        new()
        {
            Kind = ItemKind.TNT, Name = "TNT", Value = C.TntPrice, Slots = 1, IsSupply = true,
            MinDepth = 0, Sprites = new[] { "tnt_stick" }, Icon = "tnt_stick",
            Description = "Clears a 2 tile blast radius. Light it and run!", Tint = (226, 92, 84),
        },
        new()
        {
            Kind = ItemKind.Timber, Name = "Ceiling Support", Value = C.TimberPrice, Slots = 1, StackMax = SupplyStack, IsSupply = true,
            MinDepth = 0, Sprites = new[] { "timber_frame" }, Icon = "timber_frame",
            Description = $"Props up a wobbly boulder or a loose ceiling. A working wider than {C.RoofSafeSpan} tiles needs one before the roof comes down.",
            Tint = (170, 126, 76),
        },
        new()
        {
            Kind = ItemKind.Ladder, Name = "Ladder", Value = C.LadderPrice, Slots = 1, StackMax = SupplyStack, IsSupply = true,
            MinDepth = 0, Sprites = new[] { "ladder" }, Icon = "ladder",
            Description = "Climbs up and down the shafts you dig. Cheap and always in stock.", Tint = (196, 152, 92),
        },
        new()
        {
            Kind = ItemKind.Bridge, Name = "Bridge Plank", Value = C.BridgePrice, Slots = 1, IsSupply = true,
            MinDepth = 0, Sprites = new[] { "beam_truss" }, Icon = "beam_truss",
            Description = "Walk across gaps: a one-way plank you can jump up through.", Tint = (176, 132, 80),
        },
        new()
        {
            Kind = ItemKind.Pump, Name = "Hand Pump", Value = C.PumpPrice, Slots = 1, IsSupply = true,
            MinDepth = 0, Sprites = new[] { "handpump" }, Icon = "handpump",
            Description = "Place it to drain the flooded shafts around it.", Tint = (140, 190, 220),
        },
        new()
        {
            Kind = ItemKind.ElevatorShaft, Name = "Elevator Shaft", Value = C.ElevatorShaftPrice, Slots = 1, IsSupply = true,
            MinDepth = 0, Sprites = new[] { "cage" }, Icon = "cage",
            Description = $"Place it beside you to sink a {C.ElevatorShaftFeet} ft shaft: step onto the car and ride up and down.",
            Tint = (150, 166, 190),
        },
        new()
        {
            Kind = ItemKind.Oil, Name = "Lamp Oil", Value = C.OilPrice, Slots = 1, IsSupply = true,
            MinDepth = 0, Sprites = new[] { "light1" }, Icon = "light1",
            Description = "Pours half a tank into the lantern. Use it from the item wheel.",
            Tint = (255, 214, 120),
        },
        new()
        {
            Kind = ItemKind.Coal, Name = "Coal", Value = 4, Slots = 1, StackMax = OreStack, IsSupply = false, MinDepth = 5,
            Sprites = new[] { "chunk4_0", "chunk4_1", "chunk4_2" }, Icon = "chunk4_0",
            Description = "Cheap fuel. Finding it unlocks explosives.", Tint = (140, 142, 148), Weight = 5.0,
        },
        new()
        {
            Kind = ItemKind.Copper, Name = "Copper Ore", Value = 11, Slots = 1, StackMax = OreStack, IsSupply = false, MinDepth = 12,
            Sprites = new[] { "chunk2_0", "chunk2_1", "chunk2_2" }, Icon = "chunk2_0",
            Description = "A soft red metal, worth a fair price at the trading post.", Tint = (214, 132, 88), Weight = 4.2,
        },
        new()
        {
            Kind = ItemKind.Silver, Name = "Silver Ore", Value = 26, Slots = 1, StackMax = OreStack, IsSupply = false, MinDepth = 26,
            Sprites = new[] { "chunk1_0", "chunk1_1", "chunk1_2" }, Icon = "chunk1_0",
            Description = "Finding it unlocks the water pump.", Tint = (205, 212, 222), Weight = 3.4,
        },
        new()
        {
            Kind = ItemKind.Gold, Name = "Gold Ore", Value = 58, Slots = 1, StackMax = OreStack, IsSupply = false, MinDepth = 40,
            Sprites = new[] { "chunk0_0", "chunk0_1", "chunk0_2" }, Icon = "chunk0_0",
            Description = "The good stuff.", Tint = (247, 194, 60), Weight = 3.0,
        },
        new()
        {
            Kind = ItemKind.Ruby, Name = "Ruby", Value = 110, Slots = 1, StackMax = GemStack, IsSupply = false, MinDepth = 34,
            Sprites = new[] { "gem0_0", "gem0_1", "gem0_2" }, Icon = "gem0_2",
            Description = "Deep crimson gemstone.", Tint = (232, 74, 84), Weight = 0.75,
        },
        new()
        {
            Kind = ItemKind.Emerald, Name = "Emerald", Value = 145, Slots = 1, StackMax = GemStack, IsSupply = false, MinDepth = 45,
            Sprites = new[] { "gem1_0", "gem1_1", "gem1_2" }, Icon = "gem1_2",
            Description = "Bright green gemstone.", Tint = (86, 208, 122), Weight = 0.75,
        },
        new()
        {
            Kind = ItemKind.Sapphire, Name = "Sapphire", Value = 210, Slots = 1, StackMax = GemStack, IsSupply = false, MinDepth = 58,
            Sprites = new[] { "gem2_0", "gem2_1", "gem2_2" }, Icon = "gem2_2",
            Description = "Deep blue gemstone.", Tint = (88, 152, 236), Weight = 0.65,
        },
        new()
        {
            Kind = ItemKind.Amethyst, Name = "Amethyst", Value = 290, Slots = 1, StackMax = GemStack, IsSupply = false, MinDepth = 70,
            Sprites = new[] { "gem3_0", "gem3_1", "gem3_2" }, Icon = "gem3_2",
            Description = "Rare violet gemstone.", Tint = (176, 116, 232), Weight = 0.6,
        },
        new()
        {
            Kind = ItemKind.Diamond, Name = "Diamond", Value = 470, Slots = 1, StackMax = GemStack, IsSupply = false, MinDepth = 95,
            Sprites = new[] { "gem4_0", "gem4_1", "gem4_2" }, Icon = "gem4_2",
            Description = "Flawless and priceless.", Tint = (150, 228, 246), Weight = 0.5,
        },
        new()
        {
            Kind = ItemKind.Key, Name = "Ancient Key", Value = 380, Slots = 2, IsSupply = false, MinDepth = 62,
            Sprites = new[] { "icon_key" }, Icon = "icon_key",
            Description = "A rare artifact from a forgotten shaft.", Tint = (236, 196, 108), Weight = 0.22,
        },
        new()
        {
            Kind = ItemKind.StolenDiamonds, Name = "Stolen Diamonds", Value = 640, Slots = 2, IsSupply = false, MinDepth = 80,
            Sprites = new[] { "gem4_2" }, Icon = "gem4_2",
            Description = "A thief's haul of cut diamonds, never fenced.", Tint = (150, 228, 246), Weight = 0.2,
        },
        new()
        {
            Kind = ItemKind.Lantern, Name = "Antique Lantern", Value = 900, Slots = 2, IsSupply = false, MinDepth = 100,
            Sprites = new[] { "light1" }, Icon = "light1",
            Description = "A rare artifact still burning.", Tint = (255, 226, 150), Weight = 0.18,
        },
        // ---- epic treasures (Sheet10): they start about half way down the mine and the richer ones
        //      lie deeper still, so the haul is worth the risk of the long climb back up ----
        new()
        {
            Kind = ItemKind.GoldBullion, Name = "Gold Bullion", Value = 1100, Slots = 2, IsSupply = false,
            MinDepth = C.MaxDepthTiles / 2, Epic = true, Sprites = new[] { "epic_bars_gold" }, Icon = "epic_bars_gold",
            Description = "Minted bars of pure gold from a forgotten vault.", Tint = (247, 194, 60), Weight = 0.28,
        },
        new()
        {
            Kind = ItemKind.SilverIngots, Name = "Silver Ingots", Value = 1250, Slots = 2, IsSupply = false,
            MinDepth = C.MaxDepthTiles * 53 / 100, Epic = true, Sprites = new[] { "epic_bars_silver" }, Icon = "epic_bars_silver",
            Description = "Stacked silver bars nobody came back for.", Tint = (205, 212, 222), Weight = 0.28,
        },
        new()
        {
            Kind = ItemKind.GoldCoins, Name = "Gold Coins", Value = 1450, Slots = 2, IsSupply = false,
            MinDepth = C.MaxDepthTiles * 56 / 100, Epic = true, Sprites = new[] { "epic_coins" }, Icon = "epic_coins",
            Description = "A minted stack of gold coins, still bright.", Tint = (255, 214, 96), Weight = 0.26,
        },
        new()
        {
            Kind = ItemKind.GoldSack, Name = "Gold Sack", Value = 1700, Slots = 2, IsSupply = false,
            MinDepth = C.MaxDepthTiles * 59 / 100, Epic = true, Sprites = new[] { "epic_goldsack" }, Icon = "epic_goldsack",
            Description = "A burst sack spilling gold dust and nuggets.", Tint = (236, 190, 92), Weight = 0.24,
        },
        new()
        {
            Kind = ItemKind.Strongbox, Name = "Strongbox", Value = 1950, Slots = 2, IsSupply = false,
            MinDepth = C.MaxDepthTiles * 62 / 100, Epic = true, Sprites = new[] { "epic_chest" }, Icon = "epic_chest",
            Description = "An ironbound chest with its lock still shut.", Tint = (196, 158, 108), Weight = 0.22,
        },
        new()
        {
            Kind = ItemKind.TreasureMap, Name = "Treasure Map", Value = 2200, Slots = 2, IsSupply = false,
            MinDepth = C.MaxDepthTiles * 66 / 100, Epic = true, Sprites = new[] { "epic_map" }, Icon = "epic_map",
            Description = "A crumbling map with an X nobody followed.", Tint = (222, 198, 148), Weight = 0.22,
        },
        new()
        {
            Kind = ItemKind.BrassCompass, Name = "Brass Compass", Value = 2500, Slots = 2, IsSupply = false,
            MinDepth = C.MaxDepthTiles * 70 / 100, Epic = true, Sprites = new[] { "epic_compass" }, Icon = "epic_compass",
            Description = "Still points somewhere worth going.", Tint = (226, 190, 120), Weight = 0.20,
        },
        new()
        {
            Kind = ItemKind.PocketWatch, Name = "Pocket Watch", Value = 2900, Slots = 2, IsSupply = false,
            MinDepth = C.MaxDepthTiles * 74 / 100, Epic = true, Sprites = new[] { "epic_watch" }, Icon = "epic_watch",
            Description = "A gold watch that stopped long ago.", Tint = (240, 214, 150), Weight = 0.18,
        },
        new()
        {
            Kind = ItemKind.GoldenGoblet, Name = "Golden Goblet", Value = 3400, Slots = 2, IsSupply = false,
            MinDepth = C.MaxDepthTiles * 79 / 100, Epic = true, Sprites = new[] { "epic_goblet" }, Icon = "epic_goblet",
            Description = "A goblet fit for a king's table.", Tint = (245, 196, 88), Weight = 0.16,
        },
        new()
        {
            Kind = ItemKind.JeweledNecklace, Name = "Jeweled Necklace", Value = 3900, Slots = 2, IsSupply = false,
            MinDepth = C.MaxDepthTiles * 83 / 100, Epic = true, Sprites = new[] { "epic_necklace" }, Icon = "epic_necklace",
            Description = "Turquoise, gold and old arrowheads on a cord.", Tint = (120, 210, 210), Weight = 0.14,
        },
        new()
        {
            Kind = ItemKind.RoyalCrown, Name = "Royal Crown", Value = 4600, Slots = 2, IsSupply = false,
            MinDepth = C.MaxDepthTiles * 88 / 100, Epic = true, Sprites = new[] { "epic_crown" }, Icon = "epic_crown",
            Description = "The crown of a kingdom buried under the rock.", Tint = (250, 206, 96), Weight = 0.12,
        },
        new()
        {
            Kind = ItemKind.JeweledChest, Name = "Jeweled Chest", Value = 5500, Slots = 2, IsSupply = false,
            MinDepth = C.MaxDepthTiles * 94 / 100, Epic = true, Sprites = new[] { "epic_chest_gems" }, Icon = "epic_chest_gems",
            Description = "A chest overflowing with gems and pearls.", Tint = (255, 200, 120), Weight = 0.10,
        },
        // ITEMS_LOOT_TAIL
    };
}
