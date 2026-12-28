namespace ModernChat.Core;

/// <summary>
/// The numbers the game has for characters it came across, by name. Some things only work with one: a direct message in a field
/// zone, an adventurer plate, an invite to someone from another world. Kept in memory until logout, never saved or sent anywhere.
/// </summary>
public sealed class CharacterIds
{
    private readonly Dictionary<PlayerId, (ulong Id, DateTime At)> known = [];
    private DateTime entered = DateTime.MaxValue;

    /// <summary>A new zone. Who was seen before it isn't known to be in this one.</summary>
    public void Enter(DateTime now) => entered = now;

    /// <param name="at">When they were around. Null when that isn't known, such as for someone on the friend list.</param>
    public void Learn(PlayerId player, ulong id, DateTime? at = null)
    {
        if (id == 0) return;
        var last = known.TryGetValue(player, out var old) && old.Id == id ? old.At : DateTime.MinValue;
        known[player] = (id, at > last ? at.Value : last);
    }

    public ulong Of(PlayerId player) => known.TryGetValue(player, out var found) ? found.Id : 0;

    /// <summary>Their number if they were seen in this zone, or 0.</summary>
    public ulong Here(PlayerId player) => known.TryGetValue(player, out var found) && found.At >= entered ? found.Id : 0;

    public void Clear() => known.Clear();
}

/// <summary>Zones such as Eureka, where direct messages go by a character's number and not by name.</summary>
public static class FieldZones
{
    /// <param name="use">What the game uses the zone for (TerritoryIntendedUse).</param>
    public static bool Is(uint use) => use is 41 // Eureka
        or 48 // Bozja and Zadnor
        or 52 or 53 // Delubrum Reginae
        or 61; // Occult Crescent
}
