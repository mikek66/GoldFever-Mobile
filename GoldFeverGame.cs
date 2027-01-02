using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.Gameplay;
using GoldFever.Input;
using GoldFever.Rendering;
using GoldFever.World;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GoldFever;

/// <summary>
/// The Android game: it owns the same <see cref="Gameplay.Game"/> the desktop window owns, drives it
/// from the phone's touch controls and paints it with the shared renderer. Everything the desktop
/// does in XAML — the title screen, the pause card, the trading post, the shelter, the three save
/// slots and the HUD — is drawn straight onto the game canvas here, in the same gold art style, with
/// big touch targets instead of menus.
/// </summary>
public sealed partial class GoldFeverGame
{
    public readonly Game Game = new();
    public readonly TouchInput Input = new();
    public readonly WorldView View;
    public readonly Minimap Map = new();

    /// <summary>The mixer; created once the assets are unpacked.</summary>
    public AudioEngine Audio { get; private set; } = null!;

    /// <summary>The vibration motor; created once the assets are unpacked.</summary>
    public HapticEngine Haptics { get; private set; } = null!;

    /// <summary>Screen size in pixels and the dp scale (sizes in the UI are written in dp).</summary>
    public double Width { get; private set; }
    public double Height { get; private set; }
    public double Ui { get; private set; } = 1;

    /// <summary>The screen a help card returns to.</summary>
    public ScreenState HelpReturn = ScreenState.MainMenu;

    /// <summary>
    /// True while the thumb controls are laid out for a left-handed player: the stick on the
    /// bottom-right, DIG / JUMP / USE on the bottom-left. It is the player's own habit rather than
    /// the shift's, so it is kept in <see cref="ControlsSettings"/> and switched from the pause card.
    /// </summary>
    public bool LeftHanded { get; private set; }

    // ---- save slots ----
    public int ActiveSlot { get; set; }
    private ulong _slotSignature;
    private double _slotClock;
    private bool _slotMovedOn;
    private bool _slotSaveMode;
    private ScreenState _slotReturn = ScreenState.MainMenu;

    // ---- touch ----
    /// <summary>
    /// The touch targets of the frame being drawn, kept in draw order: the last one painted under a
    /// finger wins, so a card covers the HUD behind it, and the same action may appear in several
    /// places (the pack row and the shelf both sell bread).
    /// </summary>
    private readonly List<HitTarget> _hits = new();
    private readonly Dictionary<int, string> _touches = new();

    /// <summary>
    /// One touch target, in pixels. Four floats rather than an Android rectangle: the HUD registers a
    /// dozen of these every frame, and a Java object per target per frame is native memory that only
    /// goes back when the Java heap is collected — which, in a game this small, is never.
    /// </summary>
    private readonly struct HitTarget
    {
        public readonly string Id;
        private readonly float _left, _top, _right, _bottom;

        public HitTarget(string id, double left, double top, double right, double bottom)
        {
            Id = id;
            _left = (float)left;
            _top = (float)top;
            _right = (float)right;
            _bottom = (float)bottom;
        }

        public bool Contains(double x, double y)
            => x >= _left && x <= _right && y >= _top && y <= _bottom;
    }

    /// <summary>False while the HUD behind an open card is painted: there it is scenery, not a target.</summary>
    private bool _hitsEnabled = true;

    /// <summary>The part of the screen a card's targets may live in while its list is scrolled.</summary>
    private Rect? _hitClip;

    // ---- the trading post's scrolling list ----
    private int _dragPointer = -1;
    private bool _dragMoved;
    private double _dragY = -1, _dragStartScroll;
    private double _storeScroll, _storeScrollMax;
    private Rect _storeList = default;                  // the scrollable strip of the card, in pixels

    // ---- cosmetics ----
    private BitmapImage? _artwork;
    private double _time;
    private double _lastMapSync;
    private string _toastText = "";

    public GoldFeverGame()
    {
        View = new WorldView(Game) { Input = Input };
    }

    // ------------------------------------------------------------------ lifecycle

