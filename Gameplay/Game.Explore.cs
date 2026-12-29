using GoldFever.Core;

namespace GoldFever.Gameplay;

public sealed partial class Game
{
    // ------------------------------------------------------------------ exploration

    /// <summary>Radius in tiles that the lantern charts around the miner for the minimap.</summary>
    public double MapRadius => LightRadius + 1.0;

    /// <summary>Charts every tile inside the lantern circle around the miner (fog of war).</summary>
    private void UpdateExploration()
    {
        if (World == null) return;
        World.Reveal(Miner.X / C.TS, Miner.CenterY / C.TS, MapRadius);
    }
}
