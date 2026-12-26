using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace ModernChat.Game;

/// <summary>The names the game itself uses, so that the spelling checker leaves them alone.</summary>
public static class GameWords
{
    public static List<string> Read(IDataManager data)
    {
        var words = new List<string>(60_000);
        words.AddRange(data.GetExcelSheet<PlaceName>().Select(r => r.Name.ExtractText()));
        words.AddRange(data.GetExcelSheet<World>().Select(r => r.Name.ExtractText()));
        words.AddRange(data.GetExcelSheet<ClassJob>().SelectMany(r => new[] { r.Name.ExtractText(), r.Abbreviation.ExtractText() }));
        words.AddRange(data.GetExcelSheet<Race>().Select(r => r.Masculine.ExtractText()));
        words.AddRange(data.GetExcelSheet<Tribe>().Select(r => r.Masculine.ExtractText()));
        words.AddRange(data.GetExcelSheet<ContentFinderCondition>().Select(r => r.Name.ExtractText()));
        words.AddRange(data.GetExcelSheet<Lumina.Excel.Sheets.Action>().Where(r => r.IsPlayerAction).Select(r => r.Name.ExtractText()));
        words.AddRange(data.GetExcelSheet<Emote>().Select(r => r.Name.ExtractText()));
        words.AddRange(data.GetExcelSheet<Mount>().Select(r => r.Singular.ExtractText()));
        words.AddRange(data.GetExcelSheet<Companion>().Select(r => r.Singular.ExtractText()));
        words.AddRange(data.GetExcelSheet<BNpcName>().Select(r => r.Singular.ExtractText()));
        words.AddRange(data.GetExcelSheet<ENpcResident>().Select(r => r.Singular.ExtractText()));
        words.AddRange(data.GetExcelSheet<Item>().Select(r => r.Name.ExtractText()));
        return words;
    }
}
