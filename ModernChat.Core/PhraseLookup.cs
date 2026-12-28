namespace ModernChat.Core;

/// <summary>
/// Where the game takes a category's phrases from when they are names it has elsewhere, such as "Weather[col-1,1-20,22-23]":
/// the sheet, the columns to try in turn, and the rows. No rows means all of them.
/// </summary>
public sealed record PhraseLookup(string Sheet, IReadOnlyList<int> Columns, IReadOnlyList<(uint From, uint To)> Rows)
{
    public bool Has(uint row) => Rows.Count == 0 || Rows.Any(r => row >= r.From && row <= r.To);

    /// <summary>Null when it is something else.</summary>
    public static PhraseLookup? Read(string text)
    {
        var open = text.IndexOf('[');
        var sheet = (open < 0 ? text : text[..open]).Trim();
        if (sheet.Length == 0 || !sheet.All(char.IsAsciiLetterOrDigit)) return null;
        var columns = new List<int>();
        var rows = new List<(uint, uint)>();
        foreach (var part in open < 0 ? [] : text[(open + 1)..].TrimEnd(']', ' ').Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == "noun") continue;
            var ends = part.Split('-');
            if (ends is ["col", var column] && int.TryParse(column, out var number)) columns.Add(number);
            else if (uint.TryParse(ends[0], out var from) && uint.TryParse(ends[^1], out var to)) rows.Add((from, to));
            else return null;
        }

        return new(sheet, columns.Count > 0 ? columns : [0], rows);
    }
}
