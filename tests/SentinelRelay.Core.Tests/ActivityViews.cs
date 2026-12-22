#if ACTIVITY_UI_TEST
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin;
using SentinelCore.UI;
using SentinelRelay.Core;
using SentinelRelay.Models;

namespace SentinelRelay.UI;

// Compile the real activity body against a synthetic shell without loading
// chat, Discord clients, credentials or the FFXIV runtime.
public sealed partial class MainWindow
{
    private IDalamudPluginInterface pluginInterface => null!;
    private Uri? getWebhookEndpoint() => null;
    private void save() => throw new Exception("Preview unexpectedly changed permissions.");
    private float UiScale => 1;
    private bool DrawBooleanControl(string id,string label,ref bool value) =>
        ImGui.Checkbox($"{label}##{id}",ref value);

    private sealed class TestOptions : SentinelPreferences { }
    internal static unsafe void VerifyActivity()
    {
        var ctx = ImGui.CreateContext();
        int checks = 0;
        try
        {
            var io = ImGui.GetIO();
            io.IniFilename = null;
            io.LogFilename = null;
            io.DeltaTime = 1 / 60f;
            io.Fonts.AddFontDefault();
            if (!io.Fonts.Build()) throw new Exception("Font initialization");
            var window = new MainWindow();
            var options = new TestOptions();
            CharacterProfile? profile = null;
            using var panel = new SentinelPanel(options, "Sentinel Relay",
                [new ObsidianPage(0,"Activity",ObsidianIcon.Calendar)], () => { },
                (_,c) =>
                {
                    c.Cursor(8,8);
                    window.DrawActivity(profile);
                    c.At(0,0,c.Width,1200).Finish();
                }) {Open=true};
            foreach (var theme in new[] {0,1,2,3,4,5})
            foreach (var (width,height,scale) in new[] {(1920,1080,1f),(2560,1440,1.25f),(3840,2160,2f)})
            foreach (var size in new[] {.85f,1f,1.35f})
            {
                io.DisplaySize = new Vector2(width,height);
                io.FontGlobalScale = scale;
                panel.Open = false;
                options.Theme = Math.Min(2,theme);
                options.Width = 920;
                options.Height = 680;
                options.Design.TextScale = size;
                using var preview = Appearance.Preview(theme==5
                    ? ThemeSpec.BuiltIns[2] with { Accent=ThemeSpec.BuiltIns[4].Accent } : ThemeSpec.BuiltIns[theme]);
                panel.Open = true;
                foreach(var candidate in new CharacterProfile?[]{
                    null, new(), new() {Activity=new() {Enabled=true,Quiet=true,Categories=(ActivityCategory)511,Lines=true}}})
                {
                    profile = candidate;
                    options.Page = 0;
                    for(int i=0;i<2;i++)
                    {
                        ImGui.NewFrame();
                        var stack=(ctx.ColorStack.Size,ctx.CurrentWindowStack.Size,ctx.FontStack.Size,ctx.StyleVarStack.Size);
                        panel.Draw();
                        if(stack!=(ctx.ColorStack.Size,ctx.CurrentWindowStack.Size,ctx.FontStack.Size,ctx.StyleVarStack.Size))
                            throw new Exception("Activity window stack leak");
                        ImGui.Render();
                        if(ImGui.GetDrawData().TotalVtxCount<10) throw new Exception("Empty activity preview");
                    }
                    checks++;
                }
            }
        }
        finally { ImGui.DestroyContext(ctx); }
        Console.WriteLine($"PASS {checks} native activity previews with five built-ins, custom colors and synthetic profiles.");
    }
}
#endif
