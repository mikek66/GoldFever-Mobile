using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using GoldFever.World;

namespace GoldFever.Gameplay;

/// <summary>
/// Three named save slots. A slot is a gzip-compressed binary snapshot of the whole shift: the mine
/// grid with its damage and water, the charted map, the miner's position, the day cycle, the pack,
/// the gear and every placeable that is in the world. A small JSON sidecar holds the summary the
/// menu shows (day, cash, depth, saved at), so the slots can be listed without loading the mine.
/// </summary>
public static class SaveGame
{
    /// <summary>Save slots offered on the title screen and in the pause menu.</summary>
    public const int SlotCount = 3;

    private const int Magic = 0x47465356;   // "GFSV"
    /// <summary>Save layout version: 2 dropped the store's mine elevator (its platform row and flag).</summary>
    private const int Version = 2;
    /// <summary>The oldest layout still read: a version 1 save is loaded with the dropped fields skipped.</summary>
    private const int FirstVersion = 1;

    private static string DefaultDirectory()
    {
        // on Android the slots live in the app's private storage; the desktop fallback is kept so
        // the same file still runs on Windows for testing
        string root = string.IsNullOrEmpty(AppStorage.Root)
            ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
            : AppStorage.Root;
        if (string.IsNullOrEmpty(root)) root = AppContext.BaseDirectory;
        return Path.Combine(root, "GoldFever", "saves");
    }

    /// <summary>
    /// Where the slots are kept: <c>%APPDATA%\GoldFever\saves</c> (or the program folder when no
    /// application data folder exists). Writable so the self-test can point it at a temp folder.
    /// </summary>
    public static string SaveDirectory { get; set; } = DefaultDirectory();

    /// <summary>Why the last <see cref="Save"/> or <see cref="Load"/> failed, for the UI to show.</summary>
    public static string LastError { get; private set; } = "";

    public static bool ValidSlot(int slot) => slot >= 1 && slot <= SlotCount;

    public static string SlotPath(int slot) => Path.Combine(SaveDirectory, $"slot{slot}.gfsave");
    private static string MetaPath(int slot) => Path.Combine(SaveDirectory, $"slot{slot}.json");

    /// <summary>True when a slot holds a save file.</summary>
    public static bool HasSave(int slot) => ValidSlot(slot) && File.Exists(SlotPath(slot));

    // ------------------------------------------------------------------ last used slot

    private static string LastSlotPath => Path.Combine(SaveDirectory, "lastslot.txt");

    /// <summary>
    /// The slot that was written or loaded most recently, or 0 when no slot has been used yet. It is
    /// kept beside the slots themselves, so the slot panel can favour the shift the player is
    /// carrying on with even in the first session after a restart.
    /// </summary>
    public static int LastUsedSlot
    {
        get
        {
            try
            {
                string path = LastSlotPath;
                if (!File.Exists(path)) return 0;
                return int.TryParse(File.ReadAllText(path).Trim(), out int slot) && ValidSlot(slot) ? slot : 0;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return 0;
            }
        }
    }

    /// <summary>Records <paramref name="slot"/> as the one played last; the slot panel points at it.</summary>
    private static void RememberSlot(int slot)
    {
        try
        {
            if (!ValidSlot(slot)) return;
            Directory.CreateDirectory(SaveDirectory);
            File.WriteAllText(LastSlotPath, slot.ToString());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The marker only hints at where to save next; a save that worked is still a save.
        }
    }

    // ------------------------------------------------------------------ slot summaries

    /// <summary>The part of a save the slot cards show without reading the whole mine.</summary>
    public sealed class SaveSlotInfo
    {
        public int Slot { get; set; }
        public DateTime SavedUtc { get; set; }
        public int Day { get; set; }
        public string Clock { get; set; } = "";
        public int Cash { get; set; }
        public int DepthFeet { get; set; }
        public int DeepestDepthFeet { get; set; }
        public int PackUsed { get; set; }
        public int PackCapacity { get; set; }
        public string Gear { get; set; } = "";
    }

    /// <summary>Reads a slot's summary, or null when the slot is empty (or its summary is unreadable).</summary>
    public static SaveSlotInfo? ReadInfo(int slot)
    {
        if (!HasSave(slot)) return null;
        try
        {
            string path = MetaPath(slot);
            if (!File.Exists(path)) return null;
            SaveSlotInfo? info = JsonSerializer.Deserialize<SaveSlotInfo>(File.ReadAllText(path));
            if (info != null) info.Slot = slot;
            return info;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            LastError = ex.Message;
            return null;
        }
    }

    // ------------------------------------------------------------------ save

