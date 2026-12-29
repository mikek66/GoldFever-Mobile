using System.Windows.Media;
using GoldFever.Core;
using GoldFever.World;

namespace GoldFever.Gameplay;

public sealed partial class Game
{
    // ------------------------------------------------------------------ particles & floaters

    private void SpawnParticle(double x, double y, float vx, float vy, double life, double size,
        byte r, byte g, byte b, byte kind)
    {
        if (Particles.Count > 900) return;
        Particles.Add(new Particle
        {
            X = x, Y = y, VX = vx, VY = vy, Life = life, MaxLife = life, Size = size,
            R = r, G = g, B = b, Kind = kind,
        });
    }

    private void SpawnBurst(int cellX, int cellY, TileType type, int count)
    {
        var (r, g, b) = Tiles.DebrisColor(type);
        double cx = (cellX + 0.5) * C.TS, cy = (cellY + 0.5) * C.TS;
        for (int i = 0; i < count; i++)
        {
            double a = _rng.NextDouble() * Math.PI * 2;
            double sp = 40 + _rng.NextDouble() * 190;
            SpawnParticle(cx + (_rng.NextDouble() - 0.5) * C.TS * 0.6, cy + (_rng.NextDouble() - 0.5) * C.TS * 0.6,
                (float)(Math.Cos(a) * sp), (float)(Math.Sin(a) * sp - 90),
                0.32 + _rng.NextDouble() * 0.4, 3 + _rng.NextDouble() * 4,
                (byte)Math.Min(255, r + _rng.Next(-18, 22)),
                (byte)Math.Min(255, g + _rng.Next(-18, 22)),
                (byte)Math.Min(255, b + _rng.Next(-18, 22)), 0);
        }
    }

    private void SpawnHitParticles(int cellX, int cellY, TileType type, int count)
    {
        if (!Tiles.IsSolid(type))
        {
            double cx0 = (cellX + 0.5) * C.TS, cy0 = (cellY + 0.5) * C.TS;
            for (int i = 0; i < count; i++)
                SpawnParticle(cx0, cy0, (float)(_rng.NextDouble() * 120 - 60), (float)(-40 - _rng.NextDouble() * 40),
                    0.25, 2.5, 150, 150, 150, 1);
            return;
        }
        var (r, g, b) = Tiles.DebrisColor(type);
        double cx = (cellX + 0.5) * C.TS, cy = (cellY + 0.5) * C.TS;
        for (int i = 0; i < count; i++)
        {
            double a = _rng.NextDouble() * Math.PI * 2;
            double sp = 30 + _rng.NextDouble() * 110;
            SpawnParticle(cx, cy, (float)(Math.Cos(a) * sp), (float)(Math.Sin(a) * sp - 60),
                0.22 + _rng.NextDouble() * 0.2, 2.5 + _rng.NextDouble() * 2.5, r, g, b, 0);
        }
    }

    private void SpawnDust(double x, double y, int count)
    {
        for (int i = 0; i < count; i++)
        {
            SpawnParticle(x + (_rng.NextDouble() - 0.5) * 24, y - 2, (float)(_rng.NextDouble() * 70 - 35),
                (float)(-20 - _rng.NextDouble() * 40), 0.4 + _rng.NextDouble() * 0.3, 5 + _rng.NextDouble() * 5,
                150, 140, 124, 2);
        }
    }

    private void SpawnSparks(double x, double y, int count)
    {
        for (int i = 0; i < count; i++)
        {
            double a = _rng.NextDouble() * Math.PI * 2;
            double sp = 80 + _rng.NextDouble() * 240;
            SpawnParticle(x, y, (float)(Math.Cos(a) * sp), (float)(Math.Sin(a) * sp),
                0.3 + _rng.NextDouble() * 0.25, 3 + _rng.NextDouble() * 2, 255, 210, 110, 1);
        }
    }

    public void Floater(string text, double x, double y, Color color)
    {
        Floaters.Add(new FloatText { Text = text, X = x, Y = y, Life = 1.15, Color = color });
    }
}
