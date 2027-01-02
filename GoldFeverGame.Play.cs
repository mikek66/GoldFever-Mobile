using GoldFever.Core;
using GoldFever.Gameplay;
using GoldFever.Rendering;
using GoldFever.World;
using System.Windows;
using System.Windows.Media;

namespace GoldFever;

/// <summary>
/// The HUD and the in-game touch controls: the gauges, the backpack strip, the fog-of-war map and
/// the finger buttons. The desktop draws the same gauges from the Sheet3 art; on a phone they are
/// rebuilt from the same art's colours and icons, sized in dp so they stay readable.
/// </summary>
public sealed partial class GoldFeverGame
{
    private double U => Ui;

    private void DrawHud(DrawingContext dc)
    {
        double u = U;

        // ---- the gauges (top-left) ----
        double cardW = 250 * u, cardH = 78 * u;
        Rect card = new(14 * u, 14 * u, cardW, cardH);
        Card(dc, card, 14 * u);

        double barX = card.X + 14 * u, barW = cardW - 28 * u, barH = 15 * u;
        double barY = card.Y + 14 * u;
        Gauge(dc, barX, barY, barW, barH, Game.Health / Game.MaxHealth,
            Paint(196, 62, 62), Paint(235, 120, 100));
        Text(dc, $"{(int)Math.Ceiling(Math.Max(0, Game.Health))}", barX + 6 * u, barY + 0.5 * u, 11 * u, TextBrush);

        barY += barH + 7 * u;
        Gauge(dc, barX, barY, barW, barH, Game.Energy / Game.MaxEnergy,
            Paint(214, 158, 30), Paint(255, 214, 108));
        Text(dc, $"{(int)Math.Ceiling(Math.Max(0, Game.Energy))}", barX + 6 * u, barY + 0.5 * u, 11 * u,
            Paint(30, 24, 10));
        if (Game.Energy < 20)
            Text(dc, "LOW", barX + barW - 34 * u, barY + 0.5 * u, 11 * u, Danger);

        // the lantern: the sheet's four oil levels, plus a bar for how full it is
        barY += barH + 7 * u;
        string lamp = Game.Fuel / Game.MaxFuel > 0.70 ? "oil_full"
            : Game.Fuel / Game.MaxFuel > 0.40 ? "oil_high"
            : Game.Fuel / Game.MaxFuel > 0.08 ? "oil_low"
            : "oil_empty";
        if (SpriteAtlas.Has(lamp))
        {
            Sprite s = SpriteAtlas.Get(lamp);
            double h = 16 * u, w = h * s.Aspect;
            dc.DrawImage(s.Bitmap, new Rect(barX, barY, w, h));
            Gauge(dc, barX + w + 8 * u, barY + 3 * u, barW - w - 8 * u, 10 * u, Game.Fuel / Game.MaxFuel,
                Paint(120, 96, 40), Paint(255, 214, 120));
        }

        // ---- the breath meter: only while his head is under water or his air is low ----
        double breath = C.Clamp(Game.Breath / Game.MaxBreath, 0, 1);
        if (breath < 0.999 || Game.Miner.Submerged)
        {
            double y = card.Bottom + 6 * u;
            Rect air = new(card.X, y, cardW, 18 * u);
            dc.DrawRoundedRectangle(Paint(14, 20, 26, 220), new Pen(Paint(120, 200, 235, 0x66), 1), air, 9 * u, 9 * u);
            Gauge(dc, air.X + 3 * u, air.Y + 3 * u, (cardW - 6 * u) * breath, 12 * u, 1,
                Game.Breath <= 0.001 ? Paint(196, 62, 62) : Paint(60, 140, 190), Cyan);
        }

        // ---- day, clock and depth (top-centre) ----
        double cx = Width * 0.5;
        string dayText = $"Day {Game.Day}  ·  {Game.ClockText}  ·  {Game.SkyLabel}";
        string depthText = Game.OnSurface
            ? "On the surface"
            : $"{Game.DepthFeet} ft deep  ·  best {Game.DeepestDepthFeet} ft";
        FormattedText day = Plain(dayText, 15 * u, TextBrush);
        FormattedText depth = Plain(depthText, 12.5 * u, Muted);
        double infoW = Math.Max(day.Width, depth.Width) + 28 * u;
        Rect info = new(cx - infoW * 0.5, 12 * u, infoW, 48 * u);
        dc.DrawRoundedRectangle(Paint(14, 17, 22, 176), null, info, 12 * u, 12 * u);
        dc.DrawText(day, new Point(cx - day.Width * 0.5, info.Y + 4 * u));
        dc.DrawText(depth, new Point(cx - depth.Width * 0.5, info.Y + 25 * u));

        // ---- cash, pause and the map (top-right): the map owns the corner now, so the purse and the
        // pause button slide left of it instead of sitting in the corner above it ----
        double rightEdge = Width - 14 * u;

        double mapH = Math.Min(140 * u, Height * 0.32);
        double mapW = mapH * (Minimap.DisplayW / Minimap.DisplayH);
        Rect mapCard = new(rightEdge - mapW - 12 * u, 12 * u, mapW + 12 * u, mapH + 12 * u);
        dc.DrawRoundedRectangle(Paint(10, 12, 16, 214), new Pen(Paint(255, 255, 255, 0x22), 1), mapCard, 10 * u, 10 * u);
        dc.DrawImage(Map.Bitmap, new Rect(mapCard.X + 6 * u, mapCard.Y + 6 * u, mapW, mapH));

        Rect pauseRect = new(mapCard.X - 8 * u - 46 * u, 12 * u, 46 * u, 40 * u);

        FormattedText cash = Plain($"${Game.Cash:N0}", 16 * u, Gold);
        double cashRight = pauseRect.X - 8 * u;
        Rect cashCard = new(cashRight - cash.Width - 28 * u, 12 * u, cash.Width + 28 * u, 36 * u);
        dc.DrawRoundedRectangle(Paint(14, 17, 22, 186), null, cashCard, 10 * u, 10 * u);
        dc.DrawText(cash, new Point(cashCard.X + 14 * u, cashCard.Y + 7 * u));

        IconButton(dc, "@pause", pauseRect, "II");

        DrawPackStrip(dc, card.Bottom + (breath < 0.999 || Game.Miner.Submerged ? 26 * u : 6 * u));
        DrawActionButtons(dc);
        DrawPrompts(dc, cx);
    }

