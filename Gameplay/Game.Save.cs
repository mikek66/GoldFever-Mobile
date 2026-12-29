namespace GoldFever.Gameplay;

public sealed partial class Game
{
    // ------------------------------------------------------------------ loading a save

    /// <summary>
    /// Finishes a load: the world, the miner and the progression have been restored, so only the
    /// things that belong to the moment (effects, the open build wheel, camera, fade, toasts) are
    /// cleared and the game is put back on the playing screen at the saved spot.
    /// </summary>
    public void FinishLoad()
    {
        _waterTimer = 0;
        _drownTick = 0;
        _fullMsgCooldown = 0;
        _ladderDropTimer = 0;
        _wiggle.Clear();

        Particles.Clear();
        Floaters.Clear();
        Explosions.Clear();

        BuildWheelOpen = false;
        _wheelNavPrev = false;
        _wheelPointerMoved = false;
        _wheelSlotCount = 1;

        Interact = InteractKind.None;
        Fade = 0;
        FadeTarget = 0;
        _pendingTeleport = false;
        Shake = 0;
        HurtFlash = 0;
        Toast = "";
        ToastTimer = 0;

        UpdateExploration();
        SnapCamera();
        SetScreen(ScreenState.Playing);
    }
}
