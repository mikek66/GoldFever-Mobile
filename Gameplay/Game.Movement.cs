using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.Input;
using GoldFever.World;

namespace GoldFever.Gameplay;

public sealed partial class Game
{
    // ------------------------------------------------------------------ movement

    private void UpdateMiner(double dt, InputState input)
    {
        Miner m = Miner;
        m.AnimTime += dt;
        bool exhausted = Exhausted;

        // crawl when there is not enough headroom to stand (1-tile-high passages),
        // or when the player holds Down while standing on solid ground
        bool onLift = IsOnElevator(m);
        bool crouchRequest = input.MoveY > 0.5 && m.OnGround && !m.OnLadder && !onLift;
        m.Crawling = !StandingFits(m) || crouchRequest;

        int cx = (int)Math.Floor(m.X / C.TS);
        int feetRow = (int)Math.Floor((m.Bottom - 1) / C.TS);
        int midRow = (int)Math.Floor(m.CenterY / C.TS);
        int headRow = (int)Math.Floor((m.Top + 4) / C.TS);
        bool wasInWater = m.InWater;
        m.InWater = World.IsWater(cx, feetRow) || World.IsWater(cx, midRow);
        m.Submerged = World.IsWater(cx, headRow);
        if (m.InWater && !wasInWater) PlaySound(SfxCue.Splash, 0.55 * (0.4 + 0.6 * GainAt(m.X, m.CenterY)), Scatter(2.0));
        // a lift car in the shaft column takes precedence over any ladder left standing in it
        m.OnLadder = !onLift && (World.IsLadder(cx, feetRow) || World.IsLadder(cx, midRow) || World.IsLadder(cx, headRow));

        double moveX = input.MoveX;
        double moveY = input.MoveY;

        double speed = m.Crawling ? C.CrawlSpeed : (m.InWater ? C.WaterSpeed : C.WalkSpeed);
        if (exhausted) speed *= 0.62;
        double targetVx = moveX * speed;
        double accel = m.OnGround ? 2300 : 1500;
        m.VX = C.MoveTowards(m.VX, targetVx, accel * dt);
        if (Math.Abs(moveX) > 0.08 && !m.Swinging) m.Facing = moveX > 0 ? 1 : -1;

        // on a ladder the miner keeps his grip: when the climb keys are released he hangs on the
        // rung he reached instead of dropping back down the shaft. A jump is rising, so it still
        // lets go of the column, and stepping off the rungs lets gravity take over as usual.
        bool onLadder = m.OnLadder && !m.InWater;
        bool climbing = onLadder && Math.Abs(moveY) > 0.35;
        bool hanging = onLadder && !climbing && (m.Climbing || m.VY >= 0);
        if (climbing)
        {
            m.VY = moveY * C.ClimbSpeed;
            m.OnGround = false;
        }
        else if (hanging)
        {
            m.VY = 0;                       // hanging still: no gravity, no fall, no energy
        }
        else
        {
            m.VY += (m.InWater ? C.WaterGravity : C.Gravity) * dt;
            double maxFall = m.InWater ? C.MaxSink : C.MaxFall;
            if (m.VY > maxFall) m.VY = maxFall;
        }
        m.Climbing = climbing;

        if (input.JumpHeld && m.InWater && !exhausted)
            m.VY = -C.SwimUpSpeed;

        // jumping is not allowed while crawling; swimming up with the held jump button still works
        if (input.JumpPressed && !exhausted && !m.Crawling)
        {
            if (m.OnGround)
            {
                m.VY = -C.JumpSpeed;
                m.OnGround = false;
                SpendEnergy(C.JumpEnergy);
                SpawnDust(m.X, m.Bottom, 4);
                PlaySound(SfxCue.Jump, 0.5, Scatter(2.0));
            }
            else if (m.OnLadder && !m.InWater)
            {
                m.VY = -C.JumpSpeed * 0.78;
                m.OnLadder = false;
                m.Climbing = false;         // the hop lets go of the rungs
                SpendEnergy(C.JumpEnergy);
                PlaySound(SfxCue.Jump, 0.4, Scatter(2.0));
            }
            else if (m.InWater)
            {
                m.VY = -C.JumpSpeed * 0.82; // hop out of the water onto a ledge
                SpendEnergy(C.JumpEnergy);
                PlaySound(SfxCue.Splash, 0.4, Scatter(2.0));
            }
        }

        double dx = m.VX * dt;
        if (dx != 0)
        {
            m.X += dx;
            ResolveX(dx);
        }

        double prevVy = m.VY;
        double dy = m.VY * dt;
        bool wasGround = m.OnGround;
        m.Y += dy;
        ResolveY(dy);
        if (m.OnGround && !wasGround && prevVy > 430)
        {
            m.LandTimer = 0.2;
            SpawnDust(m.X, m.Bottom, 8);
            PlaySound(SfxCue.Land, C.Clamp(prevVy / 780.0, 0.35, 1.0) * (0.45 + 0.55 * GainAt(m.X, m.Bottom)), Scatter(1.5));
        }
        if (m.LandTimer > 0) m.LandTimer -= dt;

        m.X = C.Clamp(m.X, C.MinerHalfW + 1, MineWorld.W * C.TS - C.MinerHalfW - 1);
    }

