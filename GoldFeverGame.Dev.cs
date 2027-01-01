// ---------------------------------------------------------------------------------------------
// Development aids, built into Debug builds only.
//
// The desktop build has always carried test aids (test cash, the level inspector, the self tests);
// the phone build had none, which makes a bug that only shows up after a long shift of digging hard
// to chase: the miner runs out of energy and bread long before the mine is warm. This card sits on
// the pause screen and hands a tester exactly what a long test needs — cash, gear, a stocked pack
// and a miner who does not run dry — so a shift can keep going until the slow spell shows itself.
// Release builds do not contain any of it.
// ---------------------------------------------------------------------------------------------
using GoldFever.Core;
using GoldFever.Gameplay;
using GoldFever.World;
using System.Windows;
using System.Windows.Media;

namespace GoldFever;

public sealed partial class GoldFeverGame
{
#if DEBUG
    /// <summary>True while the development card is up instead of the pause card.</summary>
    private bool _devOpen;

    /// <summary>True while the miner is kept fed, lit and healthy, so a long test shift never stalls.</summary>
    private bool _devKeepFed;

    /// <summary>The pause card, or the development card when a tester has opened it.</summary>
    private void DrawPausedOrDev(DrawingContext dc)
    {
        if (_devOpen) DrawDevScreen(dc);
        else DrawPauseScreen(dc);
    }

    /// <summary>Closes the development card; true when it was the thing that was open.</summary>
    private bool CloseDev()
    {
        if (!_devOpen) return false;
        _devOpen = false;
        return true;
    }

    /// <summary>Keeps the miner supplied so a long test shift can be played without stopping to eat.</summary>
    private void DevKeepFed()
    {
        if (!_devKeepFed || Game.World == null || Game.Screen != ScreenState.Playing) return;
        Game.Energy = Game.MaxEnergy;
        Game.Fuel = Game.MaxFuel;
        if (Game.Health < Game.MaxHealth) Game.Health = Game.MaxHealth;
        Game.Breath = Game.MaxBreath;
    }

    private void DrawDevScreen(DrawingContext dc)
    {
        double u = U;
        dc.DrawRectangle(Paint(8, 10, 14, 190), null, new Rect(0, 0, Width, Height));

        double w = Math.Min(520 * u, Width - 60 * u);
        double h = Math.Min(560 * u, Height - 40 * u);
        Rect card = new((Width - w) * 0.5, (Height - h) * 0.5, w, h);
        Card(dc, card);

        double cx = card.X + w * 0.5;
        GoldText(dc, "DEV", cx, card.Y + 42 * u, 0.6 * u);
        string state = $"Day {Game.Day} · ${Game.Cash:N0} · {Game.DepthFeet} ft · "
                     + $"pick {Game.PickTier} pack {Game.PackTier} light {Game.LightTier} "
                     + $"health {Game.HealthTier}";
        Text(dc, state, card.X + 24 * u, card.Y + 56 * u, 12 * u, Muted);
        string stock = $"slots {Game.Pack.UsedSlots}/{Game.Pack.Capacity} · "
                     + $"bread {Game.Pack.Count(ItemKind.Bread)} · "
                     + $"TNT {Game.Pack.Count(ItemKind.TNT)} · "
                     + $"keep fed {(_devKeepFed ? "ON" : "OFF")}";
        Text(dc, stock, card.X + 24 * u, card.Y + 74 * u, 11 * u, Gold);

        double x = card.X + 24 * u, bw = w - 48 * u;
        const int rows = 6;
        double gap = 8 * u;
        double top = card.Y + 92 * u;
        double bh = Math.Clamp((card.Bottom - 16 * u - top - gap * (rows - 1)) / rows, 30 * u, 48 * u);
        double y = top;

        Button(dc, "dev.topup", new Rect(x, y, bw, bh), "TOP UP ENERGY · HEALTH · OIL", true, 14 * u,
            primary: true);
        y += bh + gap;
        Button(dc, "dev.keepfed", new Rect(x, y, bw, bh),
            _devKeepFed ? "KEEP ME FED · ON" : "KEEP ME FED · OFF", true, 14 * u, primary: _devKeepFed);
        y += bh + gap;
        Button(dc, "dev.gear", new Rect(x, y, bw, bh), "MAX ALL GEAR", true, 14 * u);
        y += bh + gap;
        Button(dc, "dev.stock", new Rect(x, y, bw, bh), "STOCK THE PACK", true, 14 * u);
        y += bh + gap;
        Button(dc, "dev.cash", new Rect(x, y, bw, bh), "CASH + $5,000", true, 14 * u);
        y += bh + gap;
        Button(dc, "dev.close", new Rect(x, y, bw, bh), "BACK", true, 14 * u, danger: true);
    }

