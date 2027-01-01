namespace GoldFever.World;

/// <summary>
/// Loose water simulation over the tile grid. Every open cell carries a water mass of 0..1 tiles:
/// a cell holding <see cref="WetMass"/> or more counts as flooded (<see cref="TileType.Water"/>),
/// anything below that is open air with a shallow sheet running along its floor. Each step the
/// water drops into the cell below while there is room, slips into the open lower diagonals, and
/// then finds its level along the row it has landed on, so a pool pours into a gap dug underneath
/// it and fills the gap from the bottom up while its own surface drops, and any water that ends
/// up beside a dry cell spreads out until the two sit at the same height. A ladder is open to the
/// water as well (see <see cref="Open"/>), so a shaft carries its flood down the rungs instead of
/// damming it up on the top one.
/// </summary>
public static class WaterFlow
{
    /// <summary>Mass from which a cell counts as flooded for gameplay, the minimap and the pump.</summary>
    public const float WetMass = 0.5f;

    /// <summary>Cells holding less than this much water are dry.</summary>
    public const float DryMass = 0.004f;

    /// <summary>Transfers smaller than this are skipped so a settled pool stops jittering.</summary>
    private const float MinFlow = 0.01f;

    /// <summary>
    /// Height difference a cell ignores when a row levels out, so a settled pool stops jittering.
    /// Finer than <see cref="MinFlow"/>: the surface is levelled against the whole row, and a
    /// coarse cutoff would leave every cell sitting a little above the one beside it.
    /// </summary>
    private const float LevelEpsilon = 0.001f;

    /// <summary>
    /// Most water that may cross one cell boundary in a step while a row levels out. It caps how
    /// fast a pool runs sideways, so a breach floods its far end a moment later instead of
    /// snapping it full in a single tick.
    /// </summary>
    private const float MaxSideFlow = 0.5f;

    /// <summary>
    /// Runs one simulation step over the whole grid. The rows are scanned from the bottom up so a
    /// cell still sees the water stacked on top of it while it decides how far to spread; that
    /// makes water fall one tile per step (about twelve tiles a second) and keeps pools level.
    /// Returns true when any water moved; the scan direction flips every call so a pool does not
    /// drift to one side.
    /// </summary>
    public static bool Step(MineWorld world, bool leftFirst)
    {
        Cell[,] cells = world.Cells;
        bool moved = false;
        int dx = leftFirst ? 1 : -1;
        int x0 = leftFirst ? 0 : MineWorld.W - 1;
        int x1 = leftFirst ? MineWorld.W - 1 : 0;

        for (int y = MineWorld.H - 1; y >= 0; y--)
        {
            for (int x = x0; leftFirst ? x <= x1 : x >= x1; x += dx)
                if (FlowCell(world, cells, x, y, dx)) moved = true;
            if (LevelRow(world, cells, y)) moved = true;
        }
        return moved;
    }

    /// <summary>
    /// True when a cell can hold water: air, a cell that is already wet, and a ladder — the rungs
    /// stand in the shaft rather than closing it, so a flood runs down a ladder exactly as it runs
    /// down open shaft, and a pool at the foot of one levels out through the column too.
    /// </summary>
    private static bool Open(Cell cell) => cell.Type == TileType.Air || cell.Type == TileType.Water
        || cell.Type == TileType.Ladder;

    private static float Room(Cell[,] cells, int x, int y)
    {
        if (x < 0 || x >= MineWorld.W || y < 0 || y >= MineWorld.H) return 0f;
        Cell cell = cells[x, y];
        return Open(cell) ? 1f - cell.Water : 0f;
    }

