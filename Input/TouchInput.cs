using System.Windows;
using GoldFever.Core;

namespace GoldFever.Input;

/// <summary>
/// Collects the phone's touch controls into one <see cref="InputState"/> — the job the desktop's
/// <c>GameInput</c> does for the keyboard, the mouse and the gamepad.
///
/// The control scheme is deliberately the same one the desktop already supports with a d-pad: the
/// left thumbstick drives movement, and the pickaxe aims where the stick points while DIG is held
/// (push up to mine the ceiling, down to mine the floor, sideways to mine the wall, nothing to mine
/// the cell the miner faces). The action buttons raise the same one-shot triggers the keyboard does,
/// and holding USE opens the same hold-to-place wheel, cycled with the stick — the roll on that wheel
/// is the phone's only way to eat.
/// </summary>
public sealed class TouchInput
{
    // virtual (on-screen) joystick, fed by the view
    public bool VJoyActive;
    public double VJoyX, VJoyY;
    public bool VDigHeld;
    public bool VJumpHeld;
    public bool VBuildHeld;

    // one-shot triggers from the on-screen buttons (eating is the item wheel's bread slot, so there
    // is no eat trigger here: InputState.EatPressed stays false on the phone)
    private bool _tJump, _tInteract, _tPause;

    // previous frame state for edge detection
    private bool _pJump, _pInteract, _pPause;

    public void TriggerJump() => _tJump = true;
    public void TriggerInteract() => _tInteract = true;
    public void TriggerPause() => _tPause = true;

    /// <summary>Drops every held control (the game was paused, the screen changed, a menu opened).</summary>
    public void Reset()
    {
        VJoyActive = false;
        VJoyX = VJoyY = 0;
        VDigHeld = VJumpHeld = VBuildHeld = false;
        _tJump = _tInteract = _tPause = false;
        _pJump = _pInteract = _pPause = false;
    }

    public InputState Sample(double minerX, double minerCenterY, Func<Point, (double x, double y)> screenToWorld)
    {
        InputState s = default;

        bool jumpHeld = VJumpHeld;
        bool jumpPressed = jumpHeld || _tJump;
        bool interact = _tInteract;
        bool pause = _tPause;

        s.PlaceHeld = VBuildHeld;
        s.HasPointer = false;                  // no pointer on a phone: the wheel is cycled with the stick
        s.PointerX = minerX;
        s.PointerY = minerCenterY;

        s.MoveX = C.Clamp(VJoyX, -1, 1);
        s.MoveY = C.Clamp(VJoyY, -1, 1);
        s.AimX = 0;                            // aim follows MoveX / MoveY, like keyboard-only play
        s.AimY = 0;
        s.JumpHeld = jumpHeld;
        s.JumpPressed = jumpPressed && !_pJump;
        s.DigHeld = VDigHeld;
        s.InteractPressed = interact && !_pInteract;
        s.EatPressed = false;                  // a bread roll is a slot on the item wheel
        s.TntPressed = false;
        s.TimberPressed = false;
        s.LadderPressed = false;
        s.PausePressed = pause && !_pPause;

        _pJump = jumpPressed;
        _pInteract = interact;
        _pPause = pause;
        _tJump = _tInteract = _tPause = false;
        return s;
    }
}
