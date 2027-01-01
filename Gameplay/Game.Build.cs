using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.Input;
using GoldFever.World;

namespace GoldFever.Gameplay;

/// <summary>
/// Hold-to-open build wheel: shows every placeable item the miner is carrying plus the consumables in
/// his pack (bread rolls, +40 energy each, and lamp oil, which tops the lantern up) and a Cancel
/// slot. Selection follows the pointer once it has slid onto the wheel, otherwise the stick / A-D
/// keys cycle through the slots. Releasing the button places the highlighted item — or uses the
/// consumable. The wheel opens on the Cancel slot, so a plain click (press and release without
/// picking a slot) does nothing.
/// </summary>
public sealed partial class Game
{
    public static readonly ItemKind[] PlaceableOrder =
    {
        ItemKind.Ladder, ItemKind.Timber, ItemKind.Bridge, ItemKind.ElevatorShaft, ItemKind.TNT, ItemKind.Pump,
        ItemKind.Oil, ItemKind.Bread,
    };

    public const double WheelSlotSize = 46;
    public const double WheelSlotGap = 8;
    public const double WheelRise = 66;

    /// <summary>World pixels the pointer must travel after the wheel opens before hovering picks a slot.</summary>
    private const double WheelPointerDeadZone = 6;

    private readonly List<ItemKind> _wheelItems = new();
    private bool _wheelNavPrev;
    private int _wheelSlotCount = 1;
    private double _wheelOpenPointerX, _wheelOpenPointerY;
    private bool _wheelPointerMoved;

    public bool BuildWheelOpen { get; private set; }
    public int BuildWheelIndex { get; private set; }

    /// <summary>Items currently shown on the wheel (owned placeables and consumables, in a fixed order).</summary>
    public IReadOnlyList<ItemKind> WheelItems
    {
        get
        {
            _wheelItems.Clear();
            foreach (ItemKind k in PlaceableOrder)
                if (Pack.Count(k) > 0) _wheelItems.Add(k);
            return _wheelItems;
        }
    }

    public int WheelSlotCount => WheelItems.Count + 1; // + Cancel

    /// <summary>Centre of a wheel slot in world pixels.</summary>
    public (double cx, double cy) WheelSlotCenter(int index, int slotCount)
    {
        double total = slotCount * WheelSlotSize + (slotCount - 1) * WheelSlotGap;
        double x0 = Miner.X - total * 0.5 + WheelSlotSize * 0.5;
        double y = Miner.Top - WheelRise;
        return (x0 + index * (WheelSlotSize + WheelSlotGap), y);
    }

    public bool WheelSlotAt(double worldX, double worldY, out int index)
    {
        int count = WheelSlotCount;
        double half = WheelSlotSize * 0.5 + WheelSlotGap * 0.5;
        for (int i = 0; i < count; i++)
        {
            (double cx, double cy) = WheelSlotCenter(i, count);
            if (Math.Abs(worldX - cx) <= half && Math.Abs(worldY - cy) <= half)
            {
                index = i;
                return true;
            }
        }
        index = -1;
        return false;
    }

    /// <summary>
    /// Name of the highlight, used by the renderer for the caption. A bread roll is not placed but
    /// eaten and a bottle of oil is poured into the lantern, so those slots say what releasing does
    /// rather than leaving the player to guess.
    /// </summary>
    public string WheelCaption
    {
        get
        {
            IReadOnlyList<ItemKind> items = WheelItems;
            if (BuildWheelIndex < 0 || BuildWheelIndex >= items.Count) return "Cancel";
            ItemInfo info = Items.Get(items[BuildWheelIndex]);
            int n = Pack.Count(info.Kind);
            string name = info.Kind switch
            {
                ItemKind.Bread => $"Eat the {info.Name.ToLowerInvariant()}",
                ItemKind.Oil => $"Pour the {info.Name.ToLowerInvariant()}",
                _ => info.Name,
            };
            return n > 1 ? $"{name}  x{n}" : name;
        }
    }

    private void UpdateBuildWheel(InputState input)
    {
        IReadOnlyList<ItemKind> items = WheelItems;
        int slotCount = items.Count + 1; // trailing Cancel slot
        _wheelSlotCount = slotCount;

        if (input.PlaceHeld)
        {
            if (!BuildWheelOpen)
            {
                BuildWheelOpen = true;
                // start on the trailing Cancel slot: a quick press-and-release that never picks a
                // slot does nothing instead of dropping whatever happens to be first on the wheel
                BuildWheelIndex = items.Count;
                _wheelNavPrev = false;
                _wheelOpenPointerX = input.PointerX;
                _wheelOpenPointerY = input.PointerY;
                _wheelPointerMoved = false;
            }
            if (BuildWheelIndex >= slotCount) BuildWheelIndex = slotCount - 1;

            if (input.HasPointer)
            {
                if (!_wheelPointerMoved)
                {
                    // hovering only counts once the pointer has slid off the spot the button went
                    // down on, so a stationary click that lands where a slot appears is ignored
                    double mx = input.PointerX - _wheelOpenPointerX;
                    double my = input.PointerY - _wheelOpenPointerY;
                    _wheelPointerMoved = mx * mx + my * my > WheelPointerDeadZone * WheelPointerDeadZone;
                }
                if (_wheelPointerMoved && WheelSlotAt(input.PointerX, input.PointerY, out int hovered))
                {
                    BuildWheelIndex = hovered;
                    _wheelNavPrev = false;
                    return;
                }
            }

            bool right = input.MoveX > 0.6;
            bool left = input.MoveX < -0.6;
            if (!_wheelNavPrev)
            {
                if (right) BuildWheelIndex = (BuildWheelIndex + 1) % slotCount;
                else if (left) BuildWheelIndex = (BuildWheelIndex - 1 + slotCount) % slotCount;
            }
            _wheelNavPrev = right || left;
            return;
        }

        if (!BuildWheelOpen) return;
        BuildWheelOpen = false;
        _wheelNavPrev = false;
        _wheelPointerMoved = false;
        if (BuildWheelIndex < 0 || BuildWheelIndex >= items.Count) return; // Cancel slot (also the default)
        TryPlaceItem(items[BuildWheelIndex]);
    }

    private void UpdatePumps(double dt)
    {
        for (int i = 0; i < Pumps.Count; i++)
        {
            PlacedPump p = Pumps[i];
            p.Age += dt;
            p.DrainTimer -= dt;
            if (p.DrainTimer <= 0)
            {
                p.DrainTimer = 0.5;
                int drained = DrainWaterAround(p.CellX, p.CellY);
                if (drained > 0) PlaySound(SfxCue.Pump, 0.45 * (0.4 + 0.6 * GainAt(p.X, p.Y)), Scatter(1.0));
            }
        }
    }
}