    /// <summary>
    /// The backpack strip: one icon per slot, pieces of a kind sharing a slot, and the count in the
    /// corner of the stack's first cell (two-slot relics repeat their icon, faded, in their second).
    /// </summary>
    private void DrawPackStrip(DrawingContext dc, double top)
    {
        double u = U;
        const int perRow = 11;
        double cell = 22 * u, gap = 3 * u;
        double x0 = 14 * u;
        int capacity = Math.Max(1, Game.Pack.Capacity);
        int cols = Math.Min(perRow, capacity);
        int rows = (capacity + perRow - 1) / perRow;
        Rect background = new(x0 - 5 * u, top, cols * (cell + gap) + 7 * u, rows * (cell + gap) + 7 * u);
        dc.DrawRoundedRectangle(Paint(14, 17, 22, 210), new Pen(Paint(255, 255, 255, 0x2A), 1),
            background, 8 * u, 8 * u);

        int drawn = 0;
        foreach (KeyValuePair<ItemKind, int> stack in Game.Pack.Stacks)
        {
            ItemInfo info = Items.Get(stack.Key);
            int perStack = Math.Max(1, info.StackMax);
            for (int left = stack.Value; left > 0 && drawn < capacity; left -= perStack)
            {
                int inStack = Math.Min(perStack, left);
                for (int s = 0; s < info.Slots && drawn < capacity; s++)
                {
                    double x = x0 + drawn % perRow * (cell + gap);
                    double y = top + 3.5 * u + drawn / perRow * (cell + gap);
                    Rect box = new(x, y, cell, cell);
                    dc.DrawRoundedRectangle(Paint(255, 255, 255, s == 0 ? 0x1E : 0x10), null, box, 5 * u, 5 * u);

                    string icon = SpriteAtlas.Has(info.Sprites[0]) ? info.Sprites[0]
                        : SpriteAtlas.Has(info.Icon) ? info.Icon : "";
                    if (icon.Length > 0)
                    {
                        Sprite sprite = SpriteAtlas.Get(icon);
                        double ih = cell * 0.78, iw = ih * sprite.Aspect;
                        if (iw > cell * 0.86) { iw = cell * 0.86; ih = iw / sprite.Aspect; }
                        if (s > 0) dc.PushOpacity(0.45);
                        dc.DrawImage(sprite.Bitmap, new Rect(box.X + (cell - iw) * 0.5, box.Y + (cell - ih) * 0.5, iw, ih));
                        if (s > 0) dc.Pop();
                    }
                    if (s == 0 && inStack > 1)
                        Text(dc, inStack.ToString(), box.X + cell - 11 * u, box.Y + cell - 14 * u, 9.5 * u, TextBrush);

                    drawn++;
                }
            }
        }
    }

