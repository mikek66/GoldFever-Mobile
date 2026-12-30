using GoldFever.Core;
using GoldFever.Gameplay;
using GoldFever.World;
using System.Windows;
using System.Windows.Media;

namespace GoldFever;

/// <summary>The trading post and the shelter, as scrollable touch panels.</summary>
public sealed partial class GoldFeverGame
{
    private static readonly ItemKind[] ProvisionKinds =
    {
        ItemKind.Bread, ItemKind.Ladder, ItemKind.Timber, ItemKind.Bridge,
        ItemKind.TNT, ItemKind.Pump, ItemKind.ElevatorShaft, ItemKind.Oil,
    };

    // ------------------------------------------------------------------ trading post

    private void DrawStoreScreen(DrawingContext dc)
    {
        double u = U;
        dc.DrawRectangle(Paint(8, 10, 14, 200), null, new Rect(0, 0, Width, Height));

        double w = Math.Min(880 * u, Width - 36 * u);
        double h = Math.Min(Height - 26 * u, 540 * u);
        Rect card = new((Width - w) * 0.5, (Height - h) * 0.5, w, h);
        Card(dc, card);

        // ---- header ----
        GameFont.Draw(dc, "TRADING POST", card.X + 22 * u, card.Y + 38 * u, 0.34 * u);
        FormattedText cash = Plain($"${Game.Cash:N0}", 18 * u, Gold);
        dc.DrawText(cash, new Point(card.Right - cash.Width - 164 * u, card.Y + 14 * u));
        // the pack line is right-aligned with the cash, clear of the sell-haul button beside it
        FormattedText pack = Plain($"pack {Game.Pack.UsedSlots}/{Game.Pack.Capacity}", 11.5 * u, Muted);
        dc.DrawText(pack, new Point(card.Right - pack.Width - 164 * u, card.Y + 36 * u));

        // the shortcut names what the whole haul would fetch, the same way the pack rows below do
        int haul = Game.Pack.LootValue();
        Rect sellHaul = new(card.Right - 152 * u, card.Y + 12 * u, 136 * u, 42 * u);
        Button(dc, "store.sellhaul", sellHaul, SellAllLabel("SELL HAUL", haul), haul > 0, 12.5 * u, primary: haul > 0);
        Button(dc, "store.close", new Rect(sellHaul.X, card.Y + 60 * u, sellHaul.Width, 36 * u), "CLOSE", true, 12.5 * u);

        // ---- the scrollable list ----
        Rect list = new(card.X + 14 * u, card.Y + 104 * u, w - 28 * u, card.Bottom - card.Y - 104 * u - 12 * u);
        _storeList = list;               // the touch code drags the list from anywhere inside this

        dc.PushClip(list);               // a rectangle clip, so the canvas keeps it a ClipRect
        _hitClip = list;                 // a row that is half scrolled away keeps only its visible half
        double y = list.Y + 2 * u - _storeScroll;
        y = DrawPackSection(dc, list, y, u);
        y = DrawGearSection(dc, list, y, u);
        y = DrawProvisionSection(dc, list, y, u);
        _hitClip = null;
        dc.Pop();

        // the rows have only now been laid out, so this is where the card learns how far it scrolls
        double content = y - list.Y - 2 * u + _storeScroll;
        _storeScrollMax = Math.Max(0, content - list.Height + 6 * u);
        _storeScroll = C.Clamp(_storeScroll, 0, _storeScrollMax);

        if (_storeScrollMax > 0)
        {
            // a slim gold thumb, so it is plain that there is more of the shop below the fold
            double trackW = 5 * u, trackX = list.Right - trackW;
            dc.DrawRoundedRectangle(Paint(255, 255, 255, 0x16), null,
                new Rect(trackX, list.Y, trackW, list.Height), trackW * 0.5, trackW * 0.5);
            double thumbH = Math.Max(26 * u, list.Height * list.Height / (list.Height + _storeScrollMax));
            double thumbY = list.Y + (list.Height - thumbH) * (_storeScroll / _storeScrollMax);
            dc.DrawRoundedRectangle(Paint(245, 179, 1, 0xB4), null,
                new Rect(trackX, thumbY, trackW, thumbH), trackW * 0.5, trackW * 0.5);

            // the hint sits in the header strip, clear of the rows it would otherwise cover
            FormattedText hint = Plain("drag to scroll", 10.5 * u, Muted);
            Rect pill = new(list.X + 2 * u, card.Y + 60 * u, hint.Width + 16 * u, 20 * u);
            dc.DrawRoundedRectangle(Paint(12, 15, 20, 216), null, pill, 10 * u, 10 * u);
            dc.DrawText(hint, new Point(pill.X + 8 * u, pill.Y + 3 * u));
        }
    }

