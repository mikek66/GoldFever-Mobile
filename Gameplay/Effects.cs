using System.Windows.Media;
using GoldFever.Core;
using GoldFever.World;

namespace GoldFever.Gameplay;

public sealed class DroppedItem
{
    public required ItemKind Kind { get; init; }
    public required int Variant { get; init; }
    public double X, Y;
    public double VY;
    public double Age;
    public bool Settled;
    public double RestY;
    public bool Taken;
}

public sealed class PlacedTnt
{
    public int CellX, CellY;
    public double Fuse;
    public double Age;
    public double X => (CellX + 0.5) * C.TS;
    public double Y => (CellY + 1) * C.TS; // rests on the bottom of its cell
}

public sealed class PlacedPump
{
    public int CellX, CellY;
    public double Age;
    public double DrainTimer;
    public double X => (CellX + 0.5) * C.TS;
    public double Y => (CellY + 1) * C.TS;
}

/// <summary>
/// A player-placed elevator shaft and its lift car. The shaft is a column carved from the placement
/// row down; the car travels between <see cref="TopRow"/> and <see cref="BottomRow"/> and its floor
/// is the platform the miner stands on (at <see cref="CarY"/> in world pixels). The shaft is
/// <see cref="C.ElevatorShaftCols"/> tiles wide, so the caged car rides inside it instead of
/// overlapping the rock beside it.
/// </summary>
public sealed class PlacedElevator
{
    public int Col;          // centre tile column of the shaft
    public int TopRow;       // row of the car at the top of the shaft (the placement level)
    public int BottomRow;    // lowest row the car can reach
    public double CarY;      // top of the car platform in world pixels
    public double Speed;     // signed ride speed in px/s, positive = down
    public double CallY;     // level the car is being called to
    public bool HasCall;
    public bool Riding;      // the miner is standing on the car
    public double Age;
    public double MoveTime;

    public double X => (Col + 0.5) * C.TS;
    public double TopY => TopRow * C.TS;
    public double BottomY => BottomRow * C.TS;
    public int CarRow => (int)Math.Round(CarY / C.TS);

    // ---- the shaft the car rides in: ElevatorShaftCols columns centred on Col ----
    public int LeftCol => Col - C.ElevatorShaftCols / 2;
    public int RightCol => LeftCol + C.ElevatorShaftCols - 1;
    public double LeftX => LeftCol * C.TS;
    public double RightX => (RightCol + 1) * C.TS;
    public double Width => C.ElevatorShaftCols * C.TS;
    /// <summary>Top of the open shaft mouth in world pixels — the height the car rises into.</summary>
    public double HeadY => (TopRow - C.ElevatorHeadroomTiles) * C.TS;
    /// <summary>True when <paramref name="col"/> is one of the shaft columns the car spans.</summary>
    public bool Spans(int col) => col >= LeftCol && col <= RightCol;
}

public sealed class ExplosionFx
{
    public double X, Y;          // centre in world pixels
    public double Age;
    public double Radius;        // tiles
    public const double Duration = 0.75;
}

public struct Particle
{
    public double X, Y, VX, VY, Life, MaxLife, Size;
    public byte R, G, B;
    public byte Kind; // 0 = square debris, 1 = spark (fades), 2 = smoke puff, 3 = glow dot
}

public sealed class FloatText
{
    public required string Text { get; init; }
    public double X, Y;
    public double Life;
    public Color Color;
}

public sealed class FallingBoulder
{
    public double X, Y;   // bottom centre in world pixels
    public double VY;
    public TileType Type;
    public byte Variant;
    public double Angle;
}