    /// <summary>
    /// The thumb buttons: DIG is the big one, JUMP and the hold-to-use item wheel (its action is
    /// still <c>"@build"</c>, only the label reads USE). There is no EAT button — a bread roll is a
    /// slot on that wheel, and reaching for the shelter or the trading post is the gold prompt's job.
    /// The cluster lives in the corner the stick is not in: bottom-right for a right-handed player,
    /// mirrored into the bottom-left for a left-handed one, so DIG stays under the thumb that is not
    /// steering the miner.
    /// </summary>
    private void DrawActionButtons(DrawingContext dc)
    {
        double u = U;
        double bottom = Height - 20 * u;

        Rect dig, jump, use;
        if (LeftHanded)
        {
            double left = 20 * u;
            dig = new(left, bottom - 106 * u, 106 * u, 106 * u);
            jump = new(dig.Right + 12 * u, bottom - 88 * u, 80 * u, 88 * u);
            use = new(dig.X, dig.Y - 12 * u - 60 * u, 106 * u, 60 * u);
        }
        else
        {
            double right = Width - 20 * u;
            dig = new(right - 106 * u, bottom - 106 * u, 106 * u, 106 * u);
            jump = new(dig.X - 12 * u - 80 * u, bottom - 88 * u, 80 * u, 88 * u);
            use = new(dig.X, dig.Y - 12 * u - 60 * u, 106 * u, 60 * u);
        }

        // DIG: the biggest target on the screen, and the one that is held
        bool digging = Input.VDigHeld;
        Rect digFace = new(dig.X + (digging ? 2 : 0), dig.Y + (digging ? 2 : 0),
            dig.Width - (digging ? 4 : 0), dig.Height - (digging ? 4 : 0));
        dc.DrawRoundedRectangle(digging ? Paint(245, 179, 1, 240) : Paint(44, 50, 60, 228),
            new Pen(digging ? Paint(255, 236, 176, 0xCC) : Paint(255, 255, 255, 0x3C), 1.6), digFace, 22 * u, 22 * u);

        string pickSprite = Gear.PickSprite[Math.Clamp(Game.PickTier, 0, 3)];
        if (SpriteAtlas.Has(pickSprite))
        {
            Sprite pick = SpriteAtlas.Get(pickSprite);
            double ih = 44 * u, iw = ih * pick.Aspect;
            dc.DrawImage(pick.Bitmap, new Rect(digFace.X + (digFace.Width - iw) * 0.5, digFace.Y + 10 * u, iw, ih));
        }
        FormattedText digLabel = Plain("DIG", 15 * u, digging ? Paint(24, 20, 10) : TextBrush);
        dc.DrawText(digLabel, new Point(digFace.X + (digFace.Width - digLabel.Width) * 0.5, digFace.Bottom - 34 * u));
        Register("@dig", digFace);

        // JUMP and USE wear corners as soft as DIG's, so the thumb cluster reads as one set of
        // finger buttons rather than two slabs beside a rounded one
        Button(dc, "@jump", jump, "JUMP", true, 14 * u, radius: 20 * u);
        Button(dc, "@build", use, "USE", true, 14 * u, radius: 20 * u);
    }

