using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using SentinelCore.UI;
using SentinelRelay.Core;

namespace SentinelRelay.UI;

public sealed partial class MainWindow
{
    private static readonly ObsidianPage[] Pages =
    [
        new((int)ConfigurationPage.General, "Connection", ObsidianIcon.Plug),
        new((int)ConfigurationPage.ChatFilters, "Chat filters", ObsidianIcon.Tune),
        new((int)ConfigurationPage.Keywords, "Keywords", ObsidianIcon.Search),
        new((int)ConfigurationPage.DiscordWebhook, "Webhook", ObsidianIcon.Bell),
        new((int)ConfigurationPage.DiscordReplies, "Replies", ObsidianIcon.List),
        new((int)ConfigurationPage.Theme, "Theme", ObsidianIcon.Palette, true),
        new((int)ConfigurationPage.Debug, "Diagnostics", ObsidianIcon.Pulse),
        new((int)ConfigurationPage.Activity, "Activity", ObsidianIcon.Calendar),
    ];

    private readonly Action<int> selectObsidianPage;
    private readonly Action<ObsidianCanvas> drawObsidianPage;
    private readonly ObsidianSignal[] footer = new ObsidianSignal[1];
    internal ObsidianFonts Fonts { get; }
    private ObsidianStyle.Scope obsidianStyle;
    private bool obsidian;
    private static float UiScale => ObsidianStyle.Active ? ObsidianStyle.Scale : ImGuiHelpers.GlobalScale;

    private void SelectObsidianPage(int id) => themeState.SelectPage((ConfigurationPage)id);

    private void DrawObsidianShell()
    {
        themeState.SelectTheme(SentinelThemeKind.Obsidian);
        modernShellState.Motion.BeginFrame(ImGui.GetIO().DeltaTime,
            pluginInterface.UiBuilder.ShouldUseReducedMotion || configuration.Design.ReducedMotion);
        var status = GetModernStatus(drawingIdentity, drawingProfile);
        var color = status.Tone switch
        {
            SentinelModernPillTone.Ready or SentinelModernPillTone.Running or SentinelModernPillTone.Enabled => Obsidian.Mint,
            SentinelModernPillTone.Error => Obsidian.Danger,
            SentinelModernPillTone.Warning => Obsidian.Gold,
            _ => Obsidian.Silver,
        };
        footer[0] = new(status.Text, color, status.Tooltip);
        ObsidianWindow.Draw("Sentinel Relay", ImGuiHelpers.GlobalScale, configuration.Design,
            Opacity, configuration.ModernWindowCollapsed, requestModernCollapse, requestModernClose,
            status.Text, Pages, (int)themeState.SelectedPage, selectObsidianPage, footer, drawObsidianPage);
    }

    private void DrawObsidianSettings()
    {
        var design = configuration.Design;
        ImGui.Spacing();
        design.DrawTextSize(save);
        var rail = design.IconRail;
        if (SentinelModernSwitch.Draw("icons", "Icons only in sidebar", ref rail, modernShellState.Motion, UiScale))
        {
            design.IconRail = rail;
            save();
        }

        var reduced = design.ReducedMotion;
        if (SentinelModernSwitch.Draw("motion", "Reduced motion", ref reduced, modernShellState.Motion, UiScale))
        {
            design.ReducedMotion = reduced;
            save();
        }
    }

    private void DrawConnectionSummary()
    {
        var region = ImGui.GetContentRegionAvail();
        var row = new ObsidianCanvas(ImGui.GetCursorScreenPos(), UiScale, region.X / UiScale, 48);
        var labelWidth = MathF.Min(192, row.Width * .43f);
        void Detail(string label, string value)
        {
            row.Text(label, 0, 24, 18, labelWidth - 6, Obsidian.Silver);
            row.Text(value, labelWidth, 24, 18, row.Width - labelWidth - 3, bold: true, align: 1);
            row.Line(0, 47, row.Width, 47, alpha: .65f);
            row = row.At(0, 48, row.Width, 48);
        }

        Detail("Character", drawingIdentity?.CharacterName ?? "Not logged in");
        Detail("Home world", drawingIdentity?.HomeWorld ?? "—");
        Detail("Discord webhook", WebhookEndpoint.Mask(getWebhookEndpoint()));
        Detail("Enabled chats", (drawingProfile?.EnabledInboundChannels.Count ?? 0).ToString());
        Detail("Plugin version", typeof(MainWindow).Assembly.GetName().Version?.ToString() ?? "unknown");
        row.Cursor(0, 6);
        ImGui.Dummy(Vector2.One);
    }

    private void DrawObsidianPage(ObsidianCanvas c)
    {
        var page = Pages[(int)themeState.SelectedPage];
        var title = themeState.SelectedPage switch
        {
            ConfigurationPage.DiscordWebhook => "Discord webhook",
            ConfigurationPage.DiscordReplies => "Discord replies and controls",
            ConfigurationPage.Theme => "Appearance",
            _ => page.Label,
        };
        var connection = themeState.SelectedPage == ConfigurationPage.General;
        var action = connection && drawingProfile != null;
        c.Text(title, 4, 43, 36, c.Width - (action ? 190 : 12), bold: true);
        if (action)
        {
            var paused = drawingProfile!.Paused;
            if (c.Button("##Pause", paused ? "Resume" : "Pause", c.Width - 166, 20, 164, 46,
                    paused ? ObsidianIcon.Play : ObsidianIcon.Pause))
                setPaused(!paused);
        }

        var top = 84f;
        if (connection && c.Height > 495)
        {
            var half = (c.Width - 22) / 2;
            var delivery = c.At(2, top, half, 151);
            delivery.Card("Delivery queue", ObsidianIcon.Layers);
            var count = relay.QueueLength;
            delivery.Text($"{count} / 100", 24, 98, 26, half - 48, bold: true);
            delivery.Meter(24, 128, half - 48, count / 100f, count >= 90 ? Obsidian.Gold : Obsidian.Mint);
            var replies = c.At(half + 20, top, half, 151);
            replies.Card("Reply reader", ObsidianIcon.Pulse);
            replies.Text(replyReader.State.ToString(), 24, 96, 26, half - 48, bold: true);
            replies.Text($"Last read: {FormatTimestamp(replyReader.LastSuccessUtc)}", 24, 127,
                20, half - 48, Obsidian.Silver);
            top += 169;
        }

        var section = themeState.SelectedPage switch
        {
            ConfigurationPage.General => "Character and webhook",
            ConfigurationPage.ChatFilters => "Channel permissions",
            ConfigurationPage.Keywords => "Alerts",
            ConfigurationPage.DiscordWebhook => "Delivery settings",
            ConfigurationPage.DiscordReplies => "Connection and permissions",
            ConfigurationPage.Theme => "Window settings",
            ConfigurationPage.Activity => "Discord summaries",
            _ => "Relay status",
        };
        var panel = c.At(2, top, c.Width - 4, c.Height - top - 8);
        panel.Card(section, page.Icon);
        panel.Cursor(22, 78);
        var size = new Vector2(panel.Width - 44, panel.Height - 94) * panel.Scale;
        var visible = ImGui.BeginChild("##RelaySettings", Vector2.Max(size, Vector2.One));
        try
        {
            if (visible)
            {
                ImGui.PushTextWrapPos(0);
                try { DrawModernContent(); }
                finally { ImGui.PopTextWrapPos(); }
            }
        }
        finally
        {
            ImGui.EndChild();
        }
    }
}
