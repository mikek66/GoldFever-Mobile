using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.World;

namespace GoldFever.Gameplay;

public sealed partial class Game
{
    // ------------------------------------------------------------------ store & economy

    public int PickUpgradeCost => PickTier < Gear.MaxTier ? Gear.PickCost[PickTier + 1] : -1;
    public int PackUpgradeCost => PackTier < Gear.MaxTier ? Gear.PackCost[PackTier + 1] : -1;
    public int LightUpgradeCost => LightTier < Gear.MaxTier ? Gear.LightCost[LightTier + 1] : -1;
    public int HealthUpgradeCost => HealthTier < Gear.MaxTier ? Gear.HealthCost[HealthTier + 1] : -1;
    public int ShelterUpgradeCost => ShelterTier < Gear.MaxShelterTier ? Gear.ShelterCost[ShelterTier + 1] : -1;

    /// <summary>
    /// Elevator shafts reach the shelf only once the miner has worked
    /// <see cref="C.ElevatorMinDepthFeet"/> feet down. Copper used to unlock them, but copper speckles
    /// the rock right under the starter cavern, so the shortcut past the long climb was for sale on
    /// day one; the depth gate spends it on a climb worth sparing.
    /// </summary>
    public bool ElevatorUnlocked => DeepestDepthFeet >= C.ElevatorMinDepthFeet;
    public bool PumpUnlocked => Discovered.Contains(ItemKind.Silver);
    public bool TntUnlocked => Discovered.Contains(ItemKind.Coal);

    public bool CanBuyPick => PickUpgradeCost > 0 && Cash >= PickUpgradeCost;
    public bool CanBuyPack => PackUpgradeCost > 0 && Cash >= PackUpgradeCost;
    public bool CanBuyLight => LightUpgradeCost > 0 && Cash >= LightUpgradeCost;
    public bool CanBuyHealth => HealthUpgradeCost > 0 && Cash >= HealthUpgradeCost;
    public bool CanBuyShelter => ShelterUpgradeCost > 0 && Cash >= ShelterUpgradeCost;
    public bool CanBuyPump => PumpUnlocked && !HasPump && Cash >= Gear.PumpCost;

    public void BuyPick()
    {
        if (!CanBuyPick) return;
        Cash -= PickUpgradeCost;
        PickTier++;
        PlaySound(SfxCue.Purchase, 0.9);
        ShowToast($"Picked up: {Gear.PickName[PickTier]}", 2.0);
    }

    public void BuyPack()
    {
        if (!CanBuyPack) return;
        Cash -= PackUpgradeCost;
        PackTier++;
        Pack.Capacity = MaxSlots;
        PlaySound(SfxCue.Purchase, 0.9);
        ShowToast($"Backpack upgraded: {Gear.PackName[PackTier]} ({MaxSlots} slots)", 2.0);
    }

    public void BuyLight()
    {
        if (!CanBuyLight) return;
        Cash -= LightUpgradeCost;
        LightTier++;
        Fuel = MaxFuel;
        PlaySound(SfxCue.Purchase, 0.9);
        ShowToast($"Light upgraded: {Gear.LightName[LightTier]}", 2.0);
    }

    public void BuyHealth()
    {
        if (!CanBuyHealth) return;
        double gain = Gear.MaxHealth[HealthTier + 1] - Gear.MaxHealth[HealthTier];
        Cash -= HealthUpgradeCost;
        HealthTier++;
        Health = Math.Min(MaxHealth, Health + gain);
        PlaySound(SfxCue.Purchase, 0.9);
        ShowToast($"Health upgraded: {MaxHealth} max", 2.0);
    }

    public void BuyShelter()
    {
        if (!CanBuyShelter) return;
        Cash -= ShelterUpgradeCost;
        ShelterTier++;
        Energy = Math.Min(MaxEnergy, Energy + Gear.ShelterEnergyPerTier);
        PlaySound(SfxCue.Purchase, 0.9);
        ShowToast($"Shelter upgraded: {Gear.ShelterName[ShelterTier]} (rest gives {MaxEnergy:0} energy)", 2.4);
    }