    /// <summary>A rounded two-tone bar (the reading the Sheet3 gauges give on the desktop).</summary>
    private static void Gauge(DrawingContext dc, double x, double y, double w, double h, double fraction,
        Brush back, Brush front)
    {
        Rect bar = new(x, y, Math.Max(2, w), h);
        dc.DrawRoundedRectangle(Paint(9, 11, 14, 220), new Pen(Paint(255, 255, 255, 0x1E), 1), bar, h * 0.5, h * 0.5);
        double fill = Math.Max(0, Math.Min(1, fraction));
        if (fill <= 0.001) return;
        Rect inner = new(x + 1.5, y + 1.5, Math.Max(1, (w - 3) * fill), h - 3);
        dc.DrawRoundedRectangle(back, null, inner, inner.Height * 0.5, inner.Height * 0.5);
        Rect shine = new(inner.X, inner.Y, inner.Width, Math.Max(1, inner.Height * 0.45));
        dc.DrawRoundedRectangle(front, null, shine, shine.Height * 0.5, shine.Height * 0.5);
    }

    /// <summary>
    /// The interaction prompt, the toast and the build-wheel hint. The gold prompt is the USE
    /// button: it names whatever the miner is standing by and a tap on it does that thing, so the
    /// thumb cluster needs no grey USE button of its own.
    /// </summary>
    private void DrawPrompts(DrawingContext dc, double cx)
    {
        double u = U;

        if (Game.Screen == ScreenState.Playing && Game.Interact != InteractKind.None && Game.PromptText.Length > 0)
        {
            // the pill is the button: it sinks under the finger like the thumb buttons do, and it
            // is registered last, so it wins over anything of the cluster it may touch
            bool down = IsPressed("@use");
            FormattedText prompt = Plain(Game.PromptText, 15 * u, Paint(24, 20, 10));
            double w = prompt.Width + 46 * u, h = 44 * u;
            Rect pill = new(cx - w * 0.5, Height - 172 * u, w, h);
            Rect face = new(pill.X + (down ? 2 : 0), pill.Y + (down ? 2 : 0),
                pill.Width - (down ? 4 : 0), pill.Height - (down ? 4 : 0));
            dc.DrawRoundedRectangle(Paint(245, 179, 1, down ? 255 : 236),
                new Pen(Paint(255, 236, 176, down ? 0xEE : 0x88), 1.6), face, face.Height * 0.5, face.Height * 0.5);
            dc.DrawText(prompt, new Point(face.X + (face.Width - prompt.Width) * 0.5,
                face.Y + (face.Height - prompt.Height) * 0.5));
            Register("@use", face);
        }

        if (_toastText.Length > 0)
        {
            double alpha = C.Clamp(Game.ToastTimer * 2.5, 0, 1);
            FormattedText toast = Plain(_toastText, 13.5 * u, Paint(236, 231, 220, (byte)(255 * alpha)));
            double w = toast.Width + 28 * u;
            Rect pill = new(cx - w * 0.5, 66 * u, w, 30 * u);
            dc.DrawRoundedRectangle(Paint(14, 17, 22, (byte)(216 * alpha)), null, pill, 15 * u, 15 * u);
            dc.DrawText(toast, new Point(pill.X + 14 * u, pill.Y + 6 * u));
        }

        if (Game.BuildWheelOpen)
            Text(dc, "Move the stick to choose  ·  release USE to use it", cx, Height - 196 * u,
                12.5 * u, Gold);
    }
}
