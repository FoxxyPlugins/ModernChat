using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Ui;

namespace ModernChat.Preview;

/// <summary>
/// The chat docked together with another window, from the first frame on, as when the game starts.
/// For some frames there is no window yet that holds them. Usage: dotnet run -- docked
/// </summary>
public static unsafe class Docked
{
    public static void Run()
    {
        foreach (var chatFirst in new[] { true, false })
            foreach (var saved in new[] { true, false })
                foreach (var split in new[] { false, true })
                    Start(chatFirst, saved, split);
    }

    private static void Start(bool chatFirst, bool saved, bool split)
    {
        Console.Write($"chat {(chatFirst ? "first" : "second")}, sizes {(saved ? "saved" : "not saved")}, {(split ? "side by side" : "as tabs")}: ");
        var context = ImGui.CreateContext();
        ImGui.SetCurrentContext(context);
        var io = ImGui.GetIO();
        io.IniFilename = null;
        io.DisplaySize = new Vector2(1000, 800);
        io.DeltaTime = 1 / 60f;
        io.ConfigFlags |= ImGuiConfigFlags.DockingEnable;
        io.ConfigWindowsResizeFromEdges = true;
        byte* pixels = null;
        int w = 0, h = 0, size = 0;
        io.Fonts.AddFontDefault();
        io.Fonts.GetTexDataAsRGBA32(0, &pixels, &w, &h, &size);

        var place = saved ? "Pos=60,60\nSize=400,300\n" : "";
        string Window(string name, string node) => $"[Window][{name}]\n{place}Collapsed=0\nDockId={node}\n\n";
        ImGui.LoadIniSettingsFromMemory(Window("ModernChat", split ? "0x00000002,0" : "0x00000001,0") + Window("Other", split ? "0x00000003,0" : "0x00000001,1")
            + "[Docking][Data]\n" + (split
                ? "DockNode ID=0x00000001 Pos=60,60 Size=600,300 Split=X\n  DockNode ID=0x00000002 Parent=0x00000001 SizeRef=300,300\n  DockNode ID=0x00000003 Parent=0x00000001 SizeRef=300,300\n"
                : "DockNode ID=0x00000001 Pos=60,60 Size=400,300 Selected=0x00000000\n"));

        var early = 0;
        var docked = 0;
        for (var frame = 0; frame < 10; frame++)
        {
            ImGui.NewFrame();
            if (chatFirst) Chat();
            Other();
            if (!chatFirst) Chat();
            ImGui.Render();
        }

        Console.WriteLine($"fine, docked in {docked} of 10 frames, {early} of them with nothing to hold it yet");
        ImGui.DestroyContext(context);

        void Chat()
        {
            if (ImGui.Begin("ModernChat", ImGuiWindowFlags.NoTitleBar))
            {
                var window = ImGuiP.GetCurrentWindow().Handle;
                if (ImGui.IsWindowDocked()) docked++;
                if (ImGui.IsWindowDocked() && window->DockNode->HostWindow == null)
                {
                    early++;
                    Console.Write($"[frame {early}] ");
                }

                Console.Out.Flush();
                Corner.Outline();
            }

            ImGui.End();
        }

        static void Other()
        {
            if (ImGui.Begin("Other")) ImGui.TextUnformatted("Another plugin");
            ImGui.End();
        }
    }
}
