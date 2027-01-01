using GoldFever.Core;

namespace GoldFever.World;

public sealed class MineWorld
{
    public const int W = C.WorldW;
    public const int H = C.WorldH;

    public readonly Cell[,] Cells = new Cell[W, H];
    public readonly HashSet<int> BoulderCells = new();
    public readonly HashSet<int> LadderCells = new();
    public readonly Sprite?[,] RenderCache = new Sprite?[W, H];

    private readonly int _seed;

    /// <summary>The seed the mine was generated from (saved with a shift so it can be rebuilt).</summary>
    public int Seed => _seed;

    /// <summary>Deepest row (tile row) the miner has stood on.</summary>
    public int DeepestRowReached = C.SurfaceRow;

    /// <summary>Fog of war: true for every tile the miner's lantern has charted (drawn on the minimap).</summary>
    public readonly bool[,] Explored = new bool[W, H];

    /// <summary>Bumped whenever a tile or the explored mask changes, so views can skip redraws.</summary>
    public int Revision { get; private set; }

    public MineWorld(int seed)
    {
        _seed = seed;
        Generate();
    }

    // ------------------------------------------------------------------ queries

    public bool InBounds(int x, int y) => x >= 0 && x < W && y >= 0 && y < H;

    public TileType TypeAt(int x, int y)
    {
        if (x < 0 || x >= W || y >= H) return TileType.Stone; // world walls and bedrock
        if (y < 0) return TileType.Air;
        return Cells[x, y].Type;
    }

    public Cell Get(int x, int y)
        => InBounds(x, y) ? Cells[x, y] : new Cell { Type = TypeAt(x, y) };

    public bool IsSolid(int x, int y) => Tiles.IsSolid(TypeAt(x, y));

    /// <summary>True when things fall onto this cell (solid tiles and one-way bridge planks).</summary>
    public bool BlocksFall(int x, int y)
    {
        TileType t = TypeAt(x, y);
        return Tiles.IsSolid(t) || t == TileType.Bridge;
    }

    /// <summary>
    /// True when the miner's head or body is in water: a flooded cell, or a ladder rung standing in
    /// one — water runs straight through a ladder (see <see cref="WaterFlow"/>), so a flooded shaft
    /// is swum up and drowned in whatever the miner is holding onto.
    /// </summary>
    public bool IsWater(int x, int y)
    {
        if (!InBounds(x, y)) return false;
        Cell cell = Cells[x, y];
        return cell.Type == TileType.Water
            || (cell.Type == TileType.Ladder && cell.Water >= WaterFlow.WetMass);
    }

    public bool IsLadder(int x, int y) => TypeAt(x, y) == TileType.Ladder;

    /// <summary>True when the tile can be removed by a pickaxe (not air, water, ladder or hard boulder).</summary>
    public bool IsDiggable(int x, int y)
    {
        TileType t = TypeAt(x, y);
        return t >= TileType.Grass && t != TileType.BoulderHard;
    }

    public int DepthOf(int row) => row - C.SurfaceRow;

    // ------------------------------------------------------------------ mutation

    public void SetCell(int x, int y, TileType type, byte variant = 0, byte ore = 0)
    {
        if (!InBounds(x, y)) return;
        TileType was = Cells[x, y].Type;
        bool wasBoulder = Tiles.IsBoulder(was);
        Cells[x, y] = new Cell
        {
            Type = type,
            Variant = variant,
            Ore = ore,
            Damage = 0,
            Water = type == TileType.Water ? 1f : 0f,
        };
        RenderCache[x, y] = null;
        Revision++;
        bool isBoulder = Tiles.IsBoulder(type);
        int key = y * W + x;
        if (wasBoulder && !isBoulder) BoulderCells.Remove(key);
        else if (!wasBoulder && isBoulder) BoulderCells.Add(key);
        bool wasLadder = was == TileType.Ladder, isLadder = type == TileType.Ladder;
        if (wasLadder && !isLadder) LadderCells.Remove(key);
        else if (!wasLadder && isLadder) LadderCells.Add(key);
    }

    public void AddDamage(int x, int y, float amount)
    {
        if (!InBounds(x, y)) return;
        Cells[x, y].Damage += amount;
    }

