using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.Input;
using GoldFever.World;

namespace GoldFever.Gameplay;

public sealed partial class Game
{
    // ------------------------------------------------------------------ digging

    private void UpdateDigging(double dt, InputState input)
    {
        Miner m = Miner;
        if (m.SwingCooldown > 0) m.SwingCooldown -= dt;

        if (m.SwingTime > 0)
        {
            m.SwingTime -= dt;
            if (!m.SwingHitDone && m.SwingTime <= C.SwingDuration * C.SwingHitRemaining)
            {
                m.SwingHitDone = true;
                ApplySwingHit();
            }
            if (m.SwingTime < 0) m.SwingTime = 0;
            return;
        }

        if (!input.DigHeld || m.SwingCooldown > 0) return;
        if (Exhausted)
        {
            ShowToast("Too exhausted to swing — eat some bread or head up!", 2.0);
            return;
        }

        ComputeDigTarget(input, out int tx, out int ty, out int dirX, out int dirY);
        // The coarse-aim fallback is for a miner who is not steering the pick at all. Once the stick
        // or the keys push a direction the aim is deliberate, so a swing that finds open air there
        // whistles past for nothing instead of being quietly retargeted onto the cell beside it:
        // a redirected swing bites rock and spends the full energy of a real one, which is exactly
        // the swing the miner did not ask for.
        bool steering = input.AimX != 0 || input.AimY != 0 || input.MoveX != 0 || input.MoveY != 0;
        TryDigFallback(ref tx, ref ty, dirX, dirY, keyboardAim: !steering);
        m.TargetX = tx;
        m.TargetY = ty;
        m.DigDirX = dirX;
        m.DigDirY = dirY;
        if (dirX != 0) m.Facing = dirX;
        m.SwingTime = C.SwingDuration;
        m.SwingCooldown = Gear.PickCooldown[PickTier];
        m.SwingHitDone = false;
        PlaySound(SfxCue.PickSwing, 0.45, Scatter(2.5));
    }

    /// <summary>
    /// Picks the cell the pickaxe swings at. While standing the miner is two cells tall, so a
    /// sideways swing can reach the cell beside his head (upper), his body (middle) or the
    /// floor-level cell next to his feet (lower diagonal).
    /// </summary>
    private void ComputeDigTarget(InputState input, out int tx, out int ty, out int dirX, out int dirY)
    {
        Miner m = Miner;
        int col = (int)Math.Floor(m.X / C.TS);
        int rowTop = (int)Math.Floor((m.Bottom - m.Height) / C.TS); // top row of the collider
        int rowBot = (int)Math.Floor((m.Bottom - 2) / C.TS);         // bottom row of the collider
        dirX = 0;
        dirY = 0;

        double ax = input.AimX, ay = input.AimY;
        if (Math.Abs(ax) > 0.001 || Math.Abs(ay) > 0.001)
        {
            // pointer / stick: 8-way aim with upper and lower side cells
            if (Math.Abs(ax) > Math.Abs(ay) * 0.8)
            {
                dirX = ax > 0 ? 1 : -1;
                tx = col + dirX;
                if (ay < -0.45) { dirY = -1; ty = rowTop; }        // upper side cell (head level)
                else if (ay > 0.45) { dirY = 1; ty = rowBot + 1; } // lower side cell (floor level)
                else ty = rowBot;                                   // body level
            }
            else
            {
                dirY = ay > 0 ? 1 : -1;
                tx = col;
                ty = dirY < 0 ? rowTop - 1 : rowBot + 1;
            }
            return;
        }

        // keyboard / d-pad without a pointer direction
        if (input.MoveY < -0.5) { dirY = -1; tx = col; ty = rowTop - 1; }
        else if (input.MoveY > 0.5) { dirY = 1; tx = col; ty = rowBot + 1; }
        else { dirX = m.Facing; tx = col + dirX; ty = rowBot; }
    }

    /// <summary>
    /// Coarse-aim fallback for a miner who is not steering the pick: when the cell in front of him
    /// is empty and neither the pointer nor the stick nor the keys are pushing a direction, the
    /// swing is tried on the upper / lower cells beside it instead of being wasted on open air.
    /// </summary>
    private void TryDigFallback(ref int tx, ref int ty, int dirX, int dirY, bool keyboardAim)
    {
        if (!keyboardAim || IsHittable(tx, ty)) return;
        Miner m = Miner;
        int col = (int)Math.Floor(m.X / C.TS);
        int rowTop = (int)Math.Floor((m.Bottom - m.Height) / C.TS);
        int rowBot = (int)Math.Floor((m.Bottom - 2) / C.TS);
        (int x, int y)[] alternatives = dirY < 0
            ? new[] { (col + m.Facing, rowTop) }
            : dirY > 0
                ? new[] { (col + m.Facing, rowBot + 1), (col + m.Facing, rowBot) }
                : new[] { (col + dirX, rowTop), (col + dirX, rowBot + 1) };
        foreach ((int x, int y) in alternatives)
        {
            if (!IsHittable(x, y)) continue;
            tx = x;
            ty = y;
            return;
        }
    }

    private bool IsHittable(int x, int y) => Tiles.IsSolid(World.TypeAt(x, y));