    /// <summary>The pack: loot can be sold, supplies can be topped up or sold back.</summary>
    private double DrawPackSection(DrawingContext dc, Rect list, double y, double u)
    {
        SectionTitle(dc, "your pack", list.X + 2 * u, y, list.Width - 4 * u);
        y += 32 * u;

        bool any = false;
        foreach (KeyValuePair<ItemKind, int> stack in Game.Pack.Stacks)
        {
            any = true;
            y = PackRow(dc, list, y, stack.Key, stack.Value, u);
        }
        if (!any)
        {
            Text(dc, "The pack is empty — head down the shaft and dig something up.", list.X + 12 * u, y + 4 * u, 12.5 * u, Muted);
            y += 28 * u;
        }
        return y + 8 * u;
    }

    private double PackRow(DrawingContext dc, Rect list, double y, ItemKind kind, int count, double u)
    {
        ItemInfo info = Items.Get(kind);
        double rowH = 56 * u;
        Rect row = new(list.X + 4 * u, y, list.Width - 8 * u, rowH);
        bool onScreen = row.Bottom > list.Y && row.Y < list.Bottom;
        if (!onScreen) return y + rowH + 6 * u;

        dc.DrawRoundedRectangle(Paint(255, 255, 255, 0x0C), new Pen(Paint(255, 255, 255, 0x18), 1), row, 10 * u, 10 * u);

        double iconSize = 34 * u;
        string iconName = SpriteAtlas.Has(info.Icon) ? info.Icon : info.Sprites[0];
        if (SpriteAtlas.Has(iconName))
        {
            Sprite sprite = SpriteAtlas.Get(iconName);
            double ih = iconSize, iw = ih * sprite.Aspect;
            if (iw > iconSize) { iw = iconSize; ih = iw / sprite.Aspect; }
            dc.DrawImage(sprite.Bitmap, new Rect(row.X + 10 * u + (iconSize - iw) * 0.5,
                row.Y + (rowH - ih) * 0.5, iw, ih));
        }

        Text(dc, info.Name, row.X + 56 * u, row.Y + 8 * u, 13 * u, TextBrush);
        Text(dc, $"x{count}  ·  {(info.IsSupply ? $"sells for ${info.Value}" : $"worth ${Items.SellValue(kind)} each")}",
            row.X + 56 * u, row.Y + 27 * u, 11 * u, Muted);

        double bw = 84 * u, bh = 34 * u, gap = 6 * u;
        double allW = 116 * u;                       // the sell-all button carries its price tag
        double right = row.Right - 10 * u;

        if (!info.IsSupply)
        {
            Button(dc, $"store.sellall:{kind}", new Rect(right - allW, row.Y + 11 * u, allW, bh),
                SellAllLabel("SELL ALL", Items.SellValue(kind) * count), true, 11.5 * u);
            Button(dc, $"store.sell:{kind}", new Rect(right - allW - gap - bw, row.Y + 11 * u, bw, bh), "SELL 1", true, 11.5 * u,
                primary: true);
        }
        else
        {
            bool canBuy = Game.CanBuySupply(kind);
            Button(dc, $"store.buy:{kind}", new Rect(right - bw, row.Y + 11 * u, bw, bh),
                kind == ItemKind.Oil ? $"${info.Value}" : $"BUY {info.Value}", canBuy, 11.5 * u, primary: canBuy);
            Button(dc, $"store.sellsupply:{kind}", new Rect(right - bw - gap - bw, row.Y + 11 * u, bw, bh), "SELL 1", true, 11.5 * u);
            Button(dc, $"store.sellsupplyall:{kind}", new Rect(right - (bw + gap) * 2 - allW, row.Y + 11 * u, allW, bh),
                SellAllLabel("SELL ALL", Items.BuyBackPrice(kind) * count), true, 11.5 * u);
        }

        return y + rowH + 6 * u;
    }

    /// <summary>
    /// The label of a sell-all button: the cash it would pay, up front, so the row says what the
    /// whole stack is worth before the finger lands on it. Nothing to sell leaves the plain label.
    /// </summary>
    private static string SellAllLabel(string label, int total) => total > 0 ? $"{label} ${total:N0}" : label;