    /// <summary>
    /// Moves the water held by one cell downwards: straight down, then into the open lower
    /// diagonals. Levelling out sideways is a separate pass over each row (<see cref="LevelRow"/>).
    /// A drop too small to clear the <see cref="MinFlow"/> cutoff still goes when it is all the
    /// cell holds: the cell empties, so it cannot dribble back and forth, and the last of a flow
    /// runs on instead of hanging in the air or filming the floor it has just drained off.
    /// </summary>
    private static bool FlowCell(MineWorld world, Cell[,] cells, int x, int y, int dir)
    {
        float mass = cells[x, y].Water;
        if (mass <= DryMass) return false;
        bool moved = false;

        // 1. straight down, as far as the cell underneath has room
        float room = Room(cells, x, y + 1);
        if (room > 0f)
        {
            float flow = MathF.Min(mass, room);
            if (flow > MinFlow || flow >= mass)
            {
                world.MoveWater(x, y, x, y + 1, flow);
                mass -= flow;
                moved = true;
            }
        }

        // 2. the water that could not fall straight down slips into the open lower diagonals
        if (mass > DryMass)
        {
            float roomA = Room(cells, x + dir, y + 1);
            float roomB = Room(cells, x - dir, y + 1);
            float totalRoom = roomA + roomB;
            if (totalRoom > 0f)
            {
                for (int i = 0; i < 2 && mass > DryMass; i++)
                {
                    int nx = i == 0 ? x + dir : x - dir;
                    float share = i == 0 ? roomA : roomB;
                    if (share <= 0f) continue;
                    float flow = MathF.Min(MathF.Min(share, mass), mass * (share / totalRoom));
                    if (flow <= MinFlow)
                    {
                        // too small to split: the whole drop tips into this diagonal in one piece
                        // when the cell there can take all of it, so nothing is stranded on a ledge
                        if (share < mass) continue;
                        flow = mass;
                    }
                    world.MoveWater(x, y, nx, y + 1, flow);
                    mass -= flow;
                    moved = true;
                }
            }
        }

        return moved;
    }

    /// <summary>
    /// Levels the water along one row: every unbroken run of open cells on the row shares its
    /// water evenly, so a full cell beside a dry one settles at half a cell each and a pool runs
    /// out along its floor instead of standing in a heap. A run holding too little water to share
    /// out is not levelled — sharing it would put every cell under the dry threshold, where
    /// SetWater snaps it away — and is swept into a cell of the run that can still drain instead,
    /// so the last film of a pool runs off down the gap it emptied into.
    /// </summary>
    private static bool LevelRow(MineWorld world, Cell[,] cells, int y)
    {
        bool moved = false;
        int x = 0;
        while (x < MineWorld.W)
        {
            if (!Open(cells[x, y])) { x++; continue; }
            int start = x;
            float total = 0f;
            while (x < MineWorld.W && Open(cells[x, y]))
            {
                total += cells[x, y].Water;
                x++;
            }
            int end = x - 1;
            int count = end - start + 1;
            if (count < 2) continue;

            float level = total / count;
            if (level <= DryMass)
            {
                int drain = DrainCell(cells, y, start, end);
                if (drain < 0) continue;
                if (Push(world, cells, y, start, drain, 0f, 1)) moved = true;
                if (Push(world, cells, y, drain, end, 0f, -1)) moved = true;
                continue;
            }

            // one sweep in each direction so the water can run both ways in the same step
            if (Push(world, cells, y, start, end, level, 1)) moved = true;
            if (Push(world, cells, y, start, end, level, -1)) moved = true;
        }
        return moved;
    }

    /// <summary>The first open cell of a run with room for water underneath it, or -1 if the run sits on solid ground.</summary>
    private static int DrainCell(Cell[,] cells, int y, int start, int end)
    {
        for (int x = start; x <= end; x++)
            if (Room(cells, x, y + 1) > 0f) return x;
        return -1;
    }

    /// <summary>
    /// One sweep along a run of open cells: every cell keeps its share of the run's level and
    /// passes the rest on to the next cell, at most <see cref="MaxSideFlow"/> across each
    /// boundary. Water is only ever pushed along the sweep, never along the way back, so whatever
    /// cannot move on stays where it is until the opposite sweep picks it up.
    /// </summary>
    private static bool Push(MineWorld world, Cell[,] cells, int y, int start, int end, float level, int step)
    {
        bool moved = false;
        int last = step > 0 ? end : start;
        float carry = 0f;
        for (int x = step > 0 ? start : end; step > 0 ? x <= end : x >= start; x += step)
        {
            float old = cells[x, y].Water;
            float mass = old + carry;
            float flow = 0f;
            if (x != last)
            {
                // never hand the next cell more than it can hold: a drop over the brim would be
                // clamped away by SetWater and lost
                float room = 1f - cells[x + step, y].Water;
                float surplus = mass - level;
                if (surplus > LevelEpsilon) flow = MathF.Min(MathF.Min(surplus, MaxSideFlow), room);
                // a drop left under the dry threshold would be snapped away by SetWater as well,
                // so it rides along with the sweep instead of settling here
                if (mass - flow <= DryMass && mass > 0f) flow = MathF.Min(mass, room);
            }
            float keep = mass - flow;
            // a change too small to matter is not worth a write, but the water it would have held
            // back has to travel on with the sweep all the same
            if (Math.Abs(keep - old) <= 0.0005f)
            {
                carry = mass - old;
                continue;
            }
            world.SetWater(x, y, keep);
            carry = flow;
            moved = true;
        }
        return moved;
    }
}