    /// <summary>Writes the current shift into <paramref name="slot"/>; an existing save is replaced.</summary>
    public static bool Save(Game game, int slot)
    {
        LastError = "";
        if (!ValidSlot(slot) || game.World == null)
        {
            LastError = "Invalid save slot";
            return false;
        }

        try
        {
            Directory.CreateDirectory(SaveDirectory);
            string path = SlotPath(slot);
            string temp = path + ".tmp";
            using (FileStream fs = new(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (GZipStream gz = new(fs, CompressionLevel.Optimal))
            using (BinaryWriter w = new(gz, Encoding.UTF8))
                Write(w, game);
            File.Move(temp, path, overwrite: true);
            File.WriteAllText(MetaPath(slot), JsonSerializer.Serialize(Describe(game, slot)));
            RememberSlot(slot);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            LastError = ex.Message;
            return false;
        }
    }

    private static SaveSlotInfo Describe(Game game, int slot) => new()
    {
        Slot = slot,
        SavedUtc = DateTime.UtcNow,
        Day = game.Day,
        Clock = game.ClockText,
        Cash = game.Cash,
        DepthFeet = game.DepthFeet,
        DeepestDepthFeet = game.DeepestDepthFeet,
        PackUsed = game.Pack.UsedSlots,
        PackCapacity = game.Pack.Capacity,
        Gear = $"{Gear.PickName[game.PickTier]} · {Gear.LightName[game.LightTier]} · {Gear.ShelterName[game.ShelterTier]}",
    };

    /// <summary>
    /// A signature of the parts of a shift that only change when the player does something, or when
    /// the mine itself does: the mine as it has been dug out (including soft boulders that have
    /// dropped since), the day, the cash, the gear and health, the deepest dig, the pack, the charted
    /// finds and the placeables standing in the world. Everything that drifts on its own is left out
    /// on purpose — the clock, the miner's position, energy, lamp oil and breath, the charted map,
    /// the height of a pool of water, and the timers and positions of lit TNT, running pumps, moving
    /// elevator cars and loose drops — so the slot panel can tell a shift that has moved on from one
    /// that has simply been standing still.
    /// </summary>
    public static ulong ProgressSignature(Game game)
    {
        ulong h = 14695981039346656037UL;   // FNV-1a, 64 bit

        void Mix(long v)
        {
            for (int i = 0; i < 8; i++)
            {
                h ^= (byte)(v >> (i * 8));
                h *= 1099511628211UL;
            }
        }

        void MixReal(double v) => Mix(BitConverter.DoubleToInt64Bits(v));

        MineWorld world = game.World;
        Mix(world.Seed);
        for (int y = 0; y < MineWorld.H; y++)
        {
            for (int x = 0; x < MineWorld.W; x++)
            {
                Cell cell = world.Cells[x, y];
                // open air counts the same whether a pool is standing in it or has drained away:
                // settling water is not progress, and SetWater flips the type as the mass moves
                Mix((byte)(cell.Type == TileType.Water ? TileType.Air : cell.Type));
                Mix(cell.Variant);
                Mix(cell.Ore);
                MixReal(cell.Damage);
            }
        }
        Mix(world.DeepestRowReached);

        Mix(game.Day);
        Mix(game.Cash);
        Mix(game.TotalEarned);
        Mix(game.DeepestDepthFeet);
        MixReal(game.Health);
        Mix(game.PickTier);
        Mix(game.PackTier);
        Mix(game.LightTier);
        Mix(game.HealthTier);
        Mix(game.ShelterTier);
        Mix(game.HasPump ? 1 : 0);

        Mix(game.Pack.Capacity);
        foreach (KeyValuePair<ItemKind, int> stack in game.Pack.Stacks)
        {
            Mix((int)stack.Key);
            Mix(stack.Value);
        }

        foreach (ItemKind kind in Enum.GetValues<ItemKind>())
            if (game.Discovered.Contains(kind)) Mix((int)kind);

        Mix(game.Tnts.Count);
        foreach (PlacedTnt tnt in game.Tnts)
        {
            Mix(tnt.CellX);
            Mix(tnt.CellY);
        }

        Mix(game.Pumps.Count);
        foreach (PlacedPump pump in game.Pumps)
        {
            Mix(pump.CellX);
            Mix(pump.CellY);
        }

        Mix(game.Elevators.Count);
        foreach (PlacedElevator lift in game.Elevators)
        {
            Mix(lift.Col);
            Mix(lift.TopRow);
            Mix(lift.BottomRow);
        }

        Mix(game.Drops.Count);
        foreach (DroppedItem drop in game.Drops)
        {
            Mix((int)drop.Kind);
            Mix(drop.Variant);
        }

        return h;
    }

    private static void Write(BinaryWriter w, Game game)
    {
        MineWorld world = game.World;

        w.Write(Magic);
        w.Write(Version);
        w.Write(world.Seed);
        w.Write(MineWorld.W);
        w.Write(MineWorld.H);
        for (int y = 0; y < MineWorld.H; y++)
        {
            for (int x = 0; x < MineWorld.W; x++)
            {
                Cell cell = world.Cells[x, y];
                w.Write((byte)cell.Type);
                w.Write(cell.Variant);
                w.Write(cell.Ore);
                w.Write(cell.Damage);
                w.Write(cell.Water);
            }
        }

        // fog of war, one bit per tile
        for (int y = 0; y < MineWorld.H; y++)
        {
            int bit = 0;
            byte packed = 0;
            for (int x = 0; x < MineWorld.W; x++)
            {
                if (world.Explored[x, y]) packed |= (byte)(1 << bit);
                if (++bit == 8) { w.Write(packed); packed = 0; bit = 0; }
            }
            if (bit != 0) w.Write(packed);
        }

        w.Write(world.DeepestRowReached);

        w.Write(game.Day);
        w.Write(game.ClockMinutes);
        w.Write(game.Cash);
        w.Write(game.Energy);
        w.Write(game.Health);
        w.Write(game.Fuel);
        w.Write(game.Breath);
        w.Write(game.PickTier);
        w.Write(game.PackTier);
        w.Write(game.LightTier);
        w.Write(game.HealthTier);
        w.Write(game.ShelterTier);
        w.Write(game.HasPump);
        w.Write(game.TotalEarned);
        w.Write(game.DeepestDepthFeet);

        // the pack: capacity plus every stack
        w.Write(game.Pack.Capacity);
        List<KeyValuePair<ItemKind, int>> stacks = game.Pack.Stacks.ToList();
        w.Write(stacks.Count);
        foreach (KeyValuePair<ItemKind, int> kv in stacks)
        {
            w.Write((byte)kv.Key);
            w.Write(kv.Value);
        }

        w.Write(game.Discovered.Count);
        foreach (ItemKind kind in game.Discovered) w.Write((byte)kind);

        // the miner himself
        w.Write(game.Miner.X);
        w.Write(game.Miner.Y);
        w.Write(game.Miner.Facing);

        // loose loot on the floor
        w.Write(game.Drops.Count);
        foreach (DroppedItem d in game.Drops)
        {
            w.Write((byte)d.Kind);
            w.Write(d.Variant);
            w.Write(d.X);
            w.Write(d.Y);
            w.Write(d.VY);
            w.Write(d.Age);
            w.Write(d.Settled);
            w.Write(d.RestY);
        }

        w.Write(game.Tnts.Count);
        foreach (PlacedTnt t in game.Tnts)
        {
            w.Write(t.CellX);
            w.Write(t.CellY);
            w.Write(t.Fuse);
            w.Write(t.Age);
        }

        w.Write(game.Pumps.Count);
        foreach (PlacedPump p in game.Pumps)
        {
            w.Write(p.CellX);
            w.Write(p.CellY);
            w.Write(p.Age);
            w.Write(p.DrainTimer);
        }

        w.Write(game.Elevators.Count);
        foreach (PlacedElevator e in game.Elevators)
        {
            w.Write(e.Col);
            w.Write(e.TopRow);
            w.Write(e.BottomRow);
            w.Write(e.CarY);
            w.Write(e.Speed);
            w.Write(e.CallY);
            w.Write(e.HasCall);
            w.Write(e.Age);
            w.Write(e.MoveTime);
        }

        w.Write(game.Boulders.Count);
        foreach (FallingBoulder b in game.Boulders)
        {
            w.Write(b.X);
            w.Write(b.Y);
            w.Write(b.VY);
            w.Write((byte)b.Type);
            w.Write(b.Variant);
            w.Write(b.Angle);
        }
    }

    // ------------------------------------------------------------------ load

    /// <summary>
    /// Restores a slot into <paramref name="game"/>. Everything is parsed into locals first, so a
    /// corrupt or old save leaves the shift in progress untouched.
    /// </summary>
    public static bool Load(Game game, int slot)
    {
        LastError = "";
        if (!ValidSlot(slot)) { LastError = "Invalid save slot"; return false; }
        if (!HasSave(slot)) { LastError = "That slot is empty"; return false; }

        try
        {
            using FileStream fs = new(SlotPath(slot), FileMode.Open, FileAccess.Read, FileShare.Read);
            using GZipStream gz = new(fs, CompressionMode.Decompress);
            using BinaryReader r = new(gz, Encoding.UTF8);
            if (!Read(r, game)) return false;
            RememberSlot(slot);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
                                       or EndOfStreamException or FormatException)
        {
            LastError = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// True when a save of this layout version carried the store's mine elevator: the platform row
    /// of its ride, written after the deepest dig, and the "owns it" flag, written after the shelter
    /// tier. Both are gone, so a save from then is read with those two fields stepped over.
    /// </summary>
    private static bool HasMineElevatorFields(int version) => version < 2;

    private static bool Read(BinaryReader r, Game game)
    {
        int magic = r.ReadInt32();
        int version = r.ReadInt32();
        if (magic != Magic || version < FirstVersion || version > Version)
        {
            LastError = "Not a Gold Fever save";
            return false;
        }

        int seed = r.ReadInt32();
        int width = r.ReadInt32();
        int height = r.ReadInt32();
        if (width != MineWorld.W || height != MineWorld.H)
        {
            LastError = "The save was made for a different mine size";
            return false;
        }

        MineWorld world = new(seed);
        for (int y = 0; y < MineWorld.H; y++)
        {
            for (int x = 0; x < MineWorld.W; x++)
            {
                world.Cells[x, y] = new Cell
                {
                    Type = (TileType)r.ReadByte(),
                    Variant = r.ReadByte(),
                    Ore = r.ReadByte(),
                    Damage = r.ReadSingle(),
                    Water = r.ReadSingle(),
                };
            }
        }

        for (int y = 0; y < MineWorld.H; y++)
        {
            int bit = 0;
            int packed = 0;
            for (int x = 0; x < MineWorld.W; x++)
            {
                if (bit == 0) packed = r.ReadByte();
                world.Explored[x, y] = (packed & (1 << bit)) != 0;
                if (++bit == 8) bit = 0;
            }
        }

        world.DeepestRowReached = Math.Clamp(r.ReadInt32(), 0, MineWorld.H - 1);
        if (HasMineElevatorFields(version)) r.ReadInt32();   // the old ride's platform row
        world.RebuildIndexes();

        int day = Math.Max(1, r.ReadInt32());
        double clockMinutes = r.ReadDouble();
        int cash = Math.Max(0, r.ReadInt32());
        double energy = r.ReadDouble();
        double health = r.ReadDouble();
        double fuel = r.ReadDouble();
        double breath = r.ReadDouble();
        int pickTier = Math.Clamp(r.ReadInt32(), 0, Gear.MaxTier);
        int packTier = Math.Clamp(r.ReadInt32(), 0, Gear.MaxTier);
        int lightTier = Math.Clamp(r.ReadInt32(), 0, Gear.MaxTier);
        int healthTier = Math.Clamp(r.ReadInt32(), 0, Gear.MaxTier);
        int shelterTier = Math.Clamp(r.ReadInt32(), 0, Gear.MaxShelterTier);
        if (HasMineElevatorFields(version)) r.ReadBoolean();   // the old "owns the mine elevator" flag
        bool hasPump = r.ReadBoolean();
        int totalEarned = Math.Max(0, r.ReadInt32());
        int deepestDepthFeet = Math.Max(0, r.ReadInt32());

        Inventory pack = new() { Capacity = Math.Max(0, r.ReadInt32()) };
        int stackCount = ReadCount(r, 64);
        for (int i = 0; i < stackCount; i++)
        {
            byte kind = r.ReadByte();
            int count = r.ReadInt32();
            if ((int)kind > (int)ItemKind.ElevatorShaft || count <= 0) continue;
            pack.Restore((ItemKind)kind, count);
        }

        HashSet<ItemKind> discovered = new();
        int discoveredCount = ReadCount(r, 64);
        for (int i = 0; i < discoveredCount; i++)
        {
            byte kind = r.ReadByte();
            if ((int)kind <= (int)ItemKind.ElevatorShaft) discovered.Add((ItemKind)kind);
        }

        double minerX = r.ReadDouble();
        double minerY = r.ReadDouble();
        int facing = r.ReadInt32() >= 0 ? 1 : -1;

        List<DroppedItem> drops = new();
        int dropCount = ReadCount(r, 4096);
        for (int i = 0; i < dropCount; i++)
        {
            byte kind = r.ReadByte();
            int variant = r.ReadInt32();
            double x = r.ReadDouble();
            double y = r.ReadDouble();
            double vy = r.ReadDouble();
            double age = r.ReadDouble();
            bool settled = r.ReadBoolean();
            double restY = r.ReadDouble();
            if ((int)kind > (int)ItemKind.ElevatorShaft) continue;
            drops.Add(new DroppedItem
            {
                Kind = (ItemKind)kind,
                Variant = variant,
                X = x,
                Y = y,
                VY = vy,
                Age = age,
                Settled = settled,
                RestY = restY,
            });
        }

        List<PlacedTnt> tnts = new();
        int tntCount = ReadCount(r, 256);
        for (int i = 0; i < tntCount; i++)
        {
            tnts.Add(new PlacedTnt
            {
                CellX = r.ReadInt32(),
                CellY = r.ReadInt32(),
                Fuse = r.ReadDouble(),
                Age = r.ReadDouble(),
            });
        }

        List<PlacedPump> pumps = new();
        int pumpCount = ReadCount(r, 256);
        for (int i = 0; i < pumpCount; i++)
        {
            pumps.Add(new PlacedPump
            {
                CellX = r.ReadInt32(),
                CellY = r.ReadInt32(),
                Age = r.ReadDouble(),
                DrainTimer = r.ReadDouble(),
            });
        }

        List<PlacedElevator> elevators = new();
        int elevatorCount = ReadCount(r, 64);
        for (int i = 0; i < elevatorCount; i++)
        {
            elevators.Add(new PlacedElevator
            {
                Col = r.ReadInt32(),
                TopRow = r.ReadInt32(),
                BottomRow = r.ReadInt32(),
                CarY = r.ReadDouble(),
                Speed = r.ReadDouble(),
                CallY = r.ReadDouble(),
                HasCall = r.ReadBoolean(),
                Age = r.ReadDouble(),
                MoveTime = r.ReadDouble(),
            });
        }

        List<FallingBoulder> boulders = new();
        int boulderCount = ReadCount(r, 4096);
        for (int i = 0; i < boulderCount; i++)
        {
            double x = r.ReadDouble();
            double y = r.ReadDouble();
            double vy = r.ReadDouble();
            byte type = r.ReadByte();
            byte variant = r.ReadByte();
            double angle = r.ReadDouble();
            boulders.Add(new FallingBoulder
            {
                X = x,
                Y = y,
                VY = vy,
                Type = (TileType)type,
                Variant = variant,
                Angle = angle,
            });
        }

        // --- the whole save parsed: apply it to the running game ---
        game.World = world;
        game.Day = day;
        game.ClockMinutes = clockMinutes;
        game.Cash = cash;
        game.Energy = energy;
        game.Health = health;
        game.Fuel = fuel;
        game.Breath = breath;
        game.PickTier = pickTier;
        game.PackTier = packTier;
        game.LightTier = lightTier;
        game.HealthTier = healthTier;
        game.ShelterTier = shelterTier;
        game.HasPump = hasPump;
        game.TotalEarned = totalEarned;
        game.DeepestDepthFeet = deepestDepthFeet;
        game.Pack = pack;
        game.Discovered.Clear();
        foreach (ItemKind kind in discovered) game.Discovered.Add(kind);

        game.Drops.Clear();
        game.Drops.AddRange(drops);
        game.Tnts.Clear();
        game.Tnts.AddRange(tnts);
        game.Pumps.Clear();
        game.Pumps.AddRange(pumps);
        game.Elevators.Clear();
        game.Elevators.AddRange(elevators);
        game.Boulders.Clear();
        game.Boulders.AddRange(boulders);

        game.Miner.PlaceAt(minerX, minerY);
        game.Miner.Facing = facing;
        game.FinishLoad();
        return true;
    }

    /// <summary>Reads a collection length, rejecting a corrupt (negative or absurd) value.</summary>
    private static int ReadCount(BinaryReader r, int max)
    {
        int n = r.ReadInt32();
        return n < 0 || n > max ? 0 : n;
    }

    // ------------------------------------------------------------------ delete

    /// <summary>Removes a slot's save and summary. Deleting an empty slot is harmless.</summary>
    public static bool Delete(int slot)
    {
        LastError = "";
        if (!ValidSlot(slot)) { LastError = "Invalid save slot"; return false; }
        try
        {
            if (File.Exists(SlotPath(slot))) File.Delete(SlotPath(slot));
            if (File.Exists(MetaPath(slot))) File.Delete(MetaPath(slot));
            // an emptied slot must not stay the one the panel points at
            if (LastUsedSlot == slot && File.Exists(LastSlotPath)) File.Delete(LastSlotPath);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LastError = ex.Message;
            return false;
        }
    }
}