    /// <summary>The gear: five upgrade lines plus the two installations, each a row with its price.</summary>
    private double DrawGearSection(DrawingContext dc, Rect list, double y, double u)
    {
        SectionTitle(dc, "gear & upgrades", list.X + 2 * u, y, list.Width - 4 * u);
        y += 32 * u;

        y = GearRow(dc, list, y, "pick", "Pickaxe", Gear.PickName[Game.PickTier], Gear.PickDesc[Game.PickTier],
            Game.PickUpgradeCost, Game.CanBuyPick, Game.PickTier >= Gear.MaxTier, u);
        y = GearRow(dc, list, y, "pack", "Backpack", Gear.PackName[Game.PackTier], $"{Game.Pack.Capacity} slots",
            Game.PackUpgradeCost, Game.CanBuyPack, Game.PackTier >= Gear.MaxTier, u);
        y = GearRow(dc, list, y, "light", "Lamp", Gear.LightName[Game.LightTier], Gear.LightDesc[Game.LightTier],
            Game.LightUpgradeCost, Game.CanBuyLight, Game.LightTier >= Gear.MaxTier, u);
        y = GearRow(dc, list, y, "health", "Health", Gear.HealthName[Game.HealthTier], $"{Game.MaxHealth} max health",
            Game.HealthUpgradeCost, Game.CanBuyHealth, Game.HealthTier >= Gear.MaxTier, u);
        y = GearRow(dc, list, y, "shelter", "Shelter", Gear.ShelterName[Game.ShelterTier],
            Gear.ShelterDesc[Game.ShelterTier], Game.ShelterUpgradeCost, Game.CanBuyShelter,
            Game.ShelterTier >= Gear.MaxShelterTier, u);

        y = GearRow(dc, list, y, "elevator", "Mine elevator",
            Game.HasElevator ? "installed" : Game.ElevatorUnlocked ? "for sale" : "locked",
            Game.ElevatorUnlocked ? "Rides from the surface down to your deepest dig."
                : "Discover copper ore in the mine to unlock it.",
            Game.HasElevator ? -1 : Gear.ElevatorCost, Game.CanBuyElevator, Game.HasElevator, u);
        y = GearRow(dc, list, y, "pump", "Water pump",
            Game.HasPump ? "installed" : Game.PumpUnlocked ? "for sale" : "locked",
            Game.PumpUnlocked ? "Flooded shafts cost far less energy once it is installed."
                : "Discover silver ore in the mine to unlock it.",
            Game.HasPump ? -1 : Gear.PumpCost, Game.CanBuyPump, Game.HasPump, u);

        return y + 8 * u;
    }

    private double GearRow(DrawingContext dc, Rect list, double y, string id, string title, string level,
        string detail, int cost, bool canBuy, bool owned, double u)
    {
        double rowH = 56 * u;
        Rect row = new(list.X + 4 * u, y, list.Width - 8 * u, rowH);
        bool onScreen = row.Bottom > list.Y && row.Y < list.Bottom;
        if (!onScreen) return y + rowH + 6 * u;

        dc.DrawRoundedRectangle(Paint(255, 255, 255, 0x0C), new Pen(Paint(255, 255, 255, 0x18), 1), row, 10 * u, 10 * u);
        Text(dc, title, row.X + 14 * u, row.Y + 7 * u, 13 * u, TextBrush);
        Text(dc, level, row.X + 14 * u, row.Y + 26 * u, 11.5 * u, Gold);
        Text(dc, detail, row.X + 230 * u, row.Y + 8 * u, 11 * u, Muted);

        double bw = 100 * u, bh = 36 * u;
        double bx = row.Right - bw - 12 * u;
        if (owned)
            Text(dc, "OWNED", bx + 18 * u, row.Y + 14 * u, 12 * u, Good);
        else
            Button(dc, $"gear.{id}", new Rect(bx, row.Y + 10 * u, bw, bh),
                cost > 0 ? $"${cost:N0}" : "BUY", canBuy, 12.5 * u, primary: canBuy);

        return y + rowH + 6 * u;
    }

