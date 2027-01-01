using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.World;

namespace GoldFever.Gameplay;

public sealed partial class Game
{
    // ------------------------------------------------------------------ placing things

    private bool FindPlaceCell(out int tx, out int ty, bool allowWater = false)
    {
        Miner m = Miner;
        int standRow = (int)Math.Floor((m.Bottom - 1) / C.TS);
        int ownCol = (int)Math.Floor(m.X / C.TS);
        int frontCol = ownCol + m.Facing; // always the adjacent column, never the miner's own cell
        (int, int)[] candidates =
        {
            (frontCol, standRow),
            (frontCol, standRow - 1),
            (frontCol, standRow + 1),
            (ownCol, standRow + 1),
            (ownCol, standRow - 1),
        };
        foreach ((int cx, int cy) in candidates)
        {
            if (!World.InBounds(cx, cy)) continue;
            TileType t = World.TypeAt(cx, cy);
            if (t == TileType.Air || (allowWater && t == TileType.Water)) { tx = cx; ty = cy; return true; }
        }
        tx = ty = 0;
        return false;
    }

    private void TryPlaceTnt()
    {
        if (Pack.Count(ItemKind.TNT) <= 0)
        {
            ShowToast("No TNT — buy some at the store", 1.6);
            return;
        }
        if (!FindPlaceCell(out int tx, out int ty))
        {
            ShowToast("No room to place the TNT", 1.6);
            return;
        }
        foreach (PlacedTnt existing in Tnts)
            if (existing.CellX == tx && existing.CellY == ty) { ShowToast("TNT already there!", 1.4); return; }
        Pack.Remove(ItemKind.TNT);
        Tnts.Add(new PlacedTnt { CellX = tx, CellY = ty, Fuse = C.TntFuse });
        PlaySound(SfxCue.Fuse, 0.7 * (0.5 + 0.5 * GainAt((tx + 0.5) * C.TS, (ty + 0.5) * C.TS)), Scatter(1.5));
        ShowToast("Fuse lit — get clear!", 1.8);
    }

    private void TryPlaceTimber()
    {
        if (Pack.Count(ItemKind.Timber) <= 0)
        {
            ShowToast("No ceiling supports — buy some at the store", 1.6);
            return;
        }
        if (!FindPlaceCell(out int tx, out int ty))
        {
            ShowToast("No room for a ceiling support", 1.6);
            return;
        }
        Pack.Remove(ItemKind.Timber);
        World.SetCell(tx, ty, TileType.Timber, 0);
        SpawnDust((tx + 0.5) * C.TS, (ty + 1) * C.TS, 5);
        PlaySound(SfxCue.PlaceWood, 0.75, Scatter(1.5));
        ShowToast("Ceiling support placed", 1.2);
    }

    /// <summary>
    /// A bridge plank always goes on the miner's floor level: the cell beside the one he stands on,
    /// in the direction he faces. It never climbs up to head height or drops into the pit, so a
    /// plank only ever closes the next step of the gap he is walking over.
    /// </summary>
    private bool FindBridgeCell(out int tx, out int ty)
    {
        Miner m = Miner;
        tx = (int)Math.Floor(m.X / C.TS) + m.Facing;
        ty = FeetRow; // the row of the floor he stands on
        if (!World.InBounds(tx, ty)) return false;
        TileType t = World.TypeAt(tx, ty);
        return t == TileType.Air || t == TileType.Water;
    }

    private void TryPlaceBridge()
    {
        if (Pack.Count(ItemKind.Bridge) <= 0)
        {
            ShowToast("No bridge planks — buy some at the store", 1.6);
            return;
        }
        if (!FindBridgeCell(out int tx, out int ty))
        {
            ShowToast("No room for a bridge plank", 1.6);
            return;
        }
        Pack.Remove(ItemKind.Bridge);
        World.SetCell(tx, ty, TileType.Bridge, 0);
        SpawnDust((tx + 0.5) * C.TS, (ty + 0.5) * C.TS, 4);
        PlaySound(SfxCue.PlaceWood, 0.7, 2 + Scatter(1.5));
        ShowToast("Bridge plank placed", 1.2);
    }

