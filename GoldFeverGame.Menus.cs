using GoldFever.Core;
using GoldFever.Gameplay;
using GoldFever.World;
using System.Windows;
using System.Windows.Media;

namespace GoldFever;

/// <summary>The cards: title screen, pause, death, help and the three save slots.</summary>
public sealed partial class GoldFeverGame
{
    // ------------------------------------------------------------------ title

    private void DrawTitleScreen(DrawingContext dc)
    {
        double u = U;
        dc.DrawRectangle(Paint(8, 10, 14, 205), null, new Rect(0, 0, Width, Height));

        // the program artwork on the left, the menu on the right
        double art = Math.Min(Height * 0.74, Width * 0.34);
        Rect artRect = new(u * 26, (Height - art) * 0.5, art, art);
        if (_artwork != null)
        {
            dc.DrawRoundedRectangle(Paint(0, 0, 0, 120), null,
                new Rect(artRect.X - 6 * u, artRect.Y - 6 * u, art + 12 * u, art + 12 * u), 20 * u, 20 * u);
            dc.DrawImage(_artwork, artRect);
        }

        double menuX = artRect.Right + 34 * u;
        double menuW = Math.Min(430 * u, Width - menuX - 26 * u);
        double top = Math.Max(24 * u, artRect.Y);

        double titleScale = 0.72 * u;
        GoldText(dc, "GOLD FEVER", menuX + menuW * 0.5, top + 58 * u, titleScale, Paint(0, 0, 0, 170));
        Text(dc, "a day down the shaft",
            menuX + menuW * 0.5 - Plain("a day down the shaft", 13.5 * u, Muted).Width * 0.5,
            top + 74 * u, 13.5 * u, Muted);

        // the five rows share whatever height is left under the title, so nothing runs off a screen
        bool anySave = SaveGame.HasSave(1) || SaveGame.HasSave(2) || SaveGame.HasSave(3);
        double rowsTop = top + 116 * u;
        double rowsBottom = Math.Min(Height - 18 * u, artRect.Bottom + 70 * u);
        const int rows = 5;
        double gap = 9 * u;
        double rowH = Math.Clamp((rowsBottom - rowsTop - gap * (rows - 1)) / rows, 34 * u, 54 * u);

        double y = rowsTop;
        Button(dc, "menu.new", new Rect(menuX, y, menuW, rowH), "NEW SHIFT", true, 17 * u, primary: true);
        y += rowH + gap;
        Button(dc, "menu.load", new Rect(menuX, y, menuW, rowH), "LOAD SHIFT", anySave, 17 * u);
        y += rowH + gap;
        Button(dc, "menu.help", new Rect(menuX, y, menuW, rowH), "HOW TO PLAY", true, 17 * u);
        y += rowH + gap;
        Button(dc, "menu.sound", new Rect(menuX, y, menuW, rowH),
            Audio is { Enabled: true } ? "SOUND  ·  ON" : "SOUND  ·  OFF", true, 15 * u);
        y += rowH + gap;
        Button(dc, "menu.quit", new Rect(menuX, y, menuW, rowH), "QUIT", true, 15 * u);
    }

    // ------------------------------------------------------------------ pause