    private void ApplySwingHit()
    {
        Miner m = Miner;
        int tx = m.TargetX, ty = m.TargetY;
        if (!World.InBounds(tx, ty)) return;
        Cell cell = World.Cells[tx, ty];
        TileType type = cell.Type;
        double cx = (tx + 0.5) * C.TS, cy = (ty + 0.5) * C.TS;

        if (!Tiles.IsSolid(type))
        {
            // nothing but air: the blade whistles past instead of biting. A swing that bites no rock
            // costs no energy at all — only the bites below (and the hopeless clang off a hard
            // boulder) are paid for, so flailing at a gap the miner has already opened is free
            SpawnHitParticles(tx, ty, type, 3);
            PlaySound(SfxCue.PickWhiff, 0.3 * (0.45 + 0.55 * GainAt(cx, cy)), Scatter(2.0));
            return;
        }

        if (type == TileType.BoulderHard)
        {
            SpendEnergy(0.3);
            SpawnSparks(cx, cy, 8);
            Shake = Math.Max(Shake, 0.16);
            PlaySound(SfxCue.PickClang, 0.9 * (0.45 + 0.55 * GainAt(cx, cy)), Scatter(1.0));
            ShowToast("Too hard for the pick — use TNT!", 1.8);
            return;
        }

        double dmg = Gear.PickDamage[PickTier] * (0.92 + _rng.NextDouble() * 0.16);
        World.AddDamage(tx, ty, (float)dmg);
        SpendEnergy(Gear.PickEnergy[PickTier]);
        int depth = ty - C.SurfaceRow;
        double hardness = Tiles.Hardness(type, depth);
        SpawnHitParticles(tx, ty, type, 4);
        Shake = Math.Max(Shake, 0.07);

        // what the bit went into decides the sound: soil thuds, stone chips, timber knocks, ore rings
        SfxCue strike = StrikeCue(type);
        double pitch = strike == SfxCue.PickOre ? OrePitch((ItemKind)cell.Ore) : 0;
        PlaySound(strike, 0.8 * (0.45 + 0.55 * GainAt(cx, cy)), pitch + Scatter(2.0));

        if (cell.Damage + dmg >= hardness)
            BreakCell(tx, ty);
    }

    /// <summary>
    /// The sound of the bit biting into a cell. The mine is made of very different stuff, so a miner
    /// can hear what lies in front of him before he opens it — and a hard boulder only ever rings.
    /// </summary>
    private static SfxCue StrikeCue(TileType type) => type switch
    {
        TileType.Grass or TileType.Dirt or TileType.Sandy or TileType.Clay or TileType.Mud
            or TileType.Red or TileType.Mossy => SfxCue.PickDirt,
        TileType.Timber or TileType.Bridge => SfxCue.PickWood,
        TileType.Ore => SfxCue.PickOre,
        TileType.Gem or TileType.Artifact => SfxCue.PickGem,
        _ => SfxCue.PickHit,      // stone, sandstone, the cracked seam and the soft boulder
    };

    /// <summary>Cheap ore rings low and gold rings high, so the vein says what it holds.</summary>
    private static double OrePitch(ItemKind ore) => ore switch
    {
        ItemKind.Coal => -4.0,
        ItemKind.Copper => -1.0,
        ItemKind.Silver => 2.0,
        ItemKind.Gold => 4.0,
        _ => 0.0,
    };

    private void BreakCell(int x, int y)
    {
        Cell cell = World.Cells[x, y];
        TileType type = cell.Type;
        bool loot = type == TileType.Ore || type == TileType.Gem || type == TileType.Artifact;
        if (loot) SpawnDrop((ItemKind)cell.Ore, (x + 0.5) * C.TS, (y + 0.5) * C.TS);
        World.SetCell(x, y, TileType.Air, cell.Variant);
        SpawnBurst(x, y, type, loot ? 14 : 10);
        PlaySound(BreakCue(type), 0.85 * (0.4 + 0.6 * GainAt((x + 0.5) * C.TS, (y + 0.5) * C.TS)), Scatter(2.0));
        // whatever was resting on this cell is hanging in the air now
        DisturbRoof(x, y);
    }

    /// <summary>What a cell sounds like when it finally gives way: soil collapses, timber cracks, a gem shatters.</summary>
    private static SfxCue BreakCue(TileType type) => type switch
    {
        TileType.Grass or TileType.Dirt or TileType.Sandy or TileType.Clay or TileType.Mud
            or TileType.Red or TileType.Mossy => SfxCue.DirtBreak,
        TileType.Timber or TileType.Bridge => SfxCue.WoodBreak,
        TileType.Gem or TileType.Artifact => SfxCue.GemBreak,
        _ => SfxCue.RockBreak,    // stone, sandstone, ore and the boulders
    };

    private void SpawnDrop(ItemKind kind, double x, double y)
    {
        ItemInfo info = Items.Get(kind);
        Drops.Add(new DroppedItem
        {
            Kind = kind,
            Variant = _rng.Next(0, info.Sprites.Length),
            X = x,
            Y = y + 8,
            VY = -150 - _rng.NextDouble() * 70,
        });
    }
}