    private void TryPlacePump()
    {
        if (Pack.Count(ItemKind.Pump) <= 0)
        {
            ShowToast("No hand pump — buy one at the store", 1.6);
            return;
        }
        if (!FindPlaceCell(out int tx, out int ty, allowWater: true))
        {
            ShowToast("No room for the pump", 1.6);
            return;
        }
        foreach (PlacedPump existing in Pumps)
            if (existing.CellX == tx && existing.CellY == ty) { ShowToast("A pump is already there", 1.4); return; }
        Pack.Remove(ItemKind.Pump);
        Pumps.Add(new PlacedPump { CellX = tx, CellY = ty });
        int drained = DrainWaterAround(tx, ty);
        PlaySound(SfxCue.PlaceMetal, 0.75, Scatter(1.0));
        if (drained > 0) PlaySound(SfxCue.Pump, 0.6);
        ShowToast(drained > 0 ? $"Pump placed — drained {drained} cells of water" : "Pump placed", 1.6);
    }

    /// <summary>
    /// An elevator shaft goes in the columns beside the miner, on the floor level he stands on —
    /// the same spot a bridge plank would take. The shaft is <see cref="C.ElevatorShaftCols"/> tiles
    /// wide so the lift car has room to ride in it: it sinks straight down from there, opens its
    /// mouth <see cref="C.ElevatorHeadroomTiles"/> rows above the miner's feet so the cage fits at
    /// the top of the run, and leaves his own column standing so he can still walk up to it.
    /// <paramref name="tx"/> is the centre column of the shaft.
    /// </summary>
    private bool FindElevatorCell(out int tx, out int ty, out int bottomRow)
    {
        Miner m = Miner;
        int facing = m.Facing >= 0 ? 1 : -1;
        tx = (int)Math.Floor(m.X / C.TS) + facing * (C.ElevatorShaftCols / 2 + 1);
        ty = FeetRow;
        bottomRow = Math.Min(ty + C.ElevatorShaftTiles, MineWorld.H - 2);
        if (bottomRow - ty < 5) return false;                   // no room to sink a useful shaft here
        int left = tx - C.ElevatorShaftCols / 2;
        int right = left + C.ElevatorShaftCols - 1;
        if (left < 0 || right >= MineWorld.W) return false;
        foreach (PlacedElevator e in Elevators)
            if (ty <= e.BottomRow && bottomRow >= e.TopRow && left <= e.RightCol && right >= e.LeftCol) return false;
        return true;
    }

    private void TryPlaceElevator()
    {
        if (Pack.Count(ItemKind.ElevatorShaft) <= 0)
        {
            ShowToast("No elevator shaft — buy one at the store", 1.6);
            return;
        }
        if (!FindElevatorCell(out int tx, out int ty, out int bottomRow))
        {
            ShowToast("No room for an elevator shaft here", 1.6);
            return;
        }
        Pack.Remove(ItemKind.ElevatorShaft);
        int left = tx - C.ElevatorShaftCols / 2;
        int right = left + C.ElevatorShaftCols - 1;
        // the shaft is wide enough for the car: every column is carved down and floored at the bottom
        for (int c = left; c <= right; c++)
        {
            for (int y = ty; y < bottomRow; y++) World.SetCell(c, y, TileType.Air);
            if (!World.IsSolid(c, bottomRow)) World.SetCell(c, bottomRow, TileType.Timber, 0);
        }
        // ... and its mouth is opened above the miner's level so the cage rises into open shaft,
        // together with the rows the timber head frame stands in: the posts, the beam and the
        // pulley hang in open air instead of being drawn over solid rock
        int openTop = ty - C.ElevatorHeadroomTiles - C.ElevatorFrameTiles;
        for (int y = Math.Max(0, openTop); y <= ty - 1; y++)
        {
            for (int c = left; c <= right; c++)
            {
                TileType t = World.TypeAt(c, y);
                if (Tiles.IsSolid(t) || t == TileType.Ladder) World.SetCell(c, y, TileType.Air);
            }
        }
        Elevators.Add(new PlacedElevator { Col = tx, TopRow = ty, BottomRow = bottomRow, CarY = ty * C.TS });
        SpawnDust((tx + 0.5) * C.TS, (ty + 1) * C.TS, 8);
        PlaySound(SfxCue.PlaceMetal, 0.85, Scatter(0.8));
        ShowToast($"Elevator shaft sunk {(bottomRow - ty) * C.DepthFeetPerTile} ft down", 1.8);
    }

