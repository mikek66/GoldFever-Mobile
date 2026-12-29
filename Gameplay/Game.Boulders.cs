using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.World;

namespace GoldFever.Gameplay;

public sealed partial class Game
{
    // ------------------------------------------------------------------ boulders

    private void UpdateBoulders(double dt)
    {
        _scratch.Clear();
        _scratch.AddRange(World.BoulderCells);
        foreach (int key in _scratch)
        {
            int x = key % MineWorld.W;
            int y = key / MineWorld.W;
            if (!Tiles.IsBoulder(World.TypeAt(x, y))) { _wiggle.Remove(key); continue; }
            if (World.BlocksFall(x, y + 1))
            {
                _wiggle.Remove(key);
                continue;
            }
            if (!_wiggle.TryGetValue(key, out double t))
            {
                _wiggle[key] = C.BoulderWiggleTime + _rng.NextDouble() * 0.45;
                SpawnDust((x + 0.5) * C.TS, (y + 1) * C.TS, 3);
                continue;
            }
            t -= dt;
            if (t <= 0)
            {
                _wiggle.Remove(key);
                StartFalling(x, y);
            }
            else
            {
                _wiggle[key] = t;
            }
        }

        for (int i = Boulders.Count - 1; i >= 0; i--)
        {
            FallingBoulder fb = Boulders[i];
            fb.VY += C.BoulderGravity * dt;
            if (fb.VY > C.BoulderMaxFall) fb.VY = C.BoulderMaxFall;
            fb.Angle += fb.VY * dt * 0.0011;

            double oldY = fb.Y;
            double newY = fb.Y + fb.VY * dt;
            int col = (int)Math.Floor(fb.X / C.TS);
            int startRow = (int)Math.Floor((oldY - 1) / C.TS) + 1;
            int endRow = (int)Math.Floor((newY - 1) / C.TS);
            bool landed = false;
            for (int r = startRow; r <= endRow; r++)
            {
                if (World.BlocksFall(col, r) || r >= MineWorld.H)
                {
                    fb.Y = r * C.TS;
                    landed = true;
                    break;
                }
            }
            if (!landed) fb.Y = newY;

            if (fb.VY > C.CrushSpeed && OverlapsMiner(fb))
            {
                Boulders.RemoveAt(i);
                KillMiner("Crushed by a falling boulder");
                continue;
            }

            if (landed)
            {
                int landRow = (int)Math.Max(0, Math.Round(fb.Y / C.TS) - 1);
                if (landRow >= 0 && landRow < MineWorld.H)
                {
                    if (OverlapsMiner(fb))
                    {
                        Boulders.RemoveAt(i);
                        KillMiner("Crushed by a falling boulder");
                        continue;
                    }
                    for (int t = Tnts.Count - 1; t >= 0; t--)
                        if (Tnts[t].CellX == col && Tnts[t].CellY == landRow) Tnts.RemoveAt(t);
                    World.SetCell(col, landRow, fb.Type, fb.Variant);
                    SpawnBurst(col, landRow, fb.Type, 9);
                }
                SpawnDust(fb.X, fb.Y, 10);
                Shake = Math.Max(Shake, 0.28);
                PlaySound(SfxCue.BoulderLand, 0.85 * (0.3 + 0.7 * GainAt(fb.X, fb.Y)), Scatter(1.0));
                Boulders.RemoveAt(i);
            }
        }
    }

    public bool TryGetBoulderWiggle(int x, int y, out double remaining)
        => _wiggle.TryGetValue(y * MineWorld.W + x, out remaining);

    private bool OverlapsMiner(FallingBoulder fb)
    {
        Miner m = Miner;
        return fb.X + 14 > m.Left + 1 && fb.X - 14 < m.Right - 1
            && fb.Y > m.Top && fb.Y - 28 < m.Bottom;
    }

    private void StartFalling(int x, int y)
    {
        Cell cell = World.Cells[x, y];
        World.SetCell(x, y, TileType.Air);
        Boulders.Add(new FallingBoulder
        {
            X = (x + 0.5) * C.TS,
            Y = (y + 1) * C.TS - 2,
            VY = 40,
            Type = cell.Type,
            Variant = cell.Variant,
        });
        SpawnDust((x + 0.5) * C.TS, (y + 1) * C.TS, 5);
        PlaySound(SfxCue.Rumble, 0.7 * GainAt((x + 0.5) * C.TS, (y + 0.5) * C.TS), Scatter(1.5));
    }
}
