using GoldFever.Core;

namespace GoldFever.World;

/// <summary>
/// The shape of the mine's roof: which tiles are carrying rock above open ground, how wide a span
/// the rock will arch over without a timber post under it, and where a ceiling sits over a cell the
/// miner has just opened. Nothing here changes the world — the simulation asks, and
/// <c>Game.CaveIn</c> decides what comes down.
/// </summary>
public static class Roofs
{
    /// <summary>True for the cells a roof has to span: open air, a pool, or the rungs of a ladder.</summary>
    public static bool IsOpen(TileType t) => t == TileType.Air || t == TileType.Water || t == TileType.Ladder;

    /// <summary>
    /// True when the cell is a tile of roof rock: solid ground hanging over an open cell. Timber is
    /// not roof rock — a post carries a roof, it is not part of the span — and a boulder is left out
    /// too, because it lets go of the rock above it by itself.
    /// </summary>
    public static bool IsRoofCell(MineWorld world, int x, int y)
    {
        if (x < 0 || x >= MineWorld.W || y < 0 || y + 1 >= MineWorld.H) return false;
        TileType t = world.TypeAt(x, y);
        if (!Tiles.IsSolid(t) || t == TileType.Timber || Tiles.IsBoulder(t)) return false;
        return IsOpen(world.TypeAt(x, y + 1));
    }

    /// <summary>
    /// True when a timber post stands under the roof cell at <paramref name="roofRow"/>: one within
    /// <see cref="C.RoofPostReach"/> rows below it carries the rock and breaks the span.
    /// </summary>
    public static bool IsSupported(MineWorld world, int x, int roofRow)
    {
        for (int y = roofRow + 1; y <= roofRow + C.RoofPostReach; y++)
            if (world.TypeAt(x, y) == TileType.Timber) return true;
        return false;
    }

    /// <summary>
    /// The rock ceiling that the cell at (<paramref name="x"/>, <paramref name="y"/>) was holding up:
    /// the solid cell directly above it, when that cell is hanging over open ground. Returns -1 when
    /// there is nothing overhead to come down. A cell deeper in a working — the floor of a tall
    /// cavern, say — was holding up nothing, so breaking it loosens no roof.
    /// </summary>
    public static int CeilingOver(MineWorld world, int x, int y)
        => IsRoofCell(world, x, y - 1) ? y - 1 : -1;

    /// <summary>
    /// The unsupported span of roof rock on <paramref name="roofRow"/> that <paramref name="x"/>
    /// belongs to: the row of loose roof cells either side of it, up to the first wall, the first
    /// post and the first step in the ceiling. Returns the span's width in tiles and its ends.
    /// </summary>
    public static int SpanOf(MineWorld world, int x, int roofRow, out int left, out int right)
    {
        left = right = x;
        if (!IsLoose(world, x, roofRow)) return 0;
        while (IsLoose(world, left - 1, roofRow)) left--;
        while (IsLoose(world, right + 1, roofRow)) right++;
        return right - left + 1;
    }

    /// <summary>True when the cell is roof rock with nothing holding it up.</summary>
    private static bool IsLoose(MineWorld world, int x, int roofRow)
        => IsRoofCell(world, x, roofRow) && !IsSupported(world, x, roofRow);
}
