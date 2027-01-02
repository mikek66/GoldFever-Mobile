using RectF = Android.Graphics.RectF;
using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.Gameplay;
using GoldFever.Rendering;
using GoldFever.World;
using System.Windows;
using System.Windows.Media;

namespace GoldFever;

/// <summary>Drawing of the frame, the immediate-mode touch widgets and the touch dispatch.</summary>
public sealed partial class GoldFeverGame
{
    private static readonly Typeface UiFace =
        new(new FontFamily("Segoe UI, Bahnschrift"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private static readonly Brush Gold = C.Brush(C.Gold);
    private static readonly Brush TextBrush = C.Brush(C.Text);
    private static readonly Brush Muted = C.Brush(C.Muted);
    private static readonly Brush Good = C.Brush(C.Good);
    private static readonly Brush Danger = C.Brush(C.Danger);
    private static readonly Brush Cyan = C.Brush(C.Cyan);

    /// <summary>Paints one frame: the world, the HUD over it, then whatever card is open.</summary>
    public void Draw(DrawingContext dc)
    {
        // the world view floods the screen with its own backdrop (the cave, the sky, the mine), so
        // there is no clear of our own to do first: painting one only to cover it again every frame
        // was a full-screen fill for nothing
        _hits.Clear();
        _hitClip = null;
        _hitsEnabled = true;
        if (Game.World == null) return;

        View.Draw(dc);

        if (Game.Screen != ScreenState.MainMenu)
        {
            // the gauges, the pack strip and the thumb buttons show under every card, but while one
            // is open they are only scenery: the card's own buttons are the ones a finger may hit
            _hitsEnabled = Game.Screen == ScreenState.Playing;
            DrawHud(dc);
            _hitsEnabled = true;
        }

        switch (Game.Screen)
        {
            case ScreenState.MainMenu: DrawTitleScreen(dc); break;
            case ScreenState.Paused: DrawPausedOrDev(dc); break;
            case ScreenState.Store: DrawStoreScreen(dc); break;
            case ScreenState.Shelter: DrawShelterScreen(dc); break;
            case ScreenState.Dead: DrawDeadScreen(dc); break;
            case ScreenState.Help: DrawHelpScreen(dc); break;
            case ScreenState.Slots: DrawSlotsScreen(dc); break;
        }
    }

    // ------------------------------------------------------------------ widgets

    private bool IsPressed(string id)
    {
        foreach (string role in _touches.Values)
            if (role == id) return true;
        return false;
    }

    /// <summary>
    /// A themed button. Returns false when it is disabled (nothing is registered then). The corner
    /// radius is in pixels like the rest of the drawing, so a caller that wants soft, phone-sized
    /// corners passes one measured in dp (see the thumb cluster in <c>GoldFeverGame.Play.cs</c>).
    /// </summary>
    private bool Button(DrawingContext dc, string id, Rect rect, string label, bool enabled = true,
        double size = 15, bool primary = false, bool danger = false, double radius = 12)
    {
        bool down = IsPressed(id);
        double inset = down ? 1.5 : 0;
        Rect r = new(rect.X + inset, rect.Y + inset, rect.Width - inset * 2, rect.Height - inset * 2);

        Brush fill = !enabled ? Paint(34, 38, 45, 130)
            : danger ? Paint(112, 40, 40, down ? 255 : 224)
            : primary ? Paint(245, 179, 1, down ? 255 : 236)
            : Paint(40, 46, 55, down ? 255 : 224);
        Brush border = !enabled ? Paint(255, 255, 255, 0x18) : Paint(255, 255, 255, 0x30);
        dc.DrawRoundedRectangle(fill, new Pen(border, 1.2), r, radius, radius);

        Brush textColor = !enabled ? Paint(150, 154, 160, 140) : primary ? Paint(24, 20, 10) : TextBrush;
        FormattedText text = Plain(label, size, textColor);
        // a label that carries a price tag ("SELL ALL $60,500") shrinks a little rather than spilling
        // out of its button on a narrow screen
        double room = r.Width - 8 * U;
        if (text.Width > room && room > 0) text = Plain(label, size * room / text.Width, textColor);
        dc.DrawText(text, new Point(r.X + (r.Width - text.Width) * 0.5,
            r.Y + (r.Height - text.Height) * 0.5));
        if (enabled) Register(id, r);
        return enabled;
    }

    /// <summary>
    /// A flat chip that reports a state where a button would sit — the "SAVED" tick on a slot card.
    /// It takes no taps, because whatever it reports has already happened.
    /// </summary>
    private static void Badge(DrawingContext dc, Rect rect, string label, Color accent, double size)
    {
        dc.DrawRoundedRectangle(C.Brush(accent.R, accent.G, accent.B, 0x1C),
            new Pen(C.Brush(accent.R, accent.G, accent.B, 0x80), 1.2), rect, 12, 12);
        FormattedText text = Plain(label, size, C.Brush(accent));
        dc.DrawText(text, new Point(rect.X + (rect.Width - text.Width) * 0.5,
            rect.Y + (rect.Height - text.Height) * 0.5));
    }

    /// <summary>A small square button with a glyph (pause, sound, close).</summary>
    private void IconButton(DrawingContext dc, string id, Rect rect, string glyph, bool active = false)
    {
        bool down = IsPressed(id);
        dc.DrawRoundedRectangle(active ? Paint(245, 179, 1, down ? 255 : 226) : Paint(22, 26, 32, down ? 255 : 214),
            new Pen(Paint(255, 255, 255, 0x3A), 1.2), rect, 10, 10);
        FormattedText text = Plain(glyph, rect.Height * 0.42, active ? Paint(24, 20, 10) : TextBrush);
        dc.DrawText(text, new Point(rect.X + (rect.Width - text.Width) * 0.5,
            rect.Y + (rect.Height - text.Height) * 0.5));
        Register(id, rect);
    }

    /// <summary>A titled section band for the panels.</summary>
    private void SectionTitle(DrawingContext dc, string title, double x, double y, double width)
    {
        dc.DrawRectangle(Paint(245, 179, 1, 26), null, new Rect(x, y, width, 26 * Ui));
        Text(dc, title.ToUpperInvariant(), x + 10 * Ui, y + 5 * Ui, 12.5 * Ui, Gold);
    }

    /// <summary>Raised when the player picks Quit on the title screen.</summary>
    public event Action? QuitRequested;

    /// <summary>A brush from integer colour components, so the UI code can read like the art data.</summary>
    private static SolidColorBrush Paint(int r, int g, int b, int a = 255)
        => C.Brush((byte)r, (byte)g, (byte)b, (byte)a);

    // ------------------------------------------------------------------ touch

    /// <summary>Touch down: joystick and action buttons while playing, ordinary buttons elsewhere.</summary>
    public void TouchDown(int pointerId, double x, double y)
    {
        if (Game.Screen == ScreenState.Playing && View.JoystickHitArea(x, y))
        {
            _touches[pointerId] = "@joy";
            View.JoystickDown(x, y);
            return;
        }

        // a finger anywhere on the trading post's list may drag it, even when it landed on a buy or
        // sell button: that button only fires if the finger lifts without travelling (see TouchUp)
        if (Game.Screen == ScreenState.Store && InStoreList(x, y))
        {
            _dragPointer = pointerId;
            _dragMoved = false;
            _dragY = y;
            _dragStartScroll = _storeScroll;
        }

        string? action = ActionAt(x, y);
        if (action == null) return;

        _touches[pointerId] = action;
        switch (action)
        {
            // held controls react at once, so digging and jumping feel immediate
            case "@dig": Input.VDigHeld = true; break;
            case "@jump": Input.VJumpHeld = true; Input.TriggerJump(); break;
            case "@build": Input.VBuildHeld = true; break;
            case "@use": Input.TriggerInteract(); break;
            default: Audio?.Play(SfxCue.UiClick, 0.5); break;
        }
    }

    public void TouchMove(int pointerId, double x, double y)
    {
        if (pointerId == _dragPointer) DragStore(y);

        if (!_touches.TryGetValue(pointerId, out string? role)) return;
        if (role == "@joy") View.JoystickMove(x, y);
    }

    /// <summary>
    /// Slides the trading post's list under the finger, as a list does: the content follows the
    /// thumb, so dragging upwards walks down the shelf and dragging downwards walks back up it. A
    /// finger has to travel further than a tap's wobble before the gesture counts as a drag, so a
    /// slightly clumsy tap still buys and sells.
    /// </summary>
    private void DragStore(double y)
    {
        if (_dragY < 0 || Game.Screen != ScreenState.Store) return;

        double dy = y - _dragY;
        if (!_dragMoved)
        {
            const double slop = 8;                          // dp the finger may stray and still be a tap
            if (Math.Abs(dy) < slop * U) return;
            _dragMoved = true;
            dy -= Math.Sign(dy) * slop * U;                 // keep the list from jumping as the drag starts
        }
        _storeScroll = C.Clamp(_dragStartScroll - dy, 0, _storeScrollMax);
    }

    /// <summary>True when a point is over the scrolling part of the trading post.</summary>
    private bool InStoreList(double x, double y)
        => x >= _storeList.X && x <= _storeList.Right && y >= _storeList.Y && y <= _storeList.Bottom;

    public void TouchUp(int pointerId, double x, double y)
    {
        bool dragged = pointerId == _dragPointer && _dragMoved;
        if (pointerId == _dragPointer)
        {
            _dragPointer = -1;
            _dragY = -1;
            _dragMoved = false;
        }

        if (!_touches.TryGetValue(pointerId, out string? role)) return;
        _touches.Remove(pointerId);

        switch (role)
        {
            case "@joy": View.JoystickUp(); return;
            case "@dig": Input.VDigHeld = false; return;
            case "@jump": Input.VJumpHeld = false; return;
            case "@build": Input.VBuildHeld = false; return;   // the game places the wheel slot on release
            case "@use": return;                              // the one-shot already fired on the way down
        }

        // an ordinary button only fires when the finger is still on it and did not scroll the list
        if (!dragged && ActionAt(x, y) == role) Fire(role);
    }

    /// <summary>
    /// Runs the action behind a menu button. A malformed or unexpected action must never take the
    /// game down, so anything it throws is caught and reported instead.
    /// </summary>
    private void Fire(string action)
    {
        try
        {
            RunAction(action);
        }
        catch (Exception ex)
        {
            Android.Util.Log.Error("GoldFever", $"action '{action}' failed: {ex}");
        }
    }

    private void RunAction(string action)
    {
        if (RunDevAction(action)) return;   // development builds only; a no-op in a release build

        switch (action)
        {
            case "@pause": Game.TogglePause(); break;

            case "menu.new": StartNewShift(); break;
            case "menu.load": OpenSlots(saveMode: false, ScreenState.MainMenu); break;
            case "menu.help": HelpReturn = ScreenState.MainMenu; Game.SetScreen(ScreenState.Help); break;
            case "menu.sound": SoundToggle(); break;
            case "menu.quit": QuitRequested?.Invoke(); break;

            case "pause.resume": Game.ClosePanel(); break;
            case "pause.save": OpenSlots(saveMode: true, ScreenState.Paused); break;
            case "pause.load": OpenSlots(saveMode: false, ScreenState.Paused); break;
            case "pause.help": HelpReturn = ScreenState.Paused; Game.SetScreen(ScreenState.Help); break;
            case "pause.sound": SoundToggle(); break;
            case "pause.vib": HapticsToggle(); break;
            case "pause.hand": LeftHandedToggle(); break;
            case "pause.title":
                AutoSaveActiveSlot(quiet: true);   // the shift is being left behind: no toast either way
                ClearActiveSlot();
                Game.NewGame();
                Game.SetScreen(ScreenState.MainMenu);
                break;

            case "vol.down": Audio.Volume = Math.Max(0, Audio.Volume - 0.1); SaveSoundSettings(); break;
            case "vol.up": Audio.Volume = Math.Min(1, Audio.Volume + 0.1); SaveSoundSettings(); break;

            case "dead.continue":
                Game.ContinueAfterDeath();
                // the day ended badly, but a shift that lives in a slot is written again as the
                // miner wakes, so the slot holds the morning he wakes up to
                if (AutoSaveActiveSlot())
                    Game.ShowToast($"You wake up bruised — day {Game.Day} · saved to slot {ActiveSlot}", 2.6);
                break;

            case "help.close": Game.SetScreen(HelpReturn); break;

            case "shelter.sleep":
                Game.SleepAndEndDay();
                // the night's sleep auto-saves: once the shift has been written to a slot, sleeping
                // writes it again, so the slot always holds the morning the miner wakes to. A shift
                // that has never been saved has no slot to keep up to date and sleeps silently.
                if (AutoSaveActiveSlot())
                    Game.ShowToast($"Day {Game.Day} — rested and ready · saved to slot {ActiveSlot}", 2.6);
                break;
            case "shelter.close": Game.ClosePanel(); break;

            case "store.close": Game.ClosePanel(); break;
            case "store.sellhaul":
                int got = Game.SellAllLoot();
                if (got > 0) Game.ShowToast($"Sold the haul for ${got:N0}", 1.8);
                break;

            case "slots.close": Game.SetScreen(_slotReturn); break;
        }

        if (action.StartsWith("slot.save:", StringComparison.Ordinal))
            SaveSlot(int.Parse(Tail(action, "slot.save:")));
        else if (action.StartsWith("slot.load:", StringComparison.Ordinal))
            LoadSlot(int.Parse(Tail(action, "slot.load:")));
        else if (action.StartsWith("store.sell:", StringComparison.Ordinal))
        {
            ItemKind kind = ParseKind(Tail(action, "store.sell:"));
            int cash = Game.SellLoot(kind, 1);
            if (cash > 0) Game.ShowToast($"Sold one {Items.Get(kind).Name} for ${cash}", 1.4);
        }
        else if (action.StartsWith("store.sellall:", StringComparison.Ordinal))
        {
            ItemKind kind = ParseKind(Tail(action, "store.sellall:"));
            int cash = Game.SellLoot(kind, Game.Pack.Count(kind));
            if (cash > 0) Game.ShowToast($"Sold ${cash} of {Items.Get(kind).Name}", 1.6);
        }
        else if (action.StartsWith("store.sellsupplyall:", StringComparison.Ordinal))
        {
            ItemKind kind = ParseKind(Tail(action, "store.sellsupplyall:"));
            int cash = Game.SellSupply(kind, Game.Pack.Count(kind));
            if (cash > 0) Game.ShowToast($"Sold ${cash} of {Items.Get(kind).Name}", 1.6);
        }
        else if (action.StartsWith("store.sellsupply:", StringComparison.Ordinal))
        {
            ItemKind kind = ParseKind(Tail(action, "store.sellsupply:"));
            int cash = Game.SellSupply(kind, 1);
            if (cash > 0) Game.ShowToast($"Sold one {Items.Get(kind).Name} for ${cash}", 1.4);
        }
        else if (action.StartsWith("store.buy:", StringComparison.Ordinal))
        {
            ItemKind kind = ParseKind(Tail(action, "store.buy:"));
            Game.BuySupply(kind);
        }
        else if (action.StartsWith("gear.", StringComparison.Ordinal))
        {
            BuyGear(Tail(action, "gear."));
        }
    }

    /// <summary>The part of an action id after its prefix ("store.buy:Bread" → "Bread").</summary>
    private static string Tail(string action, string prefix) => action[prefix.Length..];

    /// <summary>The item of a store row, or <see cref="ItemKind.Bread"/> when an id is malformed.</summary>
    private static ItemKind ParseKind(string name)
        => Enum.TryParse(name, out ItemKind kind) ? kind : ItemKind.Bread;
}
