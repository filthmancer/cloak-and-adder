using System.Text.Json;

namespace CloakAndAdder.Core;

/// <summary>The set of room templates levels are generated from.</summary>
public sealed class RoomPool
{
    public IReadOnlyList<RoomDef> Rooms { get; }

    public RoomPool(IEnumerable<RoomDef> rooms) => Rooms = rooms.ToList();

    /// <summary>
    /// Parses a pool file: either <c>{ "rooms": [ ... ] }</c> or a bare array of rooms.
    /// Throws <see cref="FormatException"/> with a readable message on bad data.
    /// </summary>
    public static RoomPool Parse(string json)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }); }
        catch (JsonException ex) { throw new FormatException("Not valid JSON: " + ex.Message); }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("rooms", out var r)) root = r;
            if (root.ValueKind != JsonValueKind.Array) throw new FormatException("Expected a \"rooms\" array.");
            var rooms = root.EnumerateArray().Select(RoomDef.FromJson).ToList();
            if (rooms.Count == 0) throw new FormatException("The pool has no rooms.");
            return new RoomPool(rooms);
        }
    }

    /// <summary>
    /// A plain open room, used when the pool has nothing that fits a slot. <paramref name="marker"/>
    /// ('S' or 'X'), if given, goes in the middle.
    /// </summary>
    public static RoomDef Fallback(char marker = '.')
    {
        const int w = RoomDef.Width, h = RoomDef.Height;
        var rows = new string[h];
        for (int y = 0; y < h; y++)
        {
            var row = new char[w];
            for (int x = 0; x < w; x++)
                row[x] = x == 0 || y == 0 || x == w - 1 || y == h - 1 ? '#' : '.';
            if (y == h / 2) row[w / 2] = marker;
            rows[y] = new string(row);
        }
        return new RoomDef
        {
            Id = marker switch { 'S' => "fallback-start", 'X' => "fallback-exit", _ => "fallback" },
            Name = "Empty room",
            DoorSlots = RoomDef.AllSlots(),
            Tiles = rows,
        };
    }
}
