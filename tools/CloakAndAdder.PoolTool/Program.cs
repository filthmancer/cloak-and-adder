// Room pool tool, used by the "Update room pool" workflow and handy locally.
//   merge <rooms.json> <incoming.json>  Adds or replaces rooms by id. incoming.json is a JSON array of
//                                        rooms as the editor exports them. Writes rooms.json in the
//                                        editor's layout, sorted by id.
//   check <rooms.json>                  Parses the pool and generates levels from it: fails if any is
//                                        unwinnable, has a bad door, or the pool lacks a start or exit,
//                                        or a room has somewhere its button doors and crates cut off.
// Problems are printed as GitHub Actions error lines, and the exit code is 1.
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using CloakAndAdder.Core;
using CloakAndAdder.PoolTool;

try
{
    return args switch
    {
        ["merge", var pool, var incoming] => Merge(pool, incoming),
        ["check", var pool] => Check(pool),
        _ => Usage(),
    };
}
catch (Exception e) when (e is FormatException or JsonException or IOException)
{
    return Fail(e.Message);
}

static int Usage()
{
    Console.Error.WriteLine("usage: merge <rooms.json> <incoming.json> | check <rooms.json>");
    return 2;
}

static int Fail(string message)
{
    Console.WriteLine("::error::" + message.Replace("\r", " ").Replace("\n", " "));
    return 1;
}

static int Merge(string poolPath, string incomingPath)
{
    using var pool = JsonDocument.Parse(File.ReadAllText(poolPath));
    using var incoming = JsonDocument.Parse(File.ReadAllText(incomingPath));
    if (incoming.RootElement.ValueKind != JsonValueKind.Array || incoming.RootElement.GetArrayLength() == 0)
        return Fail("Expected a non-empty JSON array of rooms.");

    var rooms = new SortedDictionary<string, JsonElement>(StringComparer.Ordinal);
    foreach (var r in pool.RootElement.GetProperty("rooms").EnumerateArray()) rooms[r.GetProperty("id").GetString()!] = r;

    var added = new List<string>();
    var replaced = new List<string>();
    foreach (var r in incoming.RootElement.EnumerateArray())
    {
        var id = r.ValueKind == JsonValueKind.Object && r.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.String ? idEl.GetString()! : "";
        // Ids are file-safe slugs in the editor; anything else is refused rather than written.
        if (!Regex.IsMatch(id, "^[a-z0-9_-]{1,60}$")) return Fail($"A room has a bad id: \"{Truncate(id)}\".");
        try { RoomDef.FromJson(r); }
        catch (Exception e) when (e is FormatException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException)
        { return Fail($"Room \"{id}\" is not a valid room: {e.Message}"); }
        (rooms.ContainsKey(id) ? replaced : added).Add(id);
        rooms[id] = r;
    }

    File.WriteAllText(poolPath, PoolJson(rooms.Values));
    if (replaced.Count > 0) Console.WriteLine("Replaced: " + string.Join(", ", replaced));
    if (added.Count > 0) Console.WriteLine("Added: " + string.Join(", ", added));
    return 0;
}

static string Truncate(string s) => s.Length > 40 ? s[..40] + "…" : s;

// Mirrors poolJson and roomJson in the editor, so a room written here reads the same as one the
// editor copies or downloads. Fields the editor doesn't know yet are kept, before the guards.
static string PoolJson(IEnumerable<JsonElement> rooms) =>
    "{\n  \"version\": 1,\n  \"rooms\": [\n" + string.Join(",\n", rooms.Select(r => RoomJson(r, "    "))) + "\n  ]\n}\n";

static string RoomJson(JsonElement r, string p)
{
    var known = new HashSet<string> { "id", "v", "type", "doors", "doorCells", "tiles", "grates", "conveyors", "gates", "buttons", "crates", "rewards", "coins", "guards" };
    string Prop(string name) => r.TryGetProperty(name, out var v) ? Compact(v) : "null";
    bool NonEmpty(string name) => r.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array && v.GetArrayLength() > 0;
    string List(string name) => "[" + string.Join(", ", r.GetProperty(name).EnumerateArray().Select(Compact)) + "]";

    var sb = new StringBuilder();
    sb.Append($"{p}{{\n{p}  \"id\": {Prop("id")}, \"v\": {Prop("v")}, {(r.TryGetProperty("type", out var type) ? $"\"type\": {Compact(type)}, " : "")}\"doors\": {Prop("doors")},\n");
    if (r.TryGetProperty("doorCells", out var cells) && !OnlyMiddleDoors(cells)) sb.Append($"{p}  \"doorCells\": {Compact(cells)},\n");
    sb.Append($"{p}  \"tiles\": [\n");
    sb.Append(string.Join(",\n", r.GetProperty("tiles").EnumerateArray().Select(t => $"{p}    {Compact(t)}")));
    sb.Append($"\n{p}  ],\n");
    foreach (var name in new[] { "grates", "conveyors", "gates", "buttons", "crates", "rewards", "coins" })
        if (NonEmpty(name)) sb.Append($"{p}  \"{name}\": {List(name)},\n");
    foreach (var extra in r.EnumerateObject().Where(x => !known.Contains(x.Name)))
        sb.Append($"{p}  {JsonSerializer.Serialize(extra.Name)}: {Compact(extra.Value)},\n");
    sb.Append($"{p}  \"guards\": {(r.TryGetProperty("guards", out var g) && g.ValueKind == JsonValueKind.Array ? List("guards") : "[]")}\n{p}}}");
    return sb.ToString();
}