    /// <summary>Loads the artwork, opens the sound and puts the title screen up.</summary>
    public void Start(double uiScale)
    {
        Ui = Math.Max(0.6, uiScale);
        WorldView.UiScale = Ui;

        SpriteAtlas.Load(AppStorage.AssetDir);
        _artwork = LoadArtwork("GoldFeverIcon.jpeg");

        Audio = new AudioEngine();
        Haptics = new HapticEngine();
        SoundSettings.Load(Audio, Haptics);
        Android.Util.Log.Info("GoldFever", $"sound: available={Audio.Available}, "
                                         + $"volume={Audio.Volume:0.00}, on={Audio.Enabled}");
        Android.Util.Log.Info("GoldFever", $"haptics: available={Haptics.Available}, on={Haptics.Enabled}");

        // the thumb layout is the player's own preference, kept with the sound settings
        LeftHanded = ControlsSettings.Load();
        View.LeftHanded = LeftHanded;
        Android.Util.Log.Info("GoldFever", $"controls: {(LeftHanded ? "left-handed" : "right-handed")}");

        // the simulation raises cues, the host turns them into sound and into the heavy moments the
        // phone can feel: without this line the mine has no voice at all and only the HUD's own
        // clicks are heard
        Game.Sound += OnGameSound;

        Game.ScreenChanged += OnScreenChanged;
        Game.NewGame();
        Game.SetScreen(ScreenState.MainMenu);
    }

    private static BitmapImage? LoadArtwork(string fileName)
    {
        try
        {
            string path = Path.Combine(SpriteAtlas.AssetsDir, fileName);
            if (!File.Exists(path)) return null;
            BitmapImage image = new() { CacheOption = BitmapCacheOption.OnLoad };
            using (FileStream fs = File.OpenRead(path))
            {
                image.BeginInit();
                image.StreamSource = fs;
                image.EndInit();
            }
            image.Freeze();
            return image;
        }
        catch (Exception)
        {
            return null;   // the title just runs without its picture
        }
    }

    public void Resize(double width, double height)
    {
        Width = Math.Max(1, width);
        Height = Math.Max(1, height);
        View.SetViewport(Width, Height);
    }

    // ---- frame timing ----
    /// <summary>
    /// Length of one simulation slice. The simulation is tuned for 60 Hz and the pickaxe, the
    /// collisions and the water all assume a step of about this size.
    /// </summary>
    private const double SimSlice = 1.0 / 60.0;

    /// <summary>
    /// Most real time one frame may hand to the simulation. A frame that took longer than one slice
    /// (a GC pause, a heavy draw, the phone waking up) is replayed in <see cref="SimSlice"/>-sized
    /// slices so the mine keeps running at real speed instead of drifting into slow motion; a stall
    /// beyond this is dropped rather than replayed, because catching up on seconds of lost time
    /// would only make the next frame slower still.
    /// </summary>
    private const double MaxCatchUp = 0.1;

    /// <summary>Advances the simulation and the fog-of-war map.</summary>
    public void Update(double dt)
    {
        if (Game.World == null) return;
        _time += dt;

        InputState state = Input.Sample(Game.Miner.X, Game.Miner.CenterY, View.ScreenToWorld);

        // the pause card is the phone's back gesture and its on-screen pause button alike
        if (state.PausePressed && Game.Screen is ScreenState.Playing or ScreenState.Paused)
            Game.TogglePause();

        // a development build can keep the miner fed, lit and healthy for a long test shift
        DevKeepFed();

        // A frame runs one slice of the simulation, and a frame that ran long runs several: the
        // world then advances by the real time that passed, however long the frame took to paint.
        // A one-shot control belongs to the frame, not to each slice, so it only fires on the first
        // one — otherwise a long frame would eat two rolls from one tap, or light two sticks of TNT.
        InputState held = state;
        held.JumpPressed = false;
        held.InteractPressed = false;
        held.EatPressed = false;
        held.TntPressed = false;
        held.TimberPressed = false;
        held.LadderPressed = false;
        held.PausePressed = false;

        double remaining = Math.Min(Math.Max(dt, 0.0), MaxCatchUp);
        bool first = true;
        do
        {
            double slice = Math.Min(SimSlice, remaining);
            Game.Update(slice, first ? state : held);
            first = false;
            remaining -= slice;
        }
        while (remaining > 1e-9);

        _toastText = Game.ToastTimer > 0 ? Game.Toast : "";

        // the minimap only follows the miner, so a handful of charts a second are plenty
        if (_time - _lastMapSync > 0.1)
        {
            _lastMapSync = _time;
            Map.Sync(Game.World, Game.Miner.X, Game.Miner.CenterY);
        }
    }

