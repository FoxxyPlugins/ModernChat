using Dalamud.Bindings.ImGui;
using Dalamud.Game;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>Emotes, jobs, markers and minions from the game's own files.</summary>
public static class GameEmotePictures
{
    public static List<EmojiInfo> Read(IDataManager data)
    {
        // The English names, whatever language the game is in, so that everyone has the same.
        const ClientLanguage english = ClientLanguage.English;
        var found = new List<EmojiInfo?>();
        found.AddRange(data.GetExcelSheet<Emote>(english).Select(r => GameEmotes.Make(r.Name.ExtractText(), (uint)r.Icon, GameEmotes.Emotes)));
        found.AddRange(data.GetExcelSheet<ClassJob>(english).Where(r => r.RowId > 0 && r.Abbreviation.ExtractText().Length > 0)
            .Select(r => GameEmotes.Make(r.NameEnglish.ExtractText(), 62100 + r.RowId, GameEmotes.Jobs, r.Abbreviation.ExtractText())));
        foreach (var (name, icon) in GameEmotes.Roles) found.Add(GameEmotes.Make(name, icon, GameEmotes.Jobs));
        found.AddRange(data.GetExcelSheet<Marker>(english).Select(r => GameEmotes.Make(r.Name.ExtractText().Replace("Target to ", ""), (uint)r.Icon, GameEmotes.Marks)));
        found.AddRange(data.GetExcelSheet<FieldMarker>(english).Where(r => r.VFX.RowId > 0).Select(r => GameEmotes.Make(r.Name.ExtractText(), (uint)r.UiIcon, GameEmotes.Marks)));
        found.AddRange(data.GetExcelSheet<Companion>(english).Select(r => GameEmotes.Make(r.Singular.ExtractText(), r.Icon, GameEmotes.Minions)));
        return found.OfType<EmojiInfo>().ToList();
    }

    public static ImTextureID? Picture(ITextureProvider textures, uint icon) =>
        textures.TryGetFromGameIcon(new GameIconLookup(icon), out var texture) ? texture.GetWrapOrDefault()?.Handle : null;
}