    /// <summary>Runs one development action, or returns false when it is not one of ours.</summary>
    private bool RunDevAction(string action)
    {
        Android.Util.Log.Info("GoldFever", $"dev: {action} (cash {Game.Cash}, "
            + $"slots {Game.Pack.UsedSlots}/{Game.Pack.Capacity}, bread {Game.Pack.Count(ItemKind.Bread)})");

        switch (action)
        {
            case "dev.open":
                _devOpen = true;
                return true;
            case "dev.close":
                _devOpen = false;
                return true;
            case "dev.topup":
                Game.Energy = Game.MaxEnergy;
                Game.Health = Game.MaxHealth;
                Game.Fuel = Game.MaxFuel;
                Game.Breath = Game.MaxBreath;
                Game.ShowToast("DEV: topped up", 1.2);
                return true;
            case "dev.keepfed":
                _devKeepFed = !_devKeepFed;
                DevKeepFed();
                Game.ShowToast(_devKeepFed ? "DEV: keeping you fed" : "DEV: feeding off", 1.4);
                return true;
            case "dev.gear":
                Game.PickTier = Gear.MaxTier;
                Game.PackTier = Gear.MaxTier;
                Game.LightTier = Gear.MaxTier;
                Game.HealthTier = Gear.MaxTier;
                Game.ShelterTier = Gear.MaxShelterTier;
                Game.HasPump = true;
                Game.Pack.Capacity = Game.MaxSlots;
                Game.Energy = Game.MaxEnergy;
                Game.Health = Game.MaxHealth;
                Game.Fuel = Game.MaxFuel;
                Game.Breath = Game.MaxBreath;
                Game.ShowToast($"DEV: gear maxed · {Game.Pack.Capacity} slots · {Game.MaxEnergy:0} energy", 1.8);
                return true;
            case "dev.stock":
                // bread first: it is what keeps a long shift going; supplies stack ten to a slot
                int added = Stock(ItemKind.Bread, 12) + Stock(ItemKind.TNT, 6);
                added += Stock(ItemKind.Ladder, Items.SupplyStack) + Stock(ItemKind.Timber, 6);
                added += Stock(ItemKind.Bridge, 4) + Stock(ItemKind.Pump, 2) + Stock(ItemKind.Oil, 4);
                Game.ShowToast($"DEV: stocked {added} pieces · {Game.Pack.UsedSlots}/{Game.Pack.Capacity} slots", 1.8);
                return true;
            case "dev.cash":
                Game.Cash += 5000;
                Game.ShowToast($"DEV: cash ${Game.Cash:N0}", 1.2);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Puts as many of <paramref name="count"/> pieces into the pack as its free slots allow.</summary>
    private int Stock(ItemKind kind, int count)
    {
        int added = 0;
        for (int i = 0; i < count && Game.Pack.Add(kind); i++) added++;
        return added;
    }
#else
    private void DrawPausedOrDev(DrawingContext dc) => DrawPauseScreen(dc);

    private bool CloseDev() => false;

    private void DevKeepFed() { }

    private bool RunDevAction(string action) => false;
#endif
}