    /// <summary>The Android back button: it closes whatever card is open before it leaves the game.</summary>
    public void Back()
    {
        if (CloseDev()) return;   // a development card closes before the card under it

        switch (Game.Screen)
        {
            case ScreenState.Playing: Game.TogglePause(); break;
            case ScreenState.Paused:
            case ScreenState.Store:
            case ScreenState.Shelter: Game.ClosePanel(); break;
            case ScreenState.Help: Game.SetScreen(HelpReturn); break;
            case ScreenState.Slots: Game.SetScreen(_slotReturn); break;
        }
    }

    private void OnScreenChanged()
    {
        Android.Util.Log.Info("GoldFever", $"screen -> {Game.Screen} (day {Game.Day}, ${Game.Cash}, {Game.DepthFeet} ft)");
        CloseDev();
        Input.Reset();
        View.JoystickUp();
        _touches.Clear();
        _dragPointer = -1;
        _dragY = -1;
        _dragMoved = false;
        if (Game.Screen == ScreenState.Store)
        {
            _storeScroll = 0;
            _storeScrollMax = 0;
        }
        SaveSoundSettings();
    }

    // ------------------------------------------------------------------ saving

    /// <summary>
    /// True when the shift has changed since its slot was written: something dug, bought, dropped or
    /// sold, or the world simply kept running. The clock and the miner's own spot are left out of
    /// <see cref="SaveGame.ProgressSignature"/> on purpose, so they are compared here: a shift that
    /// only walked about for a while has still moved on and may be saved again.
    /// </summary>
    public bool ShiftMovedOn => ActiveSlot >= 1
        && (_slotSignature != SaveGame.ProgressSignature(Game) || Game.ClockMinutes != _slotClock);

    /// <summary>
    /// Re-reads whether the shift has moved on. It walks the whole mine, so it runs when the slots
    /// card opens and after every write or load — never once per painted frame.
    /// </summary>
    private void RefreshSlotMovedOn() => _slotMovedOn = ShiftMovedOn;

    /// <summary>Notes that the running shift and its slot are back in step (after a write or a load).</summary>
    private void SyncSlotMarkers()
    {
        _slotSignature = SaveGame.ProgressSignature(Game);
        _slotClock = Game.ClockMinutes;
        _slotMovedOn = false;
    }

    /// <summary>Detaches the running shift from any slot: a brand-new shift, or quitting to the title.</summary>
    private void ClearActiveSlot()
    {
        ActiveSlot = 0;
        _slotSignature = 0;
        _slotClock = 0;
        _slotMovedOn = false;
    }

    private void OpenSlots(bool saveMode, ScreenState returnTo)
    {
        _slotSaveMode = saveMode;
        _slotReturn = returnTo;
        RefreshSlotMovedOn();
        Game.SetScreen(ScreenState.Slots);
    }

    /// <summary>
    /// Writes the running shift into the slot it was last saved to — or loaded from — so the night's
    /// sleep at the shelter, and the morning after a bad day, always leave the slot holding the day
    /// the miner wakes up to. A shift that has never been written to a slot has none to keep up to
    /// date and is left alone, so a brand-new shift costs no write. True when the slot was written;
    /// a failed write is reported unless <paramref name="quiet"/> says otherwise (quitting to the
    /// title leaves the shift behind, so there is nothing useful to tell the player).
    /// </summary>
    private bool AutoSaveActiveSlot(bool quiet = false)
    {
        if (ActiveSlot < 1) return false;
        if (SaveGame.Save(Game, ActiveSlot))
        {
            SyncSlotMarkers();
            return true;
        }
        if (!quiet) Game.ShowToast("Autosave failed: " + SaveGame.LastError, 2.6);
        return false;
    }

    /// <summary>The slot the panel points at: the running shift's, else the last played, else a free one.</summary>
    private int FavouredSlot
    {
        get
        {
            if (ActiveSlot >= 1 && SaveGame.HasSave(ActiveSlot)) return ActiveSlot;
            int last = SaveGame.LastUsedSlot;
            if (last >= 1 && SaveGame.HasSave(last)) return last;
            if (!_slotSaveMode) return 0;
            for (int slot = 1; slot <= SaveGame.SlotCount; slot++)
                if (!SaveGame.HasSave(slot)) return slot;
            return 0;
        }
    }

    private void StartNewShift()
    {
        ClearActiveSlot();
        Game.NewGame();
        Game.SetScreen(ScreenState.Playing);
    }

    private void LoadSlot(int slot)
    {
        if (!SaveGame.HasSave(slot)) return;
        if (SaveGame.Load(Game, slot))
        {
            ActiveSlot = slot;
            SyncSlotMarkers();
            Game.SetScreen(ScreenState.Playing);
            Game.ShowToast($"Slot {slot} loaded — day {Game.Day}", 2.2);
        }
        else
        {
            Game.ShowToast("That slot could not be read", 2.4);
        }
    }

