using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.World;

namespace GoldFever.Gameplay;

public sealed partial class Game
{
    // ------------------------------------------------------------------ tnt

    private void UpdateTnt(double dt)
    {
        for (int i = Tnts.Count - 1; i >= 0; i--)
        {
            PlacedTnt t = Tnts[i];
            t.Age += dt;
            t.Fuse -= dt;
            if ((int)(t.Age * 30) % 4 == 0)
            {
                double sx = t.X + 6, sy = t.Y - C.TS + 4;
                SpawnParticle(sx, sy, (float)(_rng.NextDouble() * 80 - 40), (float)(-30 - _rng.NextDouble() * 60),
                    0.35, 3, 255, 205, 96, 1);
            }
            if (t.Fuse <= 0)
            {
                Tnts.RemoveAt(i);
                Explode(t);
            }
        }
    }

    private void Explode(PlacedTnt t)
    {
        double cx = t.X;
        double cy = t.Y - C.TS * 0.55;
        int bcx = (int)Math.Floor(cx / C.TS);
        int bcy = (int)Math.Floor(cy / C.TS);
        int r = (int)Math.Ceiling(C.TntRadius);
        List<(int x, int y)> opened = new();
        for (int y = bcy - r; y <= bcy + r; y++)
        {
            for (int x = bcx - r; x <= bcx + r; x++)
            {
                if (!World.InBounds(x, y)) continue;
                double dx = (x + 0.5) - cx / C.TS;
                double dy = (y + 0.5) - cy / C.TS;
                if (dx * dx + dy * dy > C.TntRadius * C.TntRadius) continue;
                Cell cell = World.Cells[x, y];
                TileType type = cell.Type;
                if (!Tiles.IsSolid(type) && type != TileType.Bridge) continue;
                if (type == TileType.Ore || type == TileType.Gem || type == TileType.Artifact)
                    SpawnDrop((ItemKind)cell.Ore, (x + 0.5) * C.TS, (y + 0.5) * C.TS);
                World.SetCell(x, y, TileType.Air, cell.Variant);
                SpawnBurst(x, y, type, 6);
                opened.Add((x, y));
            }
        }
        // the hole the blast has just opened may be wider than the rock overhead can arch across: the
        // roofs are checked once the whole blast is out of the way, so every column sees the same hole
        foreach ((int x, int y) in opened) DisturbRoof(x, y);

        for (int i = Tnts.Count - 1; i >= 0; i--)
        {
            PlacedTnt other = Tnts[i];
            double d = Math.Sqrt(Math.Pow(other.X - cx, 2) + Math.Pow(other.Y - C.TS * 0.5 - cy, 2)) / C.TS;
            if (d < C.TntRadius + 1.2 && other.Fuse > 0.22) other.Fuse = 0.22;
        }

        Explosions.Add(new ExplosionFx { X = cx, Y = cy, Radius = C.TntRadius });
        Shake = Math.Max(Shake, 1.0);
        PlaySound(SfxCue.Explosion, 0.95 * (0.3 + 0.7 * GainAt(cx, cy)), Scatter(1.0));
        for (int i = 0; i < 46; i++)
        {
            double a = _rng.NextDouble() * Math.PI * 2;
            double sp = 60 + _rng.NextDouble() * 330;
            bool smoke = i % 3 == 0;
            SpawnParticle(cx, cy, (float)(Math.Cos(a) * sp), (float)(Math.Sin(a) * sp * 0.8),
                0.5 + _rng.NextDouble() * 0.45, smoke ? 14 : 7,
                smoke ? (byte)70 : (byte)255, smoke ? (byte)66 : (byte)190, smoke ? (byte)60 : (byte)80,
                smoke ? (byte)2 : (byte)1);
        }

        double md = Math.Sqrt(Math.Pow(Miner.X - cx, 2) + Math.Pow(Miner.CenterY - cy, 2)) / C.TS;
        if (md < C.TntDamageRange)
        {
            double dmg = C.TntMaxDamage * (1.0 - md / C.TntDamageRange);
            if (dmg > 3) DamageMiner(dmg, "Caught in a TNT blast");
        }
    }

    private void DamageMiner(double dmg, string source, double shake = 0.55)
    {
        if (Screen != ScreenState.Playing) return;
        Health -= dmg;
        HurtFlash = 1;
        if (shake > 0) Shake = Math.Max(Shake, shake);
        Floater($"-{(int)dmg}", Miner.X, Miner.Top - 6, C.Danger);
        SpawnSparks(Miner.X, Miner.CenterY, 10);
        PlaySound(SfxCue.Hurt, 0.9, Scatter(1.0));
        if (Health <= 0)
        {
            Health = 0;
            KillMiner(source);
        }
    }

    private void KillMiner(string reason)
    {
        if (Screen != ScreenState.Playing) return;
        DeathReason = reason;
        LostValue = Pack.LoseAllLoot();
        SpawnBurst((int)(Miner.X / C.TS), (int)(Miner.CenterY / C.TS), TileType.Stone, 22);
        PlaySound(SfxCue.Death, 1.0);
        SetScreen(ScreenState.Dead);
    }

    public void ContinueAfterDeath()
    {
        Day++;
        ResetForMorning();
        SetScreen(ScreenState.Playing);
        ShowToast($"You wake up bruised — day {Day}", 2.6);
        PlaySound(SfxCue.Sleep, 0.6);
    }
}