// The editor leaves out doorCells when every side has at most one slot, in its middle.
static bool OnlyMiddleDoors(JsonElement cells) => "NESW".All(side =>
{
    int mid = side is 'N' or 'S' ? RoomDef.Width / 2 : RoomDef.Height / 2;
    if (!cells.TryGetProperty(side.ToString(), out var s) || s.ValueKind != JsonValueKind.Array) return true;
    return s.GetArrayLength() == 0 || (s.GetArrayLength() == 1 && s[0].TryGetInt32(out int i) && i == mid);
});

// Like JSON.stringify with no spacing: properties in their order, no escaping beyond what JSON needs.
static string Compact(JsonElement e)
{
    using var stream = new MemoryStream();
    using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        e.WriteTo(w);
    return Encoding.UTF8.GetString(stream.ToArray());
}

static int Check(string poolPath)
{
    var pool = RoomPool.Parse(File.ReadAllText(poolPath));
    var problems = new List<string>();
    if (!pool.Rooms.Any(r => r.HasSpawn)) problems.Add("No room has a start tile.");
    if (!pool.Rooms.Any(r => r.HasExit)) problems.Add("No room has an exit tile.");
    if (problems.Count > 0) { problems.ForEach(m => Fail(m)); return 1; }

    // Each room on its own, with its button doors and crates played out: the generated levels below then only
    // need to check the way between rooms.
    var unsolved = pool.Rooms.AsParallel().AsOrdered().Select(RoomSolver.Problem).OfType<string>().ToList();
    unsolved.ForEach(m => Fail(m));

    const int levels = 3000;
    int unwinnable = 0, badDoors = 0, filler = 0;
    var unwinnableSeeds = new List<int>();
    for (int seed = 0; seed < levels; seed++)
    {
        // Every size a run can offer: level 1 to 4, each the standard room count give or take its spread.
        int n = 1 + seed % 4;
        int rooms = LevelGenerator.StandardRooms(n) - LevelGenerator.RoomSpread(n) + seed / 4 % (2 * LevelGenerator.RoomSpread(n) + 1);
        var level = LevelGenerator.GenerateSized(pool, seed, rooms, new GameConfig().IntelForLevel(n));
        filler += level.Rooms.Count(r => r.Room.Id.StartsWith("fallback"));
        if (!Winnable(level)) { unwinnable++; if (unwinnableSeeds.Count < 5) unwinnableSeeds.Add(seed); }
        badDoors += BadDoors(level);
    }
    Console.WriteLine($"{pool.Rooms.Count} rooms, {levels} levels: unwinnable {unwinnable}, door problems {badDoors}, empty filler rooms {filler}, unsolvable rooms {unsolved.Count}.");
    if (filler > 0) Console.WriteLine($"::warning::{filler} times in {levels} levels no pool room fit a slot and an empty room was used instead.");
    if (unwinnable > 0) problems.Add($"{unwinnable} of {levels} levels cannot be won (seeds {string.Join(", ", unwinnableSeeds)}).");
    if (badDoors > 0) problems.Add($"{badDoors} doors between rooms are blocked or doubled up.");
    problems.ForEach(m => Fail(m));
    return problems.Count > 0 || unsolved.Count > 0 ? 1 : 0;
}

// The exit can be reached, picking up keycards to open locked doors on the way. Button doors
// count as open here: RoomSolver has already shown each room can be crossed with them worked for real.
static bool Winnable(Level level)
{
    var locked = new Dictionary<Cell, int>(level.LockedDoors);
    var keys = new Dictionary<Cell, int>(level.Keycards);
    Cell? exit = null;
    for (int y = 0; y < level.Height && exit == null; y++)
        for (int x = 0; x < level.Width; x++)
            if (level[new Cell(x, y)] == Tile.Exit) { exit = new Cell(x, y); break; }
    if (exit is not { } goal || !level.IsWalkable(level.Spawn)) return false;
    while (true)
    {
        var reach = level.Reachable(level.Spawn, c => locked.ContainsKey(c));
        if (reach.Contains(goal)) return true;
        var got = keys.Where(k => reach.Contains(k.Key)).ToList();
        if (got.Count == 0) return false;
        foreach (var k in got)
        {
            keys.Remove(k.Key);
            foreach (var d in locked.Where(d => d.Value == k.Value).Select(d => d.Key).ToList()) locked.Remove(d);
        }
    }
}

// Each shared edge between rooms should have exactly one opening, with floor on both sides of it.
static int BadDoors(Level level)
{
    int bad = 0;
    foreach (var r in level.Rooms)
        foreach (var side in DirExtensions.All)
        {
            var open = Enumerable.Range(0, RoomDef.EdgeLength(side)).Where(i => level[r.Origin + RoomDef.EdgeCell(side, i)] == Tile.Floor).ToList();
            if (open.Count > 1) bad++;
            foreach (int i in open)
            {
                var c = r.Origin + RoomDef.EdgeCell(side, i);
                if (!level.IsWalkable(c.Step(side)) || !level.IsWalkable(c.Step(side.Opposite()))) bad++;
            }
        }
    return bad;
}