    public void BuyPump()
    {
        if (!CanBuyPump) return;
        Cash -= Gear.PumpCost;
        HasPump = true;
        PlaySound(SfxCue.PlaceMetal, 0.8, 2);
        ShowToast("Water pump installed — flooded shafts are safe now", 2.6);
    }

    public bool SupplyUnlocked(ItemKind kind) => kind switch
    {
        ItemKind.TNT => TntUnlocked,
        // the shaft is the shortcut past the long climb, so it is not sold until the depth gate opens
        ItemKind.ElevatorShaft => ElevatorUnlocked,
        _ => true,
    };

    /// <summary>Why a supply on the shelf is still locked, worded for the row that shows it.</summary>
    public string SupplyLockedHint(ItemKind kind) => kind switch
    {
        ItemKind.TNT => "Locked — discover coal in the mine to unlock it.",
        ItemKind.ElevatorShaft => $"Locked — dig to {C.ElevatorMinDepthFeet:N0} ft to unlock it.",
        _ => "Locked — discover the ore that unlocks it.",
    };

    public bool CanBuySupply(ItemKind kind)
    {
        ItemInfo info = Items.Get(kind);
        if (!info.IsSupply || !SupplyUnlocked(kind)) return false;
        if (Cash < info.Value) return false;
        if (kind == ItemKind.Oil) return Fuel < MaxFuel - 0.5;
        return Pack.CanAdd(kind);
    }

    public bool BuySupply(ItemKind kind)
    {
        if (!CanBuySupply(kind)) return false;
        ItemInfo info = Items.Get(kind);
        Cash -= info.Value;
        if (kind == ItemKind.Oil)
        {
            Fuel = MaxFuel;
            PlaySound(SfxCue.Purchase, 0.8);
            ShowToast("Lantern refilled", 1.4);
        }
        else
        {
            Pack.Add(kind);
            PlaySound(SfxCue.Purchase, 0.8);
        }
        return true;
    }

    /// <summary>True when the pack holds at least one piece of loot the store would buy.</summary>
    public bool CanSell(ItemKind kind) => Items.IsLoot(kind) && Pack.Count(kind) > 0;

    /// <summary>True when the pack holds a supply the trading post would buy back.</summary>
    public bool CanSellSupply(ItemKind kind) => Items.IsSupply(kind) && Pack.Count(kind) > 0;

    /// <summary>
    /// Sells supplies from the pack back to the trading post at the price they are sold for and
    /// returns the cash paid. This is how a miner frees up slots when the pack is stuffed with
    /// ladders and bread: ore, gems and artifacts go through <see cref="SellLoot"/> instead.
    /// </summary>
    public int SellSupply(ItemKind kind, int count = 1)
    {
        if (!CanSellSupply(kind) || count <= 0) return 0;
        int n = Math.Min(count, Pack.Count(kind));
        Pack.Remove(kind, n);
        int got = Items.BuyBackPrice(kind) * n;
        Cash += got;
        PlaySound(SfxCue.Coin, 0.8);
        return got;
    }

    /// <summary>
    /// Sells up to <paramref name="count"/> pieces of one loot stack and returns the cash earned.
    /// Supplies, unknown items and empty stacks earn nothing.
    /// </summary>
    public int SellLoot(ItemKind kind, int count = 1)
    {
        if (!CanSell(kind) || count <= 0) return 0;
        int n = Math.Min(count, Pack.Count(kind));
        Pack.Remove(kind, n);
        int got = Items.SellValue(kind) * n;
        Cash += got;
        TotalEarned += got;
        PlaySound(SfxCue.Coin, 0.85);
        return got;
    }

    public int SellAllLoot()
    {
        int total = Pack.SellAllLoot();
        if (total <= 0) return 0;
        Cash += total;
        TotalEarned += total;
        PlaySound(SfxCue.Coin, 1.0);
        return total;
    }

    // ------------------------------------------------------------------ day cycle

    public void SleepAndEndDay()
    {
        Day++;
        ResetForMorning();
        SetScreen(ScreenState.Playing);
        PlaySound(SfxCue.Sleep, 0.8);
        ShowToast($"Day {Day} — rested and ready", 2.6);
    }
}
