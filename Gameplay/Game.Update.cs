using GoldFever.Core;
using GoldFever.Input;
using GoldFever.World;

namespace GoldFever.Gameplay;

public sealed partial class Game
{
    // ------------------------------------------------------------------ main update

    public void Update(double dt, InputState input)
    {
        dt = Math.Clamp(dt, 0.0, 0.05);

        Fade = C.MoveTowards(Fade, FadeTarget, dt * 3.4);
        if (_pendingTeleport && Fade >= 0.995)
        {
            Miner.PlaceAt(_teleportX, _teleportY);
            SnapCamera();
            _pendingTeleport = false;
            FadeTarget = 0;
        }
        if (ToastTimer > 0) ToastTimer -= dt;
        if (Shake > 0) Shake = Math.Max(0, Shake - dt * 2.2);
        if (_fullMsgCooldown > 0) _fullMsgCooldown -= dt;
        if (HurtFlash > 0) HurtFlash = Math.Max(0, HurtFlash - dt * 2.5);

        if (Screen != ScreenState.Playing)
        {
            UpdateEffects(dt);
            return;
        }

        ClockMinutes += dt * 1.5;

        UpdateBuildWheel(input);
        InputState control = input;
        if (BuildWheelOpen)
        {
            // the miner holds still while the build wheel is open; the world keeps running
            control.MoveX = 0;
            control.MoveY = 0;
            control.JumpPressed = false;
            control.JumpHeld = false;
            control.DigHeld = false;
            control.EatPressed = false;
            control.TntPressed = false;
            control.TimberPressed = false;
            control.LadderPressed = false;
            control.InteractPressed = false;
        }

        UpdateElevators(dt, control);
        UpdateMiner(dt, control);
        UpdateExploration();
        UpdateDigging(dt, control);
        UpdateWater(dt);
        UpdateBoulders(dt);
        UpdateLadders(dt);
        UpdateDrops(dt);
        UpdateTnt(dt);
        UpdatePumps(dt);
        UpdateEffects(dt);
        UpdateCamera(dt);
        UpdateStatus(dt, control);
        UpdateBreath(dt);
        UpdateInteraction(control);
    }

    private void UpdateEffects(double dt)
    {
        for (int i = Particles.Count - 1; i >= 0; i--)
        {
            Particle p = Particles[i];
            p.Life -= dt;
            if (p.Life <= 0) { Particles.RemoveAt(i); continue; }
            p.VY += (p.Kind == 2 ? -30 : 820) * dt;
            if (p.Kind == 1 || p.Kind == 3) { p.VX *= 1 - 2.2 * dt; p.VY *= 1 - 2.2 * dt; }
            p.X += p.VX * dt;
            p.Y += p.VY * dt;
            Particles[i] = p;
        }
        for (int i = Floaters.Count - 1; i >= 0; i--)
        {
            FloatText f = Floaters[i];
            f.Life -= dt;
            f.Y -= dt * 34;
            if (f.Life <= 0) Floaters.RemoveAt(i);
        }
        for (int i = Explosions.Count - 1; i >= 0; i--)
        {
            Explosions[i].Age += dt;
            if (Explosions[i].Age >= ExplosionFx.Duration) Explosions.RemoveAt(i);
        }
    }
}
