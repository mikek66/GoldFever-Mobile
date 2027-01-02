using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.World;

namespace GoldFever.Gameplay;

/// <summary>
/// Cave-ins. Roof rock arches over a working up to <see cref="C.RoofSafeSpan"/> tiles wide; past that
/// it needs a timber post under it (see <see cref="Roofs"/>). The rock does not fall on its own — a
/// roof only gives way once it has been undermined, which is to say once the miner digs out the cell
/// it was resting on. Then it creaks for <see cref="C.CaveInWarnTime"/> seconds: dust trickles, the
/// rock trembles, the mine groans and the toast says so. That is the whole warning the miner gets to
/// drive a timber post in under the sagging rock — which splits the span and saves the roof — or to
/// get out from under it. If he does neither, the columns come down one after another, outwards from
/// the cell that was undermined, and each one lands on the floor of the working as rubble and takes a
/// bite out of whoever is standing under it.
/// </summary>
public sealed partial class Game
{
    /// <summary>
    /// One roof cell on its way down: how many seconds it has left, and whether the span it belongs to
    /// has already begun to let go — after that a timber post can still save the column it stands under,
    /// but the rest of the sagging rock is coming down.
    /// </summary>
    private struct Creak
    {
        public double Left;
        public bool Falling;
    }

    /// <summary>
    /// Roof cells that have started to give way, keyed the way <see cref="MineWorld"/> keys its own
    /// lookup sets (row × width + column).
    /// </summary>
    private readonly Dictionary<int, Creak> _creak = new();
    private readonly List<int> _creakScratch = new();
    private readonly List<int> _fallScratch = new();
    private double _creakDustTimer, _creakSoundTimer, _caveInSoundTimer;

    /// <summary>
    /// Seconds until the roof cell at (<paramref name="x"/>, <paramref name="y"/>) lets go, while it is
    /// creaking. The renderer shakes the rock by it, so a ceiling reads as failing before it fails.
    /// </summary>
    public bool TryGetCreak(int x, int y, out double remaining)
    {
        if (_creak.TryGetValue(y * MineWorld.W + x, out Creak creak))
        {
            remaining = creak.Left;
            return true;
        }
        remaining = 0;
        return false;
    }

    /// <summary>True while a roof somewhere in the mine is on its way down.</summary>
    public bool RoofGivingWay => _creak.Count > 0;

    /// <summary>
    /// Forgets every creaking roof. A creak belongs to the moment, like a boulder's wiggle: it is not
    /// written to a save and does not survive a night's sleep.
    /// </summary>
    private void ClearCaveIns()
    {
        _creak.Clear();
        _creakDustTimer = 0;
        _creakSoundTimer = 0;
        _caveInSoundTimer = 0;
    }

    // ------------------------------------------------------------------ undermining a roof

    /// <summary>
    /// A cell has just been opened — dug out or blown apart — so the rock that was resting on it is
    /// now hanging over open ground. If the ceiling it belongs to is longer than a working can arch
    /// over and no timber post is carrying it, the rock starts to creak: the columns a
    /// <see cref="C.CaveInReach"/> either side of the dig are marked to come down, the nearest first.
    /// </summary>
    private void DisturbRoof(int x, int y)
    {
        if (y <= C.SurfaceRow) return;                       // the open claim has no roof to fall in
        int roofRow = Roofs.CeilingOver(World, x, y);
        if (roofRow < 0) return;                             // the cell was holding up nothing
        if (Roofs.SpanOf(World, x, roofRow, out int left, out int right) <= C.RoofSafeSpan) return;

        int from = Math.Max(left, x - C.CaveInReach);
        int to = Math.Min(right, x + C.CaveInReach);
        bool fresh = false;
        for (int c = from; c <= to; c++)
        {
            if (!Roofs.IsRoofCell(World, c, roofRow) || Roofs.IsSupported(World, c, roofRow)) continue;
            int key = roofRow * MineWorld.W + c;
            // the rock lets go nearest the dig first and the fall ripples outwards from it
            double warn = C.CaveInWarnTime + Math.Abs(c - x) * C.CaveInStagger;
            if (_creak.TryGetValue(key, out Creak known) && known.Left <= warn) continue;
            _creak[key] = new Creak { Left = warn };
            fresh = true;
        }
        if (!fresh) return;

        double cx = (x + 0.5) * C.TS, cy = (roofRow + 0.5) * C.TS;
        PlaySound(SfxCue.CaveCreak, 0.85 * (0.35 + 0.65 * GainAt(cx, cy)), Scatter(1.2));
        SpawnDust(cx, (roofRow + 1) * C.TS, 6);
        // a miner with no timber in his pack is told the only thing left to do about it
        ShowToast(Pack.Count(ItemKind.Timber) > 0
            ? "The roof is giving way — prop it with timber!"
            : "The roof is giving way — run!", 2.4);
        _creakSoundTimer = C.CaveInCreakInterval;
        _creakDustTimer = C.CaveInDustInterval;
    }

    // ------------------------------------------------------------------ the roof on its way down