    private void DrawPauseScreen(DrawingContext dc)
    {
        double u = U;
        dc.DrawRectangle(Paint(8, 10, 14, 170), null, new Rect(0, 0, Width, Height));

        double w = Math.Min(460 * u, Width - 60 * u);
        double h = Math.Min(470 * u, Height - 40 * u);
        Rect card = new((Width - w) * 0.5, (Height - h) * 0.5, w, h);
        Card(dc, card);

        double cx = card.X + w * 0.5;
        GoldText(dc, "PAUSED", cx, card.Y + 46 * u, 0.6 * u);
        Text(dc, $"Day {Game.Day}  ·  {Game.ClockText}  ·  ${Game.Cash:N0}", card.X + 26 * u, card.Y + 58 * u,
            13.5 * u, Muted);

        // six rows share the height under the title, so the card never runs off the screen
        double x = card.X + 26 * u, bw = w - 52 * u;
        const int rows = 6;
        double gap = 8 * u;
        double top = card.Y + 92 * u;
        double bottom = card.Bottom - 14 * u;
        double bh = Math.Clamp((bottom - top - gap * (rows - 1)) / rows, 30 * u, 46 * u);
        if (top + rows * bh + gap * (rows - 1) > bottom)
        {
            // a screen too short for six comfortable rows: the gaps close up before a row is lost,
            // so the card still shows every button it has
            gap = Math.Max(2 * u, gap * 0.4);
            bh = Math.Max(18 * u, (bottom - top - gap * (rows - 1)) / rows);
        }
        double y = top;

        Button(dc, "pause.resume", new Rect(x, y, bw, bh), "RESUME", true, 16 * u, primary: true);
        y += bh + gap;
        Button(dc, "pause.save", new Rect(x, y, bw * 0.5 - gap * 0.5, bh), "SAVE", true, 15 * u);
        Button(dc, "pause.load", new Rect(x + bw * 0.5 + gap * 0.5, y, bw * 0.5 - gap * 0.5, bh), "LOAD", true, 15 * u);
        y += bh + gap;
        Button(dc, "pause.help", new Rect(x, y, bw, bh), "HOW TO PLAY", true, 15 * u);
        y += bh + gap;

        // three switches share the row: the sound, the vibration motor, and which hand holds the
        // stick — the last one mirrors the stick and the thumb buttons into the other corner
        double third = (bw - gap * 2) / 3;
        Button(dc, "pause.sound", new Rect(x, y, third, bh),
            Audio is { Enabled: true } ? "SOUND ON" : "MUTED", true, 13 * u);
        Button(dc, "pause.vib", new Rect(x + third + gap, y, third, bh),
            Haptics is { Enabled: true } ? "VIB ON" : "VIB OFF", true, 13 * u);
        Button(dc, "pause.hand", new Rect(x + (third + gap) * 2, y, third, bh),
            LeftHanded ? "LEFT-HANDED" : "RIGHT-HANDED", true, 13 * u);
        y += bh + gap;

        // the volume pair sits either side of its reading, so the row reads "VOL –  60%  VOL +"
        double volW = Math.Min(104 * u, bw * 0.28);
        Button(dc, "vol.down", new Rect(x, y, volW, bh), "VOL –", true, 14 * u);
        Button(dc, "vol.up", new Rect(x + bw - volW, y, volW, bh), "VOL +", true, 14 * u);
        FormattedText volume = Plain($"Volume {Audio.Volume * 100:0}%", 12.5 * u, Muted);
        dc.DrawText(volume, new Point(x + (bw - volume.Width) * 0.5, y + (bh - volume.Height) * 0.5));
        y += bh + gap;

        Button(dc, "pause.title", new Rect(x, y, bw, Math.Min(bh, bottom - y)), "QUIT TO TITLE", true, 14 * u,
            danger: true);

#if DEBUG
        // a development build carries the tester's card: cash, gear, a stocked pack and a miner who
        // does not run dry, so a slow spell that only shows up late in a long shift can be chased
        Button(dc, "dev.open", new Rect(card.X + 12 * u, card.Y + 12 * u, 66 * u, 26 * u), "DEV", true, 11 * u);
#endif
    }

    // ------------------------------------------------------------------ death

    private void DrawDeadScreen(DrawingContext dc)
    {
        double u = U;
        dc.DrawRectangle(Paint(30, 8, 8, 168), null, new Rect(0, 0, Width, Height));

        double w = Math.Min(520 * u, Width - 60 * u);
        double h = Math.Min(300 * u, Height - 60 * u);
        Rect card = new((Width - w) * 0.5, (Height - h) * 0.5, w, h);
        Card(dc, card);

        double cx = card.X + w * 0.5;
        GoldText(dc, "THE MINE WON", cx, card.Y + 52 * u, 0.52 * u, Paint(60, 10, 10, 180));

        string reason = Game.DeathReason.Length > 0 ? Game.DeathReason : "The shift ended badly.";
        FormattedText r = Plain(reason, 15 * u, Paint(240, 200, 190));
        dc.DrawText(r, new Point(cx - r.Width * 0.5, card.Y + 74 * u));

        string lost = Game.LostValue > 0
            ? $"You lost ore worth ${Game.LostValue:N0}. Your supplies are still in your pack."
            : "You were carrying no ore.";
        FormattedText l = Plain(lost, 13 * u, Muted);
        dc.DrawText(l, new Point(cx - l.Width * 0.5, card.Y + 104 * u));

        Button(dc, "dead.continue", new Rect(card.X + 30 * u, card.Bottom - 84 * u, w - 60 * u, 54 * u),
            "CONTINUE", true, 17 * u, primary: true);
    }

