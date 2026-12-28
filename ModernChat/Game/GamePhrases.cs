using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>The auto-translate phrases, in the language the game runs in.</summary>
public static class GamePhrases
{
    public static List<Phrase> Read(IDataManager data)
    {
        var rows = data.GetExcelSheet<Completion>().Select(r => (Row: r.RowId, Group: (uint)r.Group, Text: r.Text.ExtractText(), From: r.LookupTable.ExtractText())).Where(r => r.Group != 0).ToList();
        var own = rows.Where(r => r.From.Length == 0).ToLookup(r => r.Group);
        var phrases = new List<Phrase>();
        foreach (var head in rows.Where(r => r.From.Length > 0))
        {
            var category = head.Text.Trim('\u3010', '\u3011', ' ');
            if (head.From == "@") phrases.AddRange(own[head.Group].Select(r => new Phrase(r.Text, category, r.Group, r.Row)));
            else if (PhraseLookup.Read(head.From) is { } from)
            {
                try
                {
                    phrases.AddRange(data.GetExcelSheet<RawRow>(name: from.Sheet).Where(r => from.Has(r.RowId))
                        .Select(r => new Phrase(from.Columns.Select(c => r.ReadStringColumn(c).ExtractText()).FirstOrDefault(t => t.Length > 0) ?? "", category, head.Group, r.RowId)));
                }
                catch (Exception e)
                {
                    // One the game changed. The other categories are fine without it.
                    Plugin.Log.Warning(e, $"No auto-translate phrases from {from.Sheet}");
                }
            }
        }

        return phrases;
    }
}
