using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Dalamud;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Utility;

namespace ModernChat.Preview;

/// <summary>
/// Stands in for Dalamud's font atlas and runs the plugin's own font code in the same steps and order as Dalamud does: every
/// handle's delegate before the build, the build, the same delegates again, and then what was registered for after the build.
/// </summary>
public sealed unsafe class Atlas(string otherFont, string iconFont)
{
    private readonly List<Handle> handles = [];
    private bool waiting;

    public IUiBuilder Ui
    {
        get
        {
            var ui = DispatchProxy.Create<IUiBuilder, Answers>();
            var atlas = DispatchProxy.Create<IFontAtlas, Answers>();
            ((Answers)(object)ui).Answer = (name, _) => name == "get_FontAtlas" ? atlas : throw new NotSupportedException(name);
            ((Answers)(object)atlas).Answer = (name, given) => name == "NewDelegateFontHandle" ? New((FontAtlasBuildStepDelegate)given[0]!) : throw new NotSupportedException(name);
            return ui;
        }
    }

    private IFontHandle New(FontAtlasBuildStepDelegate make)
    {
        var handle = new Handle(make);
        handles.Add(handle);
        waiting = true;
        handle.Shown = DispatchProxy.Create<IFontHandle, Answers>();
        ((Answers)(object)handle.Shown).Answer = (name, _) => name switch
        {
            "get_Available" => !handle.Font.IsNull,
            "get_LoadException" => handle.Error,
            "Push" => new Pushed(handle.Font),
            "Dispose" => handles.Remove(handle) ? null : null,
            _ => throw new NotSupportedException(name),
        };
        return handle.Shown;
    }

    /// <returns>Whether there was something to build.</returns>
    public bool Build()
    {
        if (!waiting) return false;
        waiting = false;
        var atlas = ImGui.GetIO().Fonts;
        atlas.Clear();
        var toolkit = new Toolkit(atlas, otherFont, iconFont);
        foreach (var handle in handles)
            Run(handle, toolkit);
        if (!atlas.Build()) throw new InvalidOperationException("Build failed");
        toolkit.BuildStep = FontAtlasBuildStep.PostBuild;
        foreach (var handle in handles)
            Run(handle, toolkit);
        foreach (var action in toolkit.After) action();
        for (var i = 0; i < atlas.Fonts.Size; i++) atlas.Fonts[i].BuildLookupTable();
        return true;
    }

    private static void Run(Handle handle, Toolkit toolkit)
    {
        try
        {
            toolkit.Font = handle.Font = toolkit.BuildStep == FontAtlasBuildStep.PreBuild ? default : handle.Font;
            handle.Make(toolkit);
            handle.Font = toolkit.Font;
        }
        catch (Exception e)
        {
            (handle.Font, handle.Error) = (default, e);
        }
    }

    private sealed class Handle(FontAtlasBuildStepDelegate make)
    {
        public FontAtlasBuildStepDelegate Make => make;
        public ImFontPtr Font;
        public Exception? Error;
        public IFontHandle Shown = null!;
    }

    private sealed class Pushed : IDisposable
    {
        public Pushed(ImFontPtr font) => ImGui.PushFont(font);
        public void Dispose() => ImGui.PopFont();
    }

    public class Answers : DispatchProxy
    {
        public Func<string, object?[], object?> Answer { get; set; } = null!;
        protected override object? Invoke(MethodInfo? method, object?[]? args) => Answer(method!.Name, args ?? []);
    }

    private sealed class Toolkit(ImFontAtlasPtr atlas, string otherFont, string iconFont) : IFontAtlasBuildToolkitPreBuild, IFontAtlasBuildToolkitPostBuild
    {
        public readonly List<Action> After = [];

        public ImFontPtr Font { get; set; }
        public float Scale => 1;
        public bool IsAsyncBuildOperation => false;
        public FontAtlasBuildStep BuildStep { get; set; } = FontAtlasBuildStep.PreBuild;
        public ImFontAtlasPtr NewImAtlas => atlas;
        public void RegisterPostBuild(Action action) => After.Add(action);

