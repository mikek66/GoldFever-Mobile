using GoldFever.Core;
using GoldFever.Input;
using GoldFever.World;

namespace GoldFever.Gameplay;

public enum ScreenState { MainMenu, Playing, Paused, Store, Shelter, Dead, Help, Slots }
public enum InteractKind { None, Store, Shelter }

/// <summary>Owns the simulation: miner, world, economy, day cycle and effects.</summary>
public sealed partial class Game
{
    public MineWorld World = null!;
    public Miner Miner = new();
    public ScreenState Screen = ScreenState.MainMenu;

    // progression
    public int Day = 1;
    public double ClockMinutes = 6 * 60;
    public int Cash;
    public double Energy, Health, Fuel, Breath;
    public int PickTier, PackTier, LightTier, HealthTier, ShelterTier;
    public bool HasPump;
    public readonly HashSet<ItemKind> Discovered = new();
    public Inventory Pack = new() { Capacity = Gear.PackSlots[0] };
    public int TotalEarned;
    public int DeepestDepthFeet;
    public string DeathReason = "";
    public int LostValue;
    public InteractKind Interact = InteractKind.None;

    // entities
    public readonly List<DroppedItem> Drops = new();
    public readonly List<PlacedTnt> Tnts = new();
    public readonly List<PlacedPump> Pumps = new();
    public readonly List<PlacedElevator> Elevators = new();
    public readonly List<ExplosionFx> Explosions = new();
    public readonly List<Particle> Particles = new();
    public readonly List<FloatText> Floaters = new();
    public readonly List<FallingBoulder> Boulders = new();
    private readonly Dictionary<int, double> _wiggle = new();
    private readonly List<int> _scratch = new();
    private readonly Random _rng = new(1337);

    // camera / feedback
    public double CamX, CamY;
    public double ViewW = 1200, ViewH = 600;   // visible world pixels (set by the renderer)
    public double Shake;
    public string Toast = "";
    public double ToastTimer;
    private double _fullMsgCooldown;
    public double HurtFlash;

    public event Action? ScreenChanged;

    public int MaxHealth => (int)Gear.MaxHealth[HealthTier];
    public double MaxEnergy => C.MaxEnergy + ShelterTier * Gear.ShelterEnergyPerTier;
    public double MaxFuel => Gear.LightFuel[LightTier];
    public double MaxBreath => C.MaxBreath;
    public double LightRadius => Gear.LightRadius[LightTier];
    public int MaxSlots => Gear.PackSlots[PackTier];

    public int FeetRow => (int)Math.Floor(Miner.Y / C.TS + 0.001);
    public int DepthTiles => Math.Max(0, FeetRow - C.SurfaceRow);
    public int DepthFeet => DepthTiles * C.DepthFeetPerTile;
    public bool OnSurface => FeetRow <= C.SurfaceRow;
    public bool Underground => !OnSurface;
    public bool Exhausted => Energy <= 0.5;

    public string ClockText
    {
        get
        {
            int mins = (int)(ClockMinutes % (24 * 60));
            return $"{mins / 60:00}:{mins % 60:00}";
        }
    }

    // ------------------------------------------------------------------ lifecycle

    /// <summary>
    /// Ladders a brand-new shift sets out with: enough to climb back out of the starter shaft without
    /// having to run to the trading post first.
    /// </summary>
    public const int StartingLadders = 5;

    public void NewGame(int? seed = null)
    {
        World = new MineWorld(seed ?? Random.Shared.Next());
        PickTier = PackTier = LightTier = HealthTier = ShelterTier = 0;
        HasPump = false;
        Discovered.Clear();
        Cash = 40;
        Day = 1;
        TotalEarned = 0;
        DeepestDepthFeet = 0;
        LostValue = 0;
        // the shift opens with two bread rolls and five ladders: the first shaft is dug straight
        // down, and climbing back out of it should not cost a trip to the trading post
        Pack = new Inventory { Capacity = Gear.PackSlots[0] };
        Pack.Add(ItemKind.Bread, 2);
<<<<<<< HEAD
        Pack.Add(ItemKind.Ladder, StartingLadders);
=======
        Pack.Add(ItemKind.Ladder, 5);
>>>>>>> a6a057cea3e710ebb536f216e316c2d5c6c1b82d
        Pumps.Clear();
        Tnts.Clear();
        Elevators.Clear();
        BuildWheelOpen = false;
        ResetForMorning();
        SetScreen(ScreenState.Playing);
    }

    private void ResetForMorning()
    {
        ClockMinutes = 6 * 60;
        Energy = MaxEnergy;
        Health = MaxHealth;
        Fuel = MaxFuel;
        Breath = MaxBreath;
        _waterTimer = 0;
        _drownTick = 0;
        Drops.Clear();
        Tnts.Clear();
        Explosions.Clear();
        Particles.Clear();
        Floaters.Clear();
        Boulders.Clear();
        _wiggle.Clear();
        Interact = InteractKind.None;
        Miner.PlaceAt((C.ShelterCol + 0.5) * C.TS, C.SurfaceRow * C.TS);
        Miner.Facing = 1;
        Shake = 0;
        UpdateExploration();
        SnapCamera();
    }

    public void SetScreen(ScreenState s)
    {
        if (Screen == s) return;
        Screen = s;
        ScreenChanged?.Invoke();
    }

    public void OpenStore() => SetScreen(ScreenState.Store);
    public void OpenShelter() => SetScreen(ScreenState.Shelter);
    public void ClosePanel() => SetScreen(ScreenState.Playing);

    public void TogglePause()
    {
        if (Screen == ScreenState.Playing) SetScreen(ScreenState.Paused);
        else if (Screen == ScreenState.Paused) SetScreen(ScreenState.Playing);
    }
}