    /// <summary>The shelf: every consumable, always in stock.</summary>
    private double DrawProvisionSection(DrawingContext dc, Rect list, double y, double u)
    {
        SectionTitle(dc, "provisions", list.X + 2 * u, y, list.Width - 4 * u);
        y += 32 * u;

        foreach (ItemKind kind in ProvisionKinds)
        {
            ItemInfo info = Items.Get(kind);
            double rowH = 52 * u;
            Rect row = new(list.X + 4 * u, y, list.Width - 8 * u, rowH);
            bool onScreen = row.Bottom > list.Y && row.Y < list.Bottom;
            if (!onScreen) { y += rowH + 6 * u; continue; }

            dc.DrawRoundedRectangle(Paint(255, 255, 255, 0x0C), new Pen(Paint(255, 255, 255, 0x18), 1), row, 10 * u, 10 * u);

            double iconSize = 30 * u;
            if (SpriteAtlas.Has(info.Icon))
            {
                Sprite sprite = SpriteAtlas.Get(info.Icon);
                double ih = iconSize, iw = ih * sprite.Aspect;
                if (iw > iconSize) { iw = iconSize; ih = iw / sprite.Aspect; }
                dc.DrawImage(sprite.Bitmap, new Rect(row.X + 10 * u + (iconSize - iw) * 0.5,
                    row.Y + (rowH - ih) * 0.5, iw, ih));
            }

            bool unlocked = Game.SupplyUnlocked(kind);
            Text(dc, info.Name, row.X + 50 * u, row.Y + 6 * u, 12.5 * u, unlocked ? TextBrush : Muted);
            Text(dc, unlocked ? info.Description : "Locked — discover the ore that unlocks it.",
                row.X + 50 * u, row.Y + 24 * u, 10.5 * u, Muted);

            double bw = 104 * u, bh = 34 * u;
            bool canBuy = Game.CanBuySupply(kind);
            Button(dc, $"store.buy:{kind}", new Rect(row.Right - bw - 12 * u, row.Y + 9 * u, bw, bh),
                kind == ItemKind.Oil ? $"REFILL ${info.Value}" : $"BUY ${info.Value}", canBuy, 11.5 * u, primary: canBuy);

            y += rowH + 6 * u;
        }

        return y;
    }

    private void BuyGear(string id)
    {
        switch (id)
        {
            case "pick": Game.BuyPick(); break;
            case "pack": Game.BuyPack(); break;
            case "light": Game.BuyLight(); break;
            case "health": Game.BuyHealth(); break;
            case "shelter": Game.BuyShelter(); break;
            case "elevator": Game.BuyElevator(); break;
            case "pump": Game.BuyPump(); break;
        }
    }

    // ------------------------------------------------------------------ shelter

    private void DrawShelterScreen(DrawingContext dc)
    {
        double u = U;
        dc.DrawRectangle(Paint(8, 10, 14, 200), null, new Rect(0, 0, Width, Height));

        double w = Math.Min(640 * u, Width - 44 * u);
        double h = Math.Min(370 * u, Height - 40 * u);
        Rect card = new((Width - w) * 0.5, (Height - h) * 0.5, w, h);
        Card(dc, card);

        double cx = card.X + w * 0.5;
        GoldText(dc, "SHELTER", cx, card.Y + 46 * u, 0.46 * u);

        string[] lines =
        {
            $"Day {Game.Day} · {Game.ClockText} · ${Game.Cash:N0} in your pocket",
            $"Deepest dig: {Game.DeepestDepthFeet} ft · total earned ${Game.TotalEarned:N0}",
            $"Gear: {Gear.PickName[Game.PickTier]}, {Gear.PackName[Game.PackTier]}, {Gear.LightName[Game.LightTier]}",
            $"Shelter: {Gear.ShelterName[Game.ShelterTier]} · morning energy {Game.MaxEnergy:0}",
        };
        double y = card.Y + 60 * u;
        foreach (string line in lines)
        {
            Text(dc, line, card.X + 24 * u, y, 12 * u, Muted);
            y += 20 * u;
        }

        int haul = Game.Pack.LootValue();
        Text(dc, haul > 0
                ? $"Haul in pack: ${haul:N0} of ore — sell it at the trading post first!"
                : "Your pack holds no ore: the day's takings are banked.",
            card.X + 24 * u, y + 4 * u, 12 * u, haul > 0 ? Gold : Good);

        double bh = 50 * u;
        Button(dc, "shelter.close", new Rect(card.X + 24 * u,
            card.Bottom - bh - 18 * u - bh * 0.8 - 10 * u, w - 48 * u, bh * 0.8), "BACK TO THE CLAIM", true, 13 * u);
        Button(dc, "shelter.sleep", new Rect(card.X + 24 * u, card.Bottom - bh - 18 * u, w - 48 * u, bh),
            "SLEEP  ·  END THE DAY", true, 15.5 * u, primary: true);
    }
}