    /// <summary>
    /// Rebuilds the boulder and ladder lookup sets and throws away every cached tile sprite after a
    /// whole grid has been written at once (loading a save). The cell array itself is left as it is.
    /// </summary>
    public void RebuildIndexes()
    {
        BoulderCells.Clear();
        LadderCells.Clear();
        for (int y = 0; y < H; y++)
        {
            int row = y * W;
            for (int x = 0; x < W; x++)
            {
                TileType type = Cells[x, y].Type;
                if (Tiles.IsBoulder(type)) BoulderCells.Add(row + x);
                else if (type == TileType.Ladder) LadderCells.Add(row + x);
            }
        }
        Array.Clear(RenderCache);
        Revision++;
    }

    /// <summary>
    /// Sets how much water an open cell holds (0..1 of a tile) and keeps
    /// <see cref="TileType.Water"/> in sync: a cell at or above <see cref="WaterFlow.WetMass"/>
    /// counts as flooded, a drier one is open air with a shallow sheet on its floor. Solid cells and
    /// bridge planks never hold water. A ladder does: the water runs through the rungs, so the cell
    /// keeps its <see cref="TileType.Ladder"/> type and carries the flood in its water mass instead
    /// of turning into open water and losing the ladder.
    /// </summary>
    public void SetWater(int x, int y, float mass)
    {
        if (!InBounds(x, y)) return;
        Cell cell = Cells[x, y];
        bool ladder = cell.Type == TileType.Ladder;
        if (!ladder && cell.Type != TileType.Air && cell.Type != TileType.Water) return;

        mass = Math.Clamp(mass, 0f, 1f);
        if (mass <= WaterFlow.DryMass) mass = 0f;
        TileType type = ladder ? TileType.Ladder : mass >= WaterFlow.WetMass ? TileType.Water : TileType.Air;
        if (cell.Type == type && Math.Abs(cell.Water - mass) < 0.0005f) return;

        TileType was = cell.Type;
        cell.Type = type;
        cell.Water = mass;
        Cells[x, y] = cell;
        RenderCache[x, y] = null;
        if (was != type) Revision++;
    }

    /// <summary>Pours <paramref name="flow"/> tiles of water from one open cell into another.</summary>
    public void MoveWater(int fromX, int fromY, int toX, int toY, float flow)
    {
        if (flow <= 0f) return;
        SetWater(fromX, fromY, Cells[fromX, fromY].Water - flow);
        SetWater(toX, toY, Cells[toX, toY].Water + flow);
    }

    /// <summary>
    /// Lets every pool in the world find its level: used once after generation so water seeded in
    /// a cavern falls to the floor instead of hanging in mid-air.
    /// </summary>
    public void SettleWater(int steps = 64)
    {
        for (int i = 0; i < steps; i++)
            if (!WaterFlow.Step(this, (i & 1) == 0)) break;
    }

    // ------------------------------------------------------------------ exploration

    /// <summary>
    /// Charts every tile touched by a lantern circle around the given tile-space point.
    /// Returns true when at least one new tile was revealed.
    /// </summary>
    public bool Reveal(double centerCol, double centerRow, double radius)
    {
        bool changed = false;
        int x0 = Math.Max(0, (int)Math.Floor(centerCol - radius));
        int x1 = Math.Min(W - 1, (int)Math.Floor(centerCol + radius));
        int y0 = Math.Max(0, (int)Math.Floor(centerRow - radius));
        int y1 = Math.Min(H - 1, (int)Math.Floor(centerRow + radius));
        double r2 = radius * radius;
        for (int y = y0; y <= y1; y++)
        {
            double dy = y + 0.5 - centerRow;
            for (int x = x0; x <= x1; x++)
            {
                double dx = x + 0.5 - centerCol;
                if (dx * dx + dy * dy > r2 || Explored[x, y]) continue;
                Explored[x, y] = true;
                changed = true;
            }
        }
        if (changed) Revision++;
        return changed;
    }

    /// <summary>Number of tiles charted so far.</summary>
    public int ExploredCount
    {
        get
        {
            int n = 0;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (Explored[x, y]) n++;
            return n;
        }
    }