    private void UpdateCaveIns(double dt)
    {
        if (_caveInSoundTimer > 0) _caveInSoundTimer -= dt;
        if (_creak.Count == 0) return;

        _creakScratch.Clear();
        _creakScratch.AddRange(_creak.Keys);
        bool held = false;
        foreach (int key in _creakScratch)
        {
            if (!_creak.TryGetValue(key, out Creak entry)) continue;
            int x = key % MineWorld.W;
            int y = key / MineWorld.W;

            // a timber post driven in under the sagging rock takes the weight and saves the column it
            // stands in; failing that the roof is saved when the span it belongs to has been split down
            // to a width the rock arches over on its own — but only while it is still holding: once a
            // column of the fall has let go the rest of the sagging rock is already on its way down
            bool roof = Roofs.IsRoofCell(World, x, y);
            bool propped = roof && Roofs.IsSupported(World, x, y);
            if (!roof || propped || (!entry.Falling && Roofs.SpanOf(World, x, y, out _, out _) <= C.RoofSafeSpan))
            {
                _creak.Remove(key);
                held |= propped;
                continue;
            }

            entry.Left -= dt;
            if (entry.Left <= 0)
            {
                _creak.Remove(key);
                DropRoofCell(x, y);
            }
            else
            {
                _creak[key] = entry;
            }
        }
        if (held) ShowToast("The timber takes the weight — the roof holds", 1.8);
        if (_creak.Count == 0) return;

        // a failing roof trickles dust down and groans while it hangs on
        _creakDustTimer -= dt;
        if (_creakDustTimer <= 0)
        {
            _creakDustTimer = C.CaveInDustInterval;
            foreach (int key in _creak.Keys)
            {
                if (_rng.NextDouble() > 0.4) continue;
                int x = key % MineWorld.W, y = key / MineWorld.W;
                SpawnDust((x + 0.5) * C.TS + (_rng.NextDouble() - 0.5) * C.TS, (y + 1) * C.TS, 1);
            }
        }
        _creakSoundTimer -= dt;
        if (_creakSoundTimer <= 0)
        {
            _creakSoundTimer = C.CaveInCreakInterval;
            int sx = 0, sy = 0, n = 0;
            foreach (int key in _creak.Keys)
            {
                sx += key % MineWorld.W;
                sy += key / MineWorld.W;
                n++;
            }
            double cx = (sx / (double)n + 0.5) * C.TS, cy = (sy / (double)n + 0.5) * C.TS;
            PlaySound(SfxCue.CaveCreak, 0.55 * (0.35 + 0.65 * GainAt(cx, cy)), Scatter(1.6) - 2.0);
        }
    }

    /// <summary>
    /// One column of a failing roof lets go. The rock falls to the floor of the working below it and
    /// lies there as rubble — the same ground it was, so it has to be dug out again — and whoever is
    /// standing under the fall takes a hit. A seam that was part of the roof comes down with it and
    /// lands as loot beside the rubble.
    /// </summary>
    private void DropRoofCell(int x, int roofRow)
    {
        Cell cell = World.Cells[x, roofRow];
        TileType type = cell.Type;

        // the floor of the working: the lowest open cell of this column under the roof
        int floor = roofRow;
        while (floor + 1 < MineWorld.H && Roofs.IsOpen(World.TypeAt(x, floor + 1))) floor++;

        World.SetCell(x, roofRow, TileType.Air, cell.Variant);
        // the sagging rock around this column is on its way down now: the columns still hanging on
        // cannot be propped back up from the side, only saved by a post driven in under them
        _fallScratch.Clear();
        _fallScratch.AddRange(_creak.Keys);
        foreach (int key in _fallScratch)
        {
            int c = key % MineWorld.W, r = key / MineWorld.W;
            if (r != roofRow || Math.Abs(c - x) > 2 * C.CaveInReach) continue;
            Creak down = _creak[key];
            down.Falling = true;
            _creak[key] = down;
        }

        TileType rubble = type;
        if (type == TileType.Ore || type == TileType.Gem || type == TileType.Artifact)
        {
            SpawnDrop((ItemKind)cell.Ore, (x + 0.5) * C.TS, (floor + 0.5) * C.TS);
            rubble = TileType.Dirt;                          // the rock that carried the seam
        }

        double cx = (x + 0.5) * C.TS;
        if (floor > roofRow && World.TypeAt(x, floor) != TileType.Ladder)
        {
            for (int t = Tnts.Count - 1; t >= 0; t--)
                if (Tnts[t].CellX == x && Tnts[t].CellY == floor) Tnts.RemoveAt(t);
            World.SetCell(x, floor, rubble, cell.Variant);
            SpawnBurst(x, floor, rubble, 7);
            // the miner under the fall is hurt, and knocked up onto the rubble rather than left
            // standing inside it — the rock that has just let go always leaves headroom over the pile
            if (MinerInCell(x, floor) && Miner.Y > floor * C.TS) Miner.Y = floor * C.TS;
        }
        SpawnDust(cx, (roofRow + 1) * C.TS, 5);
        Shake = Math.Max(Shake, 0.3);
        // one roar for the whole fall: the columns land a few frames apart and would otherwise stack
        // a separate crunch under every one of them
        if (_caveInSoundTimer <= 0)
        {
            _caveInSoundTimer = C.CaveInSoundGap;
            PlaySound(SfxCue.CaveIn, 0.95 * (0.3 + 0.7 * GainAt(cx, (floor + 0.5) * C.TS)), Scatter(1.4));
        }
        if (MinerInColumn(x, roofRow, floor)) DamageMiner(C.CaveInDamage, "Buried in a cave-in");
    }

    /// <summary>True when the miner's collider overlaps the cell.</summary>
    private bool MinerInCell(int x, int y)
    {
        Miner m = Miner;
        return m.Right > x * C.TS && m.Left < (x + 1) * C.TS
            && m.Bottom > y * C.TS && m.Top < (y + 1) * C.TS;
    }

    /// <summary>
    /// True when the miner's collider is inside the column of the working a falling roof just dropped
    /// into — anywhere from just under the roof down to the floor it lands on, so a miner on a ladder
    /// in that column is caught as surely as one standing under it.
    /// </summary>
    private bool MinerInColumn(int x, int roofRow, int floor)
    {
        Miner m = Miner;
        return m.Right > x * C.TS && m.Left < (x + 1) * C.TS
            && m.Bottom > (roofRow + 1) * C.TS - 1 && m.Top < (floor + 1) * C.TS;
    }
}