    // ------------------------------------------------------------------ help

    private static readonly string[] HelpLines =
    {
        "MOVE      thumbstick — walk, climb ladders, swim",
        "                 push down on solid ground to crawl",
        "DIG        hold DIG; the stick aims the swing:",
        "                 up = ceiling, down = floor, sideways = wall",
        "JUMP      hold to swim upward, tap to hop off a ladder",
        "PROMPT     tap the gold button — rest, trade, ride the lift",
        "USE        hold to open the item wheel (ladder, support,",
        "                 plank, TNT, pump, shaft, oil, bread +40):",
        "                 slide the stick to choose, release to use",
        "II           pause · save, load, help, sound, volume,",
        "                 vibration and the LEFT-HANDED switch",
        "",
        "Underground the lantern burns oil and every swing costs",
        "energy — come back up, sell the haul, sleep, dig deeper.",
    };

    private void DrawHelpScreen(DrawingContext dc)
    {
        double u = U;
        dc.DrawRectangle(Paint(8, 10, 14, 200), null, new Rect(0, 0, Width, Height));

        double w = Math.Min(700 * u, Width - 50 * u);
        double h = Math.Min(Height - 30 * u, 460 * u);
        Rect card = new((Width - w) * 0.5, (Height - h) * 0.5, w, h);
        Card(dc, card);

        GoldText(dc, "HOW TO PLAY", card.X + w * 0.5, card.Y + 44 * u, 0.5 * u);

        // the control table is scaled to fit whatever height the card has on this screen
        double top = card.Y + 64 * u;
        double bottom = card.Bottom - 64 * u;
        double lineH = Math.Min(19 * u, (bottom - top) / HelpLines.Length);
        double size = Math.Clamp(lineH * 0.66, 8 * u, 12.5 * u);

        double y = top;
        foreach (string line in HelpLines)
        {
            if (line.Length == 0) { y += lineH * 0.5; continue; }
            bool heading = line.StartsWith("MOVE") || line.StartsWith("DIG") || line.StartsWith("JUMP")
                || line.StartsWith("PROMPT") || line.StartsWith("USE") || line.StartsWith("II");
            Text(dc, line, card.X + 24 * u, y, heading ? size : size * 0.94, heading ? TextBrush : Muted);
            y += lineH;
        }

        Button(dc, "help.close", new Rect(card.X + 24 * u, card.Bottom - 56 * u, w - 48 * u, 42 * u),
            "BACK TO THE GAME", true, 15 * u, primary: true);
    }

    // ------------------------------------------------------------------ save slots

