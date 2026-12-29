namespace GoldFever.Audio;

/// <summary>
/// Every sound the game can make. The game ships no audio files: each cue is a recipe in
/// <see cref="SoundBank"/> that is synthesized into a waveform once at start-up.
/// </summary>
public enum SfxCue
{
    /// <summary>A themed button was pressed.</summary>
    UiClick,

    /// <summary>The pickaxe is on its way down (the whoosh at the start of a swing).</summary>
    PickSwing,

    /// <summary>The pickaxe bit into rock.</summary>
    PickHit,

    /// <summary>The pickaxe rang off a boulder that is too hard for it.</summary>
    PickClang,

    /// <summary>A cell broke apart.</summary>
    RockBreak,

    /// <summary>Loot was picked up.</summary>
    Pickup,

    /// <summary>Cash changed hands at the trading post.</summary>
    Coin,

    /// <summary>A gear upgrade or a supply was bought.</summary>
    Purchase,

    /// <summary>The miner jumped / hopped off a ladder / hopped out of water.</summary>
    Jump,

    /// <summary>The miner landed after a fall.</summary>
    Land,

    /// <summary>He broke the surface of a pool.</summary>
    Splash,

    /// <summary>A TNT fuse was lit.</summary>
    Fuse,

    /// <summary>TNT went off.</summary>
    Explosion,

    /// <summary>A boulder started to give way.</summary>
    Rumble,

    /// <summary>A boulder hit the floor.</summary>
    BoulderLand,

    /// <summary>The miner took damage.</summary>
    Hurt,

    /// <summary>The miner did not make it out of the mine.</summary>
    Death,

    /// <summary>A ladder, support or plank was placed.</summary>
    PlaceWood,

    /// <summary>A pump or an elevator shaft was placed.</summary>
    PlaceMetal,

    /// <summary>The lift car started a ride.</summary>
    ElevatorDing,

    /// <summary>A bread roll was eaten.</summary>
    Eat,

    /// <summary>The pack is full, so loot has to stay on the floor.</summary>
    BackpackFull,

    /// <summary>The hand pump drained water.</summary>
    Pump,

    /// <summary>A new ore was found, or an epic treasure was recovered.</summary>
    Discovery,

    /// <summary>The day ended / a new day began.</summary>
    Sleep,
}