    /// <summary>True when the miner's full standing height fits at his current position.</summary>
    private bool StandingFits(Miner m)
    {
        int colL = (int)Math.Floor((m.Left + 1) / C.TS);
        int colR = (int)Math.Floor((m.Right - 1) / C.TS);
        int rowT = (int)Math.Floor((m.Bottom - C.MinerHeight) / C.TS);
        int rowB = (int)Math.Floor((m.Bottom - 2) / C.TS);
        for (int r = rowT; r <= rowB; r++)
            for (int c = colL; c <= colR; c++)
                if (World.IsSolid(c, r)) return false;
        return true;
    }

    private void ResolveX(double dx)
    {
        Miner m = Miner;
        // the top 11px of the collider is head room: it lets the miner crawl through
        // tunnels he has just dug at torso height
        int top = (int)Math.Floor((m.Top + 11) / C.TS);
        int bottom = (int)Math.Floor((m.Bottom - 2) / C.TS);
        if (dx > 0)
        {
            int col = (int)Math.Floor(m.Right / C.TS);
            for (int r = top; r <= bottom; r++)
                if (World.IsSolid(col, r)) { m.X = col * C.TS - C.MinerHalfW - 0.01; m.VX = 0; break; }
        }
        else
        {
            int col = (int)Math.Floor(m.Left / C.TS);
            for (int r = top; r <= bottom; r++)
                if (World.IsSolid(col, r)) { m.X = (col + 1) * C.TS + C.MinerHalfW + 0.01; m.VX = 0; break; }
        }
    }

    private void ResolveY(double dy)
    {
        Miner m = Miner;
        int left = (int)Math.Floor((m.Left + 1) / C.TS);
        int right = (int)Math.Floor((m.Right - 1) / C.TS);
        if (dy >= 0)
        {
            int row = (int)Math.Floor(m.Bottom / C.TS);
            double prevBottom = m.Bottom - dy;
            for (int c = left; c <= right; c++)
            {
                bool solid = World.IsSolid(c, row);
                // one-way bridge planks only catch the miner when he is falling onto them from above
                bool bridge = !solid && World.TypeAt(c, row) == TileType.Bridge && prevBottom <= row * C.TS + 1.0;
                if (solid || bridge)
                {
                    m.Y = row * C.TS;
                    if (m.VY > 0) m.VY = 0;
                    m.OnGround = true;
                    return;
                }
            }
            // a placed elevator car is a moving one-way platform under the miner's feet
            if (ElevatorPlatform(m, prevBottom, out PlacedElevator? lift))
            {
                m.Y = lift!.CarY;
                if (m.VY > 0) m.VY = 0;
                m.OnGround = true;
                return;
            }
            if (dy > 0) m.OnGround = false;
        }
        else
        {
            int row = (int)Math.Floor(m.Top / C.TS);
            for (int c = left; c <= right; c++)
            {
                if (World.IsSolid(c, row))
                {
                    m.Y = (row + 1) * C.TS + C.MinerHeight;
                    m.VY = 0;
                    break;
                }
            }
            m.OnGround = false;
        }
    }
}
