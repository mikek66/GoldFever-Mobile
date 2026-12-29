using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.Input;
using GoldFever.World;

namespace GoldFever.Gameplay;

/// <summary>
/// Player-placed elevator shafts. Each placed shaft is a column <see cref="C.ElevatorShaftCols"/>
/// tiles wide carved 50 tiles down with a lift car that spans the shaft and starts at the miner's
/// level. Up/Down give the car a ride, Left/Right stop it wherever it is, and a miner who walks up
/// to the shaft calls the car to his own level.
/// </summary>
public sealed partial class Game
{
    /// <summary>True when the miner is standing on one of the placed lift cars.</summary>
    private bool IsOnElevator(Miner m)
    {
        int col = (int)Math.Floor(m.X / C.TS);
        foreach (PlacedElevator e in Elevators)
            if (e.Spans(col) && m.OnGround && Math.Abs(m.Bottom - e.CarY) < 1.8) return true;
        return false;
    }

    /// <summary>
    /// Lift cars are one-way moving platforms: a miner falling onto the car (or standing where the
    /// called car arrives) is caught at the car's floor. Returns the car under the miner's feet.
    /// </summary>
    private bool ElevatorPlatform(Miner m, double prevBottom, out PlacedElevator? lift)
    {
        lift = null;
        int col = (int)Math.Floor(m.X / C.TS);
        foreach (PlacedElevator e in Elevators)
        {
            if (!e.Spans(col)) continue;
            if (prevBottom > e.CarY + 1.0 || m.Bottom < e.CarY) continue;
            lift = e;
            return true;
        }
        return false;
    }

    private void UpdateElevators(double dt, InputState input)
    {
        Miner m = Miner;
        int minerCol = (int)Math.Floor(m.X / C.TS);
        int feetRow = FeetRow;

        foreach (PlacedElevator e in Elevators)
        {
            e.Age += dt;

            bool riding = m.OnGround && e.Spans(minerCol) && Math.Abs(m.Bottom - e.CarY) < 1.8;
            e.Riding = riding;

            if (riding)
            {
                // on the car: Up/Down give it a ride (the heading latches), Left/Right stop it where it is
                bool wasMoving = Math.Abs(e.Speed) > 0.01;
                e.HasCall = false;
                if (Math.Abs(input.MoveX) > 0.35) e.Speed = 0;
                else if (input.MoveY < -0.35) e.Speed = -C.ElevatorSpeed;
                else if (input.MoveY > 0.35) e.Speed = C.ElevatorSpeed;
                if (!wasMoving && Math.Abs(e.Speed) > 0.01) PlaySound(SfxCue.ElevatorDing, 0.45 * (0.5 + 0.5 * GainAt(e.X, e.CarY)), 2);
            }
            else
            {
                // nobody on the car: it stands still unless a miner near the shaft calls it to his level
                e.Speed = 0;
                bool near = Math.Abs(m.X - e.X) <= e.Width * 0.5 + C.TS * 1.2;
                if (near && m.OnGround && feetRow >= e.TopRow && feetRow <= e.BottomRow)
                {
                    e.HasCall = true;
                    e.CallY = Math.Clamp(feetRow, e.TopRow, e.BottomRow) * C.TS;
                }
            }

            double prevY = e.CarY;
            double move = e.Speed * dt;
            if (e.HasCall)
            {
                double delta = e.CallY - e.CarY;
                double step = C.ElevatorCallSpeed * dt;
                move = Math.Abs(delta) <= step ? delta : Math.Sign(delta) * step;
                if (Math.Abs(delta) <= step) e.HasCall = false;
            }
            e.CarY += move;

            // the car never leaves its shaft
            if (e.CarY < e.TopY) { e.CarY = e.TopY; if (e.Speed < 0) e.Speed = 0; }
            else if (e.CarY > e.BottomY) { e.CarY = e.BottomY; if (e.Speed > 0) e.Speed = 0; }

            double moved = e.CarY - prevY;
            if (Math.Abs(moved) > 0.0001)
            {
                e.MoveTime += dt;
                if (riding)
                {
                    // carry the miner with the car: the camera stays on him while the mine scrolls past
                    m.Y += moved;
                    m.VY = 0;
                    m.OnGround = true;
                }
            }
        }
    }
}