    // ------------------------------------------------------------------ generation

    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393) + (uint)(y * 668265263) + (uint)(seed * 362437);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }

    private static double VNoise(double x, double y, int seed)
    {
        int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
        double fx = x - xi, fy = y - yi;
        double u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
        double a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed);
        double c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
        return C.Lerp(C.Lerp(a, b, u), C.Lerp(c, d, u), v);
    }

    private static double Fbm(double x, double y, int seed)
        => VNoise(x, y, seed) * 0.6 + VNoise(x * 2, y * 2, seed + 7) * 0.28
           + VNoise(x * 4, y * 4, seed + 13) * 0.12;

    private float Rnd(int x, int y, int salt) => Hash(x, y, _seed + salt);

    private void Generate()
    {
        Random rnd = new(_seed);

        // 1. sky + surface soil
        for (int x = 0; x < W; x++)
        {
            Cells[x, C.SurfaceRow] = Cell.Make(TileType.Grass, rnd.Next(0, 24));
            for (int y = C.SurfaceRow + 1; y <= C.SurfaceRow + 3; y++)
                Cells[x, y] = Cell.Make(TileType.Dirt, rnd.Next(0, 24));
            for (int y = 0; y < C.SurfaceRow; y++)
                Cells[x, y] = Cell.Make(TileType.Air, rnd.Next(0, 24));
        }

        // 2. strata + caves + water
        for (int y = C.SurfaceRow + 4; y < H; y++)
        {
            int depth = y - C.SurfaceRow;
            for (int x = 0; x < W; x++)
            {
                TileType t = PickStrata(x, y, depth);
                double cave = Fbm(x * 0.085, y * 0.075, _seed + 303);
                double threshold = 0.69 - Math.Min(0.060, depth * 0.0008);
                bool carved = depth > 7 && cave > threshold;
                // narrow winding tunnels that link caverns together
                if (!carved && depth > 12)
                {
                    double tunnel = Fbm(x * 0.05, y * 0.03, _seed + 404);
                    carved = Math.Abs(tunnel - 0.5) < 0.024;
                }
                if (carved)
                {
                    Cells[x, y] = Cell.Make(TileType.Air, rnd.Next(0, 24));
                }
                else
                {
                    Cells[x, y] = new Cell { Type = t, Variant = (byte)rnd.Next(0, 24) };
                }
            }
        }

        // 2b. puddles: only a minority of the deeper cavern floors hold water, so a level has a
        //     few pools to deal with instead of whole caverns being flooded
        for (int y = C.SurfaceRow + 5; y < H - 1; y++)
        {
            int depth = y - C.SurfaceRow;
            if (depth <= 22) continue;
            for (int x = 0; x < W; x++)
            {
                if (Cells[x, y].Type != TileType.Air) continue;
                if (!IsSolid(x, y + 1)) continue;                 // water needs a floor to sit on
                if (Cells[x, y - 1].Type != TileType.Air) continue; // ... and room above it
                if (VNoise(x * 0.045, y * 0.05, _seed + 505) <= 0.74) continue;
                Cells[x, y] = Cell.Make(TileType.Water, rnd.Next(0, 24));
                // the strongest pockets are a few tiles deep: enough to swim in, and to drown in
                if (VNoise(x * 0.045, y * 0.05, _seed + 505) <= 0.86) continue;
                for (int up = 1; up <= 2; up++)
                {
                    if (Cells[x, y - up].Type != TileType.Air) break;
                    Cells[x, y - up] = Cell.Make(TileType.Water, rnd.Next(0, 24));
                }
            }
        }

        // 3. ore veins
        for (int y = C.SurfaceRow + 4; y < H; y++)
        {
            int depth = y - C.SurfaceRow;
            for (int x = 0; x < W; x++)
            {
                if (!IsSolid(x, y)) continue;
                TileType cur = Cells[x, y].Type;
                if (Tiles.IsBoulder(cur)) continue;
                if (cur == TileType.Ore || cur == TileType.Gem || cur == TileType.Artifact) continue;
                if (Rnd(x, y, 0x51) > OreDensity(depth)) continue;
                ItemKind kind = PickOreKind(x, y, depth);
                PlaceVein(x, y, kind);
            }
        }

        // 4. boulders
        for (int y = C.SurfaceRow + 4; y < H; y++)
        {
            int depth = y - C.SurfaceRow;
            for (int x = 0; x < W; x++)
            {
                if (InProtectedZone(x, y)) continue;
                TileType cur = Cells[x, y].Type;
                if (!Tiles.IsSolid(cur) || cur == TileType.Timber) continue;
                if (cur == TileType.Ore || cur == TileType.Gem || cur == TileType.Artifact) continue;
                if (depth >= 4 && Rnd(x, y, 0x71) < 0.011)
                    Cells[x, y] = new Cell { Type = TileType.BoulderSoft, Variant = (byte)rnd.Next(0, 3) };
                else if (depth >= 24 && Rnd(x, y, 0x73) < 0.009)
                    Cells[x, y] = new Cell { Type = TileType.BoulderHard, Variant = 0 };
            }
        }

        BuildMineEntrance(rnd);

        // 5. let the puddles find their level, so no water is left hanging in mid-air
        SettleWater();

        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (Tiles.IsBoulder(Cells[x, y].Type))
                    BoulderCells.Add(y * W + x);
    }

    private TileType PickStrata(int x, int y, int depth)
    {
        double rock = Fbm(x * 0.11, y * 0.15, _seed + 101);
        double laz = Fbm(x * 0.05, y * 0.07, _seed + 202);
        if (depth < 10) return TileType.Dirt;
        if (depth < 26) return laz > 0.55 ? TileType.Sandy : (rock > 0.62 ? TileType.Sandstone : TileType.Clay);
        if (depth < 52)
            return rock > 0.70 ? TileType.Stone
                : rock > 0.50 ? TileType.Sandstone
                : laz > 0.50 ? TileType.Red : TileType.Clay;
        if (depth < 90)
            return rock > 0.62 ? TileType.Stone
                : laz > 0.58 ? TileType.Cracked
                : rock > 0.45 ? TileType.Sandstone : TileType.Red;
        return rock > 0.55 ? TileType.Stone : (laz > 0.50 ? TileType.Cracked : TileType.Mud);
    }

    // Seeded deposits per solid cell: a steady trickle near the surface that thickens with depth.
    // Generous enough that a day's digging always turns up a few pockets worth hauling home.
    private static double OreDensity(int depth) => 0.0095 + Math.Min(0.011, depth * 0.00012);

    private ItemKind PickOreKind(int x, int y, int depth)
    {
        double total = 0;
        double[] weights = new double[Items.All.Length];
        for (int i = 0; i < Items.All.Length; i++)
        {
            ItemInfo info = Items.All[i];
            if (info.IsSupply || depth < info.MinDepth) continue;
            double w = info.Weight * (1.0 + Math.Min(0.6, (depth - info.MinDepth) * 0.006));
            weights[i] = w;
            total += w;
        }
        if (total <= 0) return ItemKind.Coal;

        double roll = Rnd(x, y, 0x91) * total;
        for (int i = 0; i < Items.All.Length; i++)
        {
            roll -= weights[i];
            if (roll <= 0 && weights[i] > 0) return Items.All[i].Kind;
        }
        return ItemKind.Coal;
    }

    private void PlaceVein(int x, int y, ItemKind kind)
    {
        ItemInfo info = Items.Get(kind);
        TileType type = kind switch
        {
            ItemKind.Coal or ItemKind.Copper or ItemKind.Silver or ItemKind.Gold => TileType.Ore,
            ItemKind.Ruby or ItemKind.Emerald or ItemKind.Sapphire or ItemKind.Amethyst or ItemKind.Diamond
                => TileType.Gem,
            _ => TileType.Artifact,
        };
        SetOreCell(x, y, type, kind);
        if (info.Slots >= 2) return; // artifacts stay single cells

        // Deposits are spread further apart but richer: several more chunks cluster around the
        // first one, grown cell by cell so every deposit is a connected pocket worth the walk.
        List<(int x, int y)> cluster = new() { (x, y) };
        int extras = type == TileType.Ore ? 9 : 5;
        double growChance = type == TileType.Ore ? 0.66 : 0.62;
        for (int i = 0; i < extras; i++)
        {
            if (Rnd(x, y, 0xA0 + i) > growChance) continue;
            (int ax, int ay) = cluster[(int)(Rnd(x, y, 0xE0 + i) * cluster.Count)];
            (int dx, int dy) = (int)(Rnd(x, y, 0xB0 + i) * 4) switch
            {
                0 => (1, 0),
                1 => (-1, 0),
                2 => (0, 1),
                _ => (0, -1),
            };
            int ox = ax + dx, oy = ay + dy;
            if (!CanGrowOre(ox, oy)) continue;
            SetOreCell(ox, oy, type, kind);
            cluster.Add((ox, oy));
        }
    }

    private bool CanGrowOre(int x, int y)
    {
        if (!InBounds(x, y) || !IsSolid(x, y)) return false;
        TileType cur = Cells[x, y].Type;
        if (Tiles.IsBoulder(cur)) return false;
        return cur != TileType.Ore && cur != TileType.Gem && cur != TileType.Artifact;
    }

    private void SetOreCell(int x, int y, TileType type, ItemKind kind)
    {
        if (!InBounds(x, y)) return;
        TileType cur = Cells[x, y].Type;
        if (!Tiles.IsSolid(cur)) return;
        Cells[x, y] = new Cell
        {
            Type = type,
            Variant = (byte)(int)(Hash(x, y, _seed + 5) * 3),
            Ore = (byte)kind,
            Damage = 0,
        };
        RenderCache[x, y] = null;
    }

    private static bool InProtectedZone(int x, int y)
    {
        if (y <= C.SurfaceRow + 3) return true;
        if (x >= C.ShaftXL - 7 && x <= C.ShaftXR + 7 && y <= C.MineFloorRow + 5) return true;
        return false;
    }

    private void BuildMineEntrance(Random rnd)
    {
        int floor = C.MineFloorRow;
        // ladder head frame sticks out one cell above the surface so the miner can climb in and out
        SetCell(C.ShaftXL, C.SurfaceRow - 1, TileType.Ladder, 0);
        SetCell(C.ShaftXL, C.SurfaceRow, TileType.Ladder, 0);
        // shaft down from the surface
        for (int y = C.SurfaceRow + 1; y <= floor - 1; y++)
        {
            SetCell(C.ShaftXL, y, TileType.Ladder, 0);
            SetCell(C.ShaftXR, y, TileType.Air);
        }
        // starter cavern at the bottom of the shaft
        for (int x = C.ShaftXL - 5; x <= C.ShaftXR + 5; x++)
        {
            if (x == C.ShaftXL) continue; // keep the ladder column intact
            for (int y = floor - 3; y <= floor - 1; y++)
            {
                if (x >= C.ShaftXL && x <= C.ShaftXR && y <= C.SurfaceRow + 9) continue;
                SetCell(x, y, TileType.Air);
            }
        }
        // the shaft ladder has to stand on solid ground, or it would slide down an open cave
        if (!IsSolid(C.ShaftXL, floor)) SetCell(C.ShaftXL, floor, TileType.Dirt, (byte)rnd.Next(0, 3));

        for (int x = C.ShaftXL - 6; x <= C.ShaftXR + 6; x++)
        {
            if (x >= C.ShaftXL && x <= C.ShaftXR) continue; // never block the shaft
            if (!IsSolid(x, floor)) SetCell(x, floor, TileType.Dirt, (byte)rnd.Next(0, 3));
            if (!IsSolid(x, floor - 4)) SetCell(x, floor - 4, TileType.Dirt, (byte)rnd.Next(0, 3));
        }
        for (int y = floor - 4; y <= floor; y++)
        {
            if (!IsSolid(C.ShaftXL - 6, y)) SetCell(C.ShaftXL - 6, y, TileType.Dirt);
            if (!IsSolid(C.ShaftXR + 6, y)) SetCell(C.ShaftXR + 6, y, TileType.Dirt);
        }

        // a first taste of ore right under the starter cavern: coal and copper speckle through the
        // rock the miner can see from the shaft, plus a few real pockets so the first days always
        // haul home enough to pay for ladders, bread and the first pick upgrade
        for (int x = C.ShaftXL - 10; x <= C.ShaftXR + 10; x++)
        {
            for (int y = floor; y <= floor + 7; y++)
            {
                if (!IsSolid(x, y)) continue;
                TileType cur = Cells[x, y].Type;
                if (Tiles.IsBoulder(cur) || cur == TileType.Ore || cur == TileType.Gem) continue;
                if (Rnd(x, y, 0xD1) < 0.18) SetOreCell(x, y, TileType.Ore, ItemKind.Coal);
                else if (Rnd(x, y, 0xD2) < 0.10) SetOreCell(x, y, TileType.Ore, ItemKind.Copper);
            }
        }
        (int dx, int dy, ItemKind kind)[] pockets =
        {
            (-9, 2, ItemKind.Coal), (-3, 5, ItemKind.Copper), (8, 1, ItemKind.Coal),
            (10, 6, ItemKind.Copper), (1, 8, ItemKind.Coal),
        };
        foreach ((int dx, int dy, ItemKind kind) in pockets)
        {
            int px = C.ShaftXL + dx, py = floor + dy;
            // a cave or a boulder may sit in the way: walk the pocket down until there is rock
            for (int probe = 0; probe < 8 && !CanGrowOre(px, py); probe++) py++;
            if (CanGrowOre(px, py)) PlaceVein(px, py, kind);
        }
    }
}