    private void SaveSlot(int slot)
    {
        if (!SaveGame.ValidSlot(slot)) return;
        if (SaveGame.Save(Game, slot))
        {
            // the panel redraws from here on with the card up to date: its SAVE button gives way to
            // the "SAVED" tick, and the row's day, clock, cash and pack are read back from the slot
            ActiveSlot = slot;
            SyncSlotMarkers();
            Game.ShowToast($"Shift written to slot {slot}", 2.2);
        }
        else
        {
            Game.ShowToast("The slot could not be written", 2.4);
        }
    }

    /// <summary>
    /// One cue from the mine: the mixer plays it, and the phone feels the heavy ones. Haptics ride on
    /// the sound cues because a cue already carries its gain, which is how near the camera the thing
    /// happened and how hard it was — so the simulation stays as far from the motor as it is from
    /// the audio device, and the two builds keep sharing the same simulation files verbatim.
    /// </summary>
    private void OnGameSound(SfxCue cue, double gain, double pitch)
    {
        Audio.Play(cue, gain, pitch);

        switch (cue)
        {
            // a boulder that has started to give way: a warning tick once it is close enough to
            // matter (its gain is 0.7 * proximity, so 0.3 is a boulder roughly twelve tiles from
            // the camera — inside the screen, where its fall can still catch the miner)
            case SfxCue.Rumble:
                if (gain >= 0.3) Haptics.Play(HapticCue.BoulderRumble, Strength(gain, 0.3, 0.7));
                break;

            // a boulder hitting the floor (0.85 * (0.3 + 0.7 * proximity): 0.26 at the far edge of
            // the screen, 0.85 under the miner's feet) — one heavy thud, harder the nearer it came
            // down. Anything past about sixteen tiles away is not felt at all.
            case SfxCue.BoulderLand:
                if (gain >= 0.42) Haptics.Play(HapticCue.BoulderLand, Strength(gain, 0.42, 0.85));
                break;

            // the bit ringing off something it cannot bite, the hard boulder: it always rings in the
            // miner's own hands (0.9 * (0.45 + 0.55 * proximity)), so it is always felt, and it is
            // the sharpest thing the motor does short of TNT
            case SfxCue.PickClang:
                Haptics.Play(HapticCue.PickClang, Strength(gain, 0.45, 0.9));
                break;

            // a fall ending. The gain carries the landing speed scaled to MaxFall (0.35..1.0) times
            // the camera's distance: hopping down one tile never lands hard enough to raise the sound
            // at all, a two-tile drop reads about 0.52 and a full-speed drop (six tiles or more) 0.91.
            // From about three tiles on the fall is felt, and the longer it was the harder the bump.
            case SfxCue.Land:
                if (gain >= 0.7) Haptics.Play(HapticCue.HardLanding, Strength(gain, 0.7, 0.9));
                break;

            // TNT (0.95 * (0.3 + 0.7 * proximity)): the hardest buzz the motor has for a blast close
            // by, a lighter one for a stick that went off some twelve tiles away, and nothing at all
            // for one on the far side of the mine
            case SfxCue.Explosion:
                if (gain >= 0.55) Haptics.Play(HapticCue.Explosion, Strength(gain, 0.55, 0.95));
                break;

            // a roof that has started to give way (0.85 * (0.35 + 0.65 * proximity)): the same gravel
            // tick a boulder lets out before it falls, for a ceiling close enough to come down on him
            case SfxCue.CaveCreak:
                if (gain >= 0.35) Haptics.Play(HapticCue.BoulderRumble, Strength(gain, 0.35, 0.85));
                break;

            // the roof letting go (0.95 * (0.3 + 0.7 * proximity)): the longest, heaviest buzz the motor
            // has that is not TNT, and only felt while the fall is near enough to matter
            case SfxCue.CaveIn:
                if (gain >= 0.45) Haptics.Play(HapticCue.CaveIn, Strength(gain, 0.45, 0.95));
                break;
        }
    }

    /// <summary>
    /// How hard a cue should be felt: 0..1 across the part of its gain range that matters, kept
    /// above a third so a cue that only just made the cut is a clear pulse instead of a motor that
    /// barely turns.
    /// </summary>
    private static double Strength(double gain, double faintest, double loudest)
        => 0.35 + 0.65 * Math.Clamp((gain - faintest) / (loudest - faintest), 0.0, 1.0);

