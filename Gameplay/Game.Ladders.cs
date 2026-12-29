using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.World;

namespace GoldFever.Gameplay;

public sealed partial class Game
{
    // ------------------------------------------------------------------ ladders

    private double _ladderDropTimer;

    /// <summary>
    /// Ladders have to rest on something. When the cell under a rung is open (the floor was dug out,
    /// or a blast took it) the whole column slides down a cell at a time until the lowest rung lands
    /// on solid ground — or on the ladder below it. Rungs are handled bottom row first, so a column
    /// that loses its footing drops as one piece instead of stretching apart.
    /// </summary>
    private void UpdateLadders(double dt)
    {
        if (_ladderDropTimer > 0) { _ladderDropTimer -= dt; return; }
        if (World.LadderCells.Count == 0) return;

        _scratch.Clear();
        _scratch.AddRange(World.LadderCells);
        _scratch.Sort((a, b) => b.CompareTo(a)); // bottom rows first: the lowest rung leads the slide

        bool moved = false, landed = false;
        foreach (int key in _scratch)
        {
            int x = key % MineWorld.W;
            int y = key / MineWorld.W;
            if (World.TypeAt(x, y) != TileType.Ladder) continue;                 // already dropped with the rung below
            if (World.BlocksFall(x, y + 1) || World.IsLadder(x, y + 1)) continue;
            World.SetCell(x, y, TileType.Air, 0);
            World.SetCell(x, y + 1, TileType.Ladder, 0);
            moved = true;
            if (World.BlocksFall(x, y + 2))
            {
                landed = true;
                SpawnDust((x + 0.5) * C.TS, (y + 2) * C.TS, 4);
            }
        }
        _ladderDropTimer = moved ? C.LadderDropInterval : 0;
        if (landed)
        {
            Shake = Math.Max(Shake, 0.06);
            PlaySound(SfxCue.PlaceWood, 0.35, -3);
        }
    }
}