        public ImFontPtr AddFontFromMemory(ReadOnlySpan<byte> span, in SafeFontConfig config, string tag)
        {
            var copy = ImGui.MemAlloc((nuint)span.Length);
            span.CopyTo(new Span<byte>(copy, span.Length));
            var raw = config.Raw;
            raw.FontData = copy;
            raw.FontDataSize = span.Length;
            raw.FontDataOwnedByAtlas = true;
            raw.GlyphRanges = Keep(config.GlyphRanges ?? [1, 0xFFFE, 0]);
            return Font = atlas.AddFont(raw);
        }

        public ImFontPtr AddFontAwesomeIconFont(in SafeFontConfig config) => AddFontFromMemory(File.ReadAllBytes(iconFont), new SafeFontConfig { SizePx = config.SizePx, GlyphRanges = [0xF000, 0xF8FF, 0] }, "icons");

        /// <summary>The other font given stands in for what Dalamud takes from the game.</summary>
        public ImFontPtr AddGameGlyphs(GameFontStyle style, ushort[]? ranges, ImFontPtr into) => AddFontFromMemory(File.ReadAllBytes(otherFont), new SafeFontConfig { SizePx = style.SizePx, GlyphRanges = ranges, MergeFont = into }, "other");
        public ImFontPtr AddDalamudDefaultFont(float size, ushort[]? ranges = null) => AddFontFromMemory(File.ReadAllBytes(otherFont), new SafeFontConfig { SizePx = size, GlyphRanges = ranges ?? [0x20, 0xFFFE, 0] }, "default");
        public void AttachExtraGlyphsForDalamudLanguage(in SafeFontConfig config) { }

        /// <summary>ImGui reads the ranges later, so they have to stay where they are.</summary>
        private static ushort* Keep(ushort[] ranges) => (ushort*)GCHandle.Alloc(ranges, GCHandleType.Pinned).AddrOfPinnedObject();

        public ImVectorWrapper<ImFontPtr> Fonts => throw new NotSupportedException();
        public T DisposeWithAtlas<T>(T disposable) where T : IDisposable => throw new NotSupportedException();
        public GCHandle DisposeWithAtlas(GCHandle handle) => throw new NotSupportedException();
        public void DisposeWithAtlas(Action action) => throw new NotSupportedException();
        public void BuildLookupTable(ImFontPtr font) => throw new NotSupportedException();
        public void CopyGlyphsAcrossFonts(ImFontPtr source, ImFontPtr target, bool missingOnly, bool rebuild = true, char low = ' ', char high = '\uFFFE') => throw new NotSupportedException();
        public void FitRatio(ImFontPtr font, bool rebuild = true) => throw new NotSupportedException();
        public int StoreTexture(Dalamud.Interface.Textures.TextureWraps.IDalamudTextureWrap texture, bool disposeOnError) => throw new NotSupportedException();
        public ImFontPtr GetFont(IFontHandle handle) => throw new NotSupportedException();
        public T DisposeAfterBuild<T>(T disposable) where T : IDisposable => throw new NotSupportedException();
        public GCHandle DisposeAfterBuild(GCHandle handle) => throw new NotSupportedException();
        public void DisposeAfterBuild(Action action) => throw new NotSupportedException();
        public ImFontPtr SetFontScaleMode(ImFontPtr font, FontScaleMode mode) => throw new NotSupportedException();
        public FontScaleMode GetFontScaleMode(ImFontPtr font) => throw new NotSupportedException();
        public ImFontPtr AddFontFromImGuiHeapAllocatedMemory(void* data, int size, in SafeFontConfig config, bool freeOnException, string tag) => throw new NotSupportedException();
        public ImFontPtr AddFontFromFile(string path, in SafeFontConfig config) => throw new NotSupportedException();
        public ImFontPtr AddFontFromStream(Stream stream, in SafeFontConfig config, bool leaveOpen, string tag) => throw new NotSupportedException();
        public ImFontPtr AddDalamudAssetFont(DalamudAsset asset, in SafeFontConfig config) => throw new NotSupportedException();
        public ImFontPtr AddGameSymbol(in SafeFontConfig config) => throw new NotSupportedException();
        public void AttachWindowsDefaultFont(CultureInfo culture, in SafeFontConfig config, int weight = 400, int stretch = 5, int style = 0) => throw new NotSupportedException();
    }
}
