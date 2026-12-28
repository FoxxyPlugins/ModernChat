using FFXIVClientStructs.FFXIV.Client.System.Resource.Handle;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Data.Files;
using ModernChat.Core;
using Bounds = FFXIVClientStructs.FFXIV.Common.Math.Bounds;

namespace ModernChat.Game;

/// <summary>Finds the picture that a game window's frame is drawn with, so any theme and changed pictures fit too.</summary>
public static unsafe class GameFrames
{
    private static readonly Dictionary<string, WindowFrame.Picture?> Pictures = [];
    private static readonly Dictionary<string, WindowFrame?> Frames = [];

    /// <summary>The frame, where it is and how large it is drawn. Null when it has none or it isn't loaded yet.</summary>
    /// <param name="whole">The window. A frame around only a part of it doesn't count.</param>
    public static (WindowFrame Frame, Bounds Place, float Scale)? Find(AtkUldManager* parts, Bounds whole)
    {
        if (parts->NodeList == null) return null;
        AtkNineGridNode* best = null;
        Bounds place = default;
        for (var i = 0; i < parts->NodeListCount; i++)
        {
            var node = parts->NodeList[i];
            if (node == null || node->Type != NodeType.NineGrid || !node->IsVisible() || node->Color.A == 0 || node->Width == 0) continue;
            Bounds bounds;
            node->GetBounds(&bounds);
            if (bounds.Width < whole.Width * 0.8f || bounds.Height < whole.Height * 0.8f) continue;
            if (best != null && (long)bounds.Width * bounds.Height <= (long)place.Width * place.Height) continue;
            best = (AtkNineGridNode*)node;
            place = bounds;
        }

        return best != null && Read(best) is { } frame ? (frame, place, (float)place.Width / best->Width) : null;
    }

    private static WindowFrame? Read(AtkNineGridNode* node)
    {
        var list = node->PartsList;
        if (list == null || list->Parts == null || node->PartId >= list->PartCount) return null;
        // Windows have a picture for each of the nine places, smaller things one that is cut in nine.
        var nine = (node->PartsTypeRenderType & 1) != 0 && list->PartCount >= node->PartId + 9;
        var first = &list->Parts[node->PartId];
        if (Path(first) is not { } path) return null;
        var key = $"{path} {first->U},{first->V} {first->Width}x{first->Height} {nine} {node->LeftOffset},{node->TopOffset},{node->RightOffset},{node->BottomOffset}";
        if (Frames.TryGetValue(key, out var known)) return known;
        var pieces = new List<WindowFrame.Piece>();
        for (var i = 0; i < (nine ? 9 : 1); i++)
        {
            // Not loaded yet: the next picture on screen tries again.
            if (Path(first + i) is not { } file) return null;
            if (Load(file) is { } picture) pieces.Add(new(picture, first[i].U, first[i].V, first[i].Width, first[i].Height));
        }

        WindowFrame? frame = null;
        if (nine && pieces.Count == 9) frame = new(pieces);
        else if (!nine && pieces.Count == 1 && node->LeftOffset >= 0 && node->TopOffset >= 0 && node->RightOffset >= 0 && node->BottomOffset >= 0
                 && node->LeftOffset + node->RightOffset <= first->Width && node->TopOffset + node->BottomOffset <= first->Height)
            frame = WindowFrame.Cut(pieces[0], node->LeftOffset, node->TopOffset, node->RightOffset, node->BottomOffset);
        Plugin.Log.Information($"Frame {key}: {(frame != null ? "read" : "not readable")}");
        return Frames[key] = frame;
    }

    private static string? Path(AtkUldPart* part)
    {
        if (part->UldAsset == null) return null;
        ref var texture = ref part->UldAsset->AtkTexture;
        if (texture.TextureType != TextureType.Resource || texture.Resource == null || texture.Resource->TexFileResourceHandle == null) return null;
        var name = ((ResourceHandle*)texture.Resource->TexFileResourceHandle)->FileName.ToString();
        return name.Length == 0 ? null : name;
    }

    private static WindowFrame.Picture? Load(string path)
    {
        if (Pictures.TryGetValue(path, out var known)) return known;
        WindowFrame.Picture? picture = null;
        try
        {
            // Penumbra puts a note between | in front, and its files are on the disk.
            var file = path[(path.LastIndexOf('|') + 1)..];
            var data = System.IO.Path.IsPathRooted(file) ? Plugin.DataManager.GameData.GetFileFromDisk<TexFile>(file) : Plugin.DataManager.GetFile<TexFile>(file);
            if (data != null)
            {
                var pixels = data.ImageData;
                var solid = new byte[data.Header.Width * data.Header.Height];
                for (var i = 0; i < solid.Length; i++) solid[i] = pixels[i * 4 + 3];
                picture = new(solid, data.Header.Width, data.Header.Height, file.Contains("_hr1", StringComparison.OrdinalIgnoreCase) ? 2 : 1);
            }
        }
        catch (Exception e)
        {
            Plugin.Log.Warning(e, $"The picture {path} can't be read, so its windows are cut out as rectangles.");
        }

        return Pictures[path] = picture;
    }
}