    /// <summary>
    /// Ladder placement works differently from the other buildables: the ladder goes into the cell
    /// the miner is standing in, never beside him. While he is already hanging on a ladder the only
    /// legal cell is directly on top of the ladder he is climbing, so repeated placements stack the
    /// ladder upwards.
    /// </summary>
    private bool FindLadderCell(out int tx, out int ty, out bool extending)
    {
        Miner m = Miner;
        int ownCol = (int)Math.Floor(m.X / C.TS);
        int feetRow = (int)Math.Floor((m.Bottom - 1) / C.TS);
        int headRow = (int)Math.Floor((m.Top + 4) / C.TS);

        // topmost ladder cell the miner's body covers in his own column
        int ladderTop = int.MaxValue;
        for (int r = feetRow; r >= headRow; r--)
            if (World.IsLadder(ownCol, r)) ladderTop = r;

        extending = ladderTop != int.MaxValue;
        int row = feetRow; // standing on solid ground: his own cell
        if (extending)
        {
            int top = ladderTop;
            while (World.IsLadder(ownCol, top - 1)) top--; // climb to the top of the ladder column
            row = top - 1;                                 // ... and stack the new one on top of it
        }

        tx = ownCol;
        ty = row;
        if (!World.InBounds(tx, ty)) return false;
        TileType t = World.TypeAt(tx, ty);
        return t == TileType.Air || t == TileType.Water;
    }

    private void TryPlaceLadder()
    {
        if (Pack.Count(ItemKind.Ladder) <= 0)
        {
            ShowToast("No ladders — they are cheap at the store", 1.6);
            return;
        }
        if (!FindLadderCell(out int tx, out int ty, out bool extending))
        {
            ShowToast(extending ? "No room to extend the ladder upwards" : "No room for a ladder here", 1.6);
            return;
        }
        if (World.TypeAt(tx, ty) == TileType.Ladder)
        {
            ShowToast("There is already a ladder there", 1.2);
            return;
        }
        Pack.Remove(ItemKind.Ladder);
        // the rung goes up in the cell the miner is standing in, and that cell may be holding water:
        // water runs through a ladder, so the mass is poured back in after the cell is rewritten
        float wet = World.Cells[tx, ty].Water;
        World.SetCell(tx, ty, TileType.Ladder, 0);
        if (wet > 0f) World.SetWater(tx, ty, wet);
        SpawnDust((tx + 0.5) * C.TS, (ty + 1) * C.TS, 4);
        PlaySound(SfxCue.PlaceWood, 0.65, Scatter(1.5));
        ShowToast("Ladder placed", 1.2);
    }

    /// <summary>
    /// Uses one unit of the given item: a buildable is placed beside the miner, a bread roll is eaten
    /// and a bottle of lamp oil is poured into the lantern.
    /// </summary>
    public bool TryPlaceItem(ItemKind kind)
    {
        switch (kind)
        {
            case ItemKind.Ladder: TryPlaceLadder(); return true;
            case ItemKind.Timber: TryPlaceTimber(); return true;
            case ItemKind.Bridge: TryPlaceBridge(); return true;
            case ItemKind.TNT: TryPlaceTnt(); return true;
            case ItemKind.Pump: TryPlacePump(); return true;
            case ItemKind.ElevatorShaft: TryPlaceElevator(); return true;
            case ItemKind.Oil: TryUseOil(); return true;
            case ItemKind.Bread: TryEatBread(); return true;
            default: return false;
        }
    }

    /// <summary>
    /// Pumps the water out of every open cell around a pump (called on placement and periodically):
    /// flooded cells turn back into air and the shallow sheets between them dry up as well, so the
    /// shaft the pump stands in stays workable.
    /// </summary>
    public int DrainWaterAround(int cellX, int cellY)
    {
        const double radius = 3.4;
        int r = (int)Math.Ceiling(radius);
        int drained = 0;
        for (int y = cellY - r; y <= cellY + r; y++)
        {
            for (int x = cellX - r; x <= cellX + r; x++)
            {
                if (!World.InBounds(x, y)) continue;
                Cell cell = World.Cells[x, y];
                if (cell.Water <= 0f) continue;
                double dx = x - cellX, dy = y - cellY;
                if (dx * dx + dy * dy > radius * radius) continue;
                // a ladder standing in a flood is pumped dry with the rest of the shaft: water runs
                // through the rungs, so a rung that is left wet is water the pump did not shift
                bool flooded = cell.Type == TileType.Water
                    || (cell.Type == TileType.Ladder && cell.Water >= WaterFlow.WetMass);
                World.SetWater(x, y, 0);
                if (!flooded) continue; // a shallow sheet is simply dried up
                drained++;
                if (drained <= 24)
                {
                    SpawnParticle((x + 0.5) * C.TS, (y + 0.5) * C.TS,
                        (float)(_rng.NextDouble() * 70 - 35), (float)(-30 - _rng.NextDouble() * 50),
                        0.45, 3.4, 150, 210, 240, 3);
                }
            }
        }
        return drained;
    }

    public void ShowToast(string text, double seconds)
    {
        Toast = text;
        ToastTimer = seconds;
    }
}