    private void SoundToggle()
    {
        Audio.Enabled = !Audio.Enabled;
        SaveSoundSettings();
    }

    /// <summary>The pause card's vibration switch: a confirming tick says the motor is back on.</summary>
    private void HapticsToggle()
    {
        Haptics.Enabled = !Haptics.Enabled;
        SaveSoundSettings();
        if (Haptics.Enabled) Haptics.Play(HapticCue.Tick);
    }

    /// <summary>
    /// The pause card's handedness switch: mirrors the stick and the thumb buttons into the other
    /// corner, and lets go of the stick on the way (see <see cref="WorldView.LeftHanded"/>), so the
    /// layout never changes under a finger that is still holding it.
    /// </summary>
    private void LeftHandedToggle()
    {
        LeftHanded = !LeftHanded;
        View.LeftHanded = LeftHanded;
        ControlsSettings.Save(LeftHanded);
        Android.Util.Log.Info("GoldFever", $"controls: {(LeftHanded ? "left-handed" : "right-handed")}");
    }

    private void SaveSoundSettings()
    {
        try { SoundSettings.Save(Audio, Haptics); } catch (Exception) { }
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>
    /// Registers a touch target for the frame that is being drawn. Targets are kept in draw order
    /// instead of in a map, so the same action can sit in more than one place and the last one
    /// painted still wins where two overlap. While a panel is scrolled, only the part of a target
    /// that is actually on show takes taps.
    /// </summary>
    private void Register(string id, Rect rect)
    {
        if (!_hitsEnabled) return;

        if (_hitClip is Rect clip)
        {
            double x0 = Math.Max(rect.X, clip.X), y0 = Math.Max(rect.Y, clip.Y);
            double x1 = Math.Min(rect.Right, clip.Right), y1 = Math.Min(rect.Bottom, clip.Bottom);
            if (x1 <= x0 || y1 <= y0) return;                 // nothing of it is on show
            rect = new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        _hits.Add(new HitTarget(id, rect.X, rect.Y, rect.Right, rect.Bottom));
    }

    /// <summary>The topmost action registered under this point, if any (later registrations win).</summary>
    private string? ActionAt(double x, double y)
    {
        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            HitTarget r = _hits[i];
            if (!r.Contains(x, y)) continue;
            return r.Id;
        }
        return null;
    }

    /// <summary>Text in the game's own pixel font, centred on <paramref name="cx"/>.</summary>
    private static void GoldText(DrawingContext dc, string text, double cx, double baselineY, double scale,
        Brush? shadow = null)
    {
        double w = GameFont.Measure(text, scale);
        if (shadow != null) GameFont.Draw(dc, text, cx - w * 0.5 + 2, baselineY + 2, scale);
        GameFont.Draw(dc, text, cx - w * 0.5, baselineY, scale);
    }

    /// <summary>
    /// Ordinary text (the labels, prices and hints) in the system font. The HUD and the cards draw
    /// the same labels every frame and a FormattedText owns an Android paint and measures its
    /// string, so finished ones are kept by text, size and colour; the clock, the purse and a fading
    /// toast simply make a new entry, and the cache empties itself before it can grow without bound.
    /// </summary>
    private static FormattedText Plain(string text, double size, Brush brush)
    {
        int colour = brush is SolidColorBrush solid ? solid.Color.ToArgb() : Colors.White.ToArgb();
        (string Text, double Size, int Colour) key = (text, size, colour);
        if (TextCache.TryGetValue(key, out FormattedText? cached)) return cached;
        if (TextCache.Count >= TextCacheLimit) TextCache.Clear();
        FormattedText made = new(text, System.Globalization.CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight, UiFace, size, brush, 1.0);
        TextCache[key] = made;
        return made;
    }

    private const int TextCacheLimit = 512;
    private static readonly Dictionary<(string Text, double Size, int Colour), FormattedText> TextCache = new();

    private void Text(DrawingContext dc, string text, double x, double y, double size, Brush brush)
        => dc.DrawText(Plain(text, size, brush), new Point(x, y));

    /// <summary>The rounded card every menu and panel sits on.</summary>
    private void Card(DrawingContext dc, Rect rect, double radius = 18)
        => dc.DrawRoundedRectangle(Paint(16, 19, 24, 232), new Pen(Paint(255, 255, 255, 0x24), 1.2),
            rect, radius, radius);
}
