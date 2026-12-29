using GoldFever.Core;

namespace GoldFever.Gameplay;

/// <summary>Player state. Movement/collision is resolved by <see cref="Game"/> against the world grid.</summary>
public sealed class Miner
{
    public double X, Y;            // feet centre (world pixels)
    public double VX, VY;
    public bool OnGround;
    public bool OnLadder;
    public bool Climbing;          // climbed on a ladder last frame: releasing the key keeps his grip
    public bool InWater;
    public bool Submerged;         // head under water: his air starts running out
    public bool Crawling;
    public int Facing = 1;

    // digging
    public double SwingTime;       // counts down while a swing is playing
    public double SwingCooldown;   // time until the next swing may start
    public bool SwingHitDone;
    public int TargetX, TargetY;
    public int DigDirX = 1, DigDirY;

    // animation
    public double AnimTime;
    public double LandTimer;
    public double HurtFlash;

    public double Left => X - C.MinerHalfW;
    public double Right => X + C.MinerHalfW;
    /// <summary>Collider height: standing height, or the low crawl height under a 1-tile ceiling.</summary>
    public double Height => Crawling ? C.MinerCrawlHeight : C.MinerHeight;
    public double Top => Y - Height;
    public double Bottom => Y;
    public double CenterY => Y - Height * 0.5;
    public bool Swinging => SwingTime > 0;

    public void PlaceAt(double x, double feetY)
    {
        X = x;
        Y = feetY;
        VX = 0;
        VY = 0;
        OnGround = false;
        OnLadder = false;
        Climbing = false;
        Crawling = false;
        SwingTime = 0;
        SwingCooldown = 0;
        SwingHitDone = true;
        LandTimer = 0;
    }
}