    private void DrawSlotsScreen(DrawingContext dc)
    {
        double u = U;
        dc.DrawRectangle(Paint(8, 10, 14, 208), null, new Rect(0, 0, Width, Height));

        double w = Math.Min(780 * u, Width - 44 * u);
        double gap = 10 * u;
        double h = Math.Min(3 * 112 * u + 2 * gap + 150 * u, Height - 30 * u);
        // the three cards share whatever is left under the title and above the close button
        double cardH = Math.Clamp((h - 78 * u - 60 * u - 20 * u - gap * 2) / 3, 62 * u, 112 * u);
        Rect card = new((Width - w) * 0.5, (Height - h) * 0.5, w, h);
        Card(dc, card);

        double cx = card.X + w * 0.5;
        GoldText(dc, _slotSaveMode ? "SAVE GAME" : "LOAD GAME", cx, card.Y + 44 * u, 0.46 * u);
        // the running shift's own slot is kept up to date by sleeping, so in save mode the panel says
        // so where the player is deciding whether to press SAVE at all
        Text(dc, _slotSaveMode && ActiveSlot >= 1
                ? $"Sleeping at the shelter keeps slot {ActiveSlot} up to date."
                : "The gold-edged card is the shift you played last.",
            card.X + 24 * u, card.Y + 56 * u, 12 * u, Muted);

        int favoured = FavouredSlot;
        double y = card.Y + 78 * u;

        for (int slot = 1; slot <= SaveGame.SlotCount; slot++)
        {
            SaveGame.SaveSlotInfo? info = SaveGame.ReadInfo(slot);
            bool exists = SaveGame.HasSave(slot);
            bool favour = slot == favoured;
            // the card holding the running shift is the one this panel writes into. While it is up to
            // date — nothing dug, bought or sold since the write, and no time spent back in the world
            // — it offers no SAVE at all, only a tick where the button was, so a tap on SAVE visibly
            // lands: the button goes and the row below it reads back the fresh figures
            bool running = exists && slot == ActiveSlot;
            bool written = _slotSaveMode && running && !_slotMovedOn;
            bool canSave = _slotSaveMode && !written;

            Rect row = new(card.X + 20 * u, y, w - 40 * u, cardH);
            dc.DrawRoundedRectangle(favour ? Paint(245, 179, 1, 24) : Paint(255, 255, 255, 0x0E),
                new Pen(favour ? Paint(245, 179, 1, 0xCC) : Paint(255, 255, 255, 0x20), 1.4), row, 12 * u, 12 * u);

            Text(dc, $"SLOT {slot}", row.X + 14 * u, row.Y + 6 * u, 13 * u, favour ? Gold : TextBrush);
            if (exists && info != null)
            {
                Text(dc, $"Day {info.Day} · {info.Clock} · ${info.Cash:N0}", row.X + 14 * u, row.Y + 25 * u, 12.5 * u, TextBrush);
                Text(dc, $"{info.DepthFeet} ft deep · best {info.DeepestDepthFeet} ft · pack {info.PackUsed}/{info.PackCapacity}",
                    row.X + 14 * u, row.Y + 44 * u, 11.5 * u, Muted);
                if (cardH >= 96 * u) Text(dc, info.Gear, row.X + 14 * u, row.Y + 64 * u, 11 * u, Muted);
            }
            else
            {
                Text(dc, "Empty slot", row.X + 14 * u, row.Y + 30 * u, 12.5 * u, Muted);
            }

            // the card's two actions: the write (or the tick that replaces it) and the load. A tall
            // card stacks them on the right, a short one keeps them side by side
            double bw = 104 * u, bh = Math.Min(42 * u, cardH - 16 * u);
            double mid = row.Y + (cardH - bh) * 0.5;
            double bx = row.Right - bw - 14 * u;
            bool tall = cardH >= 96 * u;
            Rect writeBox = new(bx, tall && exists ? row.Y + 12 * u : mid, bw, bh);
            Rect loadBox = new(bx, tall && exists ? row.Y + 60 * u : mid, bw, bh);
            if (exists && !tall && (canSave || written)) loadBox = new Rect(bx - bw - 8 * u, mid, bw, bh);

            if (written)
                Badge(dc, writeBox, "SAVED", C.Good, 12.5 * u);
            else if (canSave)
                Button(dc, $"slot.save:{slot}", writeBox,
                    exists ? (running ? "SAVE HERE" : "OVERWRITE") : "SAVE HERE", true, 12.5 * u, primary: favour);

            if (exists)
                Button(dc, $"slot.load:{slot}", loadBox, "LOAD", true, 12.5 * u, primary: !_slotSaveMode && favour);

            y += cardH + gap;
        }

        Button(dc, "slots.close", new Rect(card.X + 20 * u, card.Bottom - 60 * u, w - 40 * u, 46 * u),
            "CLOSE", true, 15 * u);
    }
}
