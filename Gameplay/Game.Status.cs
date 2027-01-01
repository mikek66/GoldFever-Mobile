using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.Input;
using GoldFever.World;

namespace GoldFever.Gameplay;

public sealed partial class Game
{
    // ------------------------------------------------------------------ camera

    private void SnapCamera()
    {
        (double tx, double ty) = CameraTarget();
        CamX = C.Clamp(tx, ViewW / 2, MineWorld.W * C.TS - ViewW / 2);
        CamY = C.Clamp(ty, ViewH / 2, MineWorld.H * C.TS - ViewH / 2);
    }

    private (double x, double y) CameraTarget()
    {
        double tx = Miner.X + Miner.Facing * 26;
        double ty = Miner.CenterY - 12 + (Miner.VY > 180 ? 30 : 0);
        return (tx, ty);
    }

    private void UpdateCamera(double dt)
    {
        (double tx, double ty) = CameraTarget();
        CamX = C.ApproachExp(CamX, tx, 7.5, dt);
        CamY = C.ApproachExp(CamY, ty, 6.0, dt);
        double halfW = ViewW / 2, halfH = ViewH / 2;
        CamX = C.Clamp(CamX, halfW, MineWorld.W * C.TS - halfW);
        CamY = C.Clamp(CamY, halfH, MineWorld.H * C.TS - halfH);
    }

    // ------------------------------------------------------------------ status drains & pickups

    private void UpdateStatus(double dt, InputState input)
    {
        Miner m = Miner;

        // daylight is free: walking, climbing, swimming and swinging cost nothing above ground,
        // so only the time spent in the mine drains energy and lamp oil
        if (Underground)
        {
            double drain = 0;
            if (Math.Abs(m.VX) > 25) drain += C.WalkEnergyPerSec;
            if (m.OnLadder && Math.Abs(m.VY) > 20) drain += C.ClimbEnergyPerSec;
            if (m.InWater) drain += HasPump ? C.WaterEnergyPerSecPumped : C.WaterEnergyPerSec;
            SpendEnergy(drain * dt);
            Fuel = Math.Max(0, Fuel - C.FuelPerSec * dt);
        }

        int feetRow = FeetRow;
        if (feetRow > World.DeepestRowReached) World.DeepestRowReached = feetRow;
        if (DepthFeet > DeepestDepthFeet) DeepestDepthFeet = DepthFeet;

        if (input.EatPressed) TryEatBread();

        if (input.TntPressed) TryPlaceTnt();
        if (input.TimberPressed) TryPlaceTimber();
        if (input.LadderPressed) TryPlaceLadder();
    }

    /// <summary>
    /// Spends energy for an effort (a swing, a jump, a second of walking). Nothing is ever spent
    /// on the surface: energy is only a concern once the miner is down the shaft.
    /// </summary>
    private void SpendEnergy(double amount)
    {
        if (OnSurface || amount <= 0) return;
        Energy = Math.Max(0, Energy - amount);
    }

    /// <summary>
    /// Eats one pepperoni / bread roll for +40 energy. Reached from the <c>F</c> key and the food
    /// slot on the item wheel (the on-screen USE wheel on the phone).
    /// </summary>
    public bool TryEatBread()
    {
        Miner m = Miner;
        if (Pack.Count(ItemKind.Bread) <= 0)
        {
            ShowToast("No bread in your pack", 1.6);
            return false;
        }
        if (Energy >= MaxEnergy - 0.5)
        {
            ShowToast("You are not hungry", 1.4);
            return false;
        }
        Pack.Remove(ItemKind.Bread);
        Energy = Math.Min(MaxEnergy, Energy + C.BreadEnergy);
        Floater("+" + (int)C.BreadEnergy + " energy", m.X, m.Top - 6, C.Good);
        SpawnSparks(m.X, m.CenterY, 4);
        PlaySound(SfxCue.Eat, 0.85);
        return true;
    }

    /// <summary>
    /// Pours one bottle of lamp oil from the pack into the lantern. The bottle does not fill the lamp:
    /// it tops it up by <see cref="C.OilFuelFraction"/> of a full tank and never past full, so oil is
    /// bought at the trading post, carried down in the pack and poured when the light runs low.
    /// Reached from the oil slot on the item wheel.
    /// </summary>
    public bool TryUseOil()
    {
        Miner m = Miner;
        if (Pack.Count(ItemKind.Oil) <= 0)
        {
            ShowToast("No lamp oil — buy some at the store", 1.6);
            return false;
        }
        if (Fuel >= MaxFuel - 0.5)
        {
            ShowToast("The lantern is already full", 1.4);
            return false;
        }
        double gain = Math.Min(MaxFuel - Fuel, MaxFuel * C.OilFuelFraction);
        Pack.Remove(ItemKind.Oil);
        Fuel += gain;
        Floater("+" + (int)Math.Round(gain) + " lamp oil", m.X, m.Top - 6, C.Amber);
        SpawnSparks(m.X, m.CenterY, 4);
        PlaySound(SfxCue.Oil, 0.85);
        ShowToast("Lantern topped up", 1.4);
        return true;
    }

    // ------------------------------------------------------------------ interactions

    private void UpdateInteraction(InputState input)
    {
        Miner m = Miner;
        Interact = InteractKind.None;
        double colX = m.X / C.TS;

        if (m.OnGround && FeetRow <= C.SurfaceRow)
        {
            if (Math.Abs(colX - (C.StoreCol + 0.5)) < 1.9) Interact = InteractKind.Store;
            else if (Math.Abs(colX - (C.ShelterCol + 0.5)) < 1.9) Interact = InteractKind.Shelter;
            else if (HasElevator && World.ElevatorBottomRow > 0 && Math.Abs(colX - (C.ShaftXR + 0.5)) < 1.1)
                Interact = InteractKind.ElevatorDown;
        }
        else if (HasElevator && World.ElevatorBottomRow > 0)
        {
            if (Math.Abs(m.X - (C.ShaftXR + 0.5) * C.TS) < C.TS * 0.9
                && Math.Abs(m.Y - World.ElevatorBottomRow * C.TS) < 12)
                Interact = InteractKind.ElevatorUp;
        }

        if (!input.InteractPressed) return;
        switch (Interact)
        {
            case InteractKind.Store:
                SetScreen(ScreenState.Store);
                break;
            case InteractKind.Shelter:
                SetScreen(ScreenState.Shelter);
                break;
            case InteractKind.ElevatorDown:
                BeginTeleport((C.ShaftXR + 0.5) * C.TS, World.ElevatorBottomRow * C.TS);
                break;
            case InteractKind.ElevatorUp:
                BeginTeleport((C.ShaftXR + 0.5) * C.TS, C.SurfaceRow * C.TS);
                break;
        }
    }

    private void BeginTeleport(double x, double y)
    {
        _pendingTeleport = true;
        _teleportX = x;
        _teleportY = y;
        FadeTarget = 1;
        PlaySound(SfxCue.ElevatorDing, 0.55);
        ShowToast("Elevator humming...", 1.2);
    }

    public string PromptText => Interact switch
    {
        InteractKind.Store => "Enter the trading post",
        InteractKind.Shelter => "Rest at the shelter",
        InteractKind.ElevatorDown => "Ride the elevator down",
        InteractKind.ElevatorUp => "Ride the elevator up",
        _ => "",
    };
}
