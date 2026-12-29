namespace GoldFever.Input;

public struct InputState
{
    public double MoveX, MoveY;   // -1..1, y is positive = down
    public double AimX, AimY;     // aim vector for digging (zero = use facing / move keys)
    public bool JumpPressed, JumpHeld;
    public bool DigHeld;
    public bool InteractPressed;
    public bool EatPressed;
    public bool TntPressed;
    public bool TimberPressed;
    public bool LadderPressed;
    public bool PausePressed;
    public bool PlaceHeld;        // build wheel held open
    public bool HasPointer;       // pointer position below is fresh and usable
    public double PointerX, PointerY; // pointer position in world pixels
}
