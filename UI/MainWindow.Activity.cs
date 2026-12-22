using Dalamud.Bindings.ImGui;
using SentinelRelay.Models;
using SentinelRelay.Core;
using SentinelCore.UI;

namespace SentinelRelay.UI;

public sealed partial class MainWindow
{
    private static readonly (ActivityCategory Kind, string Label)[] ActivityChoices =
    [
        (ActivityCategory.Daily, "Today’s totals from Hub"),
        (ActivityCategory.Weekly, "Seven-day totals from Hub"),
        (ActivityCategory.Achievement, "Goals milestones"),
        (ActivityCategory.Production, "Workshop orders completed"),
        (ActivityCategory.Hunts, "Confirmed hunts"),
        (ActivityCategory.Farms, "Farms duty clears"),
        (ActivityCategory.Maps, "Maps logged in Spoils"),
        (ActivityCategory.Errors, "Workflow errors"),
        (ActivityCategory.Inventory, "Low stock in Inventory"),
    ];

    private void DrawActivity(CharacterProfile? profile)
    {
        if (profile == null)
        {
            ImGui.TextWrapped("Log into a character to manage its summaries.");
            return;
        }

        var prior = profile.Activity;
        var p = prior;
        bool Switch(string label, bool value)
        {
            DrawBooleanControl("activity-" + label, label, ref value);
            return value;
        }
        int Number(string label, int value, int lo, int hi)
        {
            ImGui.SetNextItemWidth(125 * UiScale);
            ImGui.SliderInt(label, ref value, lo, hi);
            return Math.Clamp(value, lo, hi);
        }

        ImGui.TextWrapped("Send selected counts to this character’s saved Discord webhook. Activity summaries exclude names, chat, screenshots and diagnostic reports.");
        p = p with { Enabled = Switch("Send activity summaries to Discord", p.Enabled) };
        ImGui.TextWrapped(!p.Enabled ? "Activity sharing is off." : p.Categories == 0 ? "Choose at least one category."
            : getWebhookEndpoint() == null ? "Set up the character webhook first."
            : profile.Paused ? "Relay is paused." : PlanningPort.Private(pluginInterface) ? "Hub privacy is active."
            : p.QuietAt(DateTime.Now) ? "Quiet hours are active." : "Ready for observations from participating plugins.");
        ImGui.Separator();
        foreach (var (kind, label) in ActivityChoices)
        {
            var selected = Switch(label, p.Selected(kind));
            if (selected != p.Selected(kind)) p = p with { Categories = p.Categories ^ kind };
        }
        ImGui.TextWrapped("Hub totals include minutes, duties, deaths, crafts, leves, hunts, achievements and workflows. Session counts use observed events only. They close on a stop signal, after inactivity or after 30 minutes.");
        p = p with { IdleMinutes = Number("Idle minutes", p.IdleMinutes, 1, 30) };
        ImGui.Separator();
        p = p with { SummaryHour = Number("Hub totals hour (local)", p.SummaryHour, 0, 23) };
        if (ImGui.BeginCombo("Weekly summary", p.WeeklyDay.ToString()))
        {
            foreach (var day in Enum.GetValues<DayOfWeek>())
                if (ImGui.Selectable(day.ToString(), day == p.WeeklyDay)) p = p with { WeeklyDay = day };
            ImGui.EndCombo();
        }
        p = p with { Quiet = Switch("Quiet hours for summaries", p.Quiet) };
        if (p.Quiet)
        {
            p = p with { QuietStart = Number("Silence from", p.QuietStart, 0, 23),
                QuietEnd = Number("Until", p.QuietEnd, 0, 23) };
            ImGui.TextWrapped("Uses local time. Equal hours silence the full day. Event batches are discarded while quiet. Totals use Hub history and may still include those hours.");
        }
        ImGui.Separator();
        p = p with { Lines = Switch("One statistic per line", p.Lines),
            Stamp = Switch("Show date and local time", p.Stamp),
            HideZero = Switch("Hide zero totals", p.HideZero) };
        ImGui.TextDisabled("Local preview using sample values");
        ImGui.TextUnformatted(p.Format(DateTime.Now, "Today", p.HideZero ? ["Minutes 42", "Duties 2"] : ["Minutes 42", "Duties 2", "Deaths 0"]));

        if (p != prior)
        {
            // A new opt-in starts with the next scheduled time.
            var now = DateTime.Now;
            if (p.Enabled && now.Hour >= p.SummaryHour)
            {
                if (p.Selected(ActivityCategory.Daily) && (!prior.Enabled || !prior.Selected(ActivityCategory.Daily)))
                    profile.LastDailySummary = ActivityPolicy.DayKey(now);
                if (p.Selected(ActivityCategory.Weekly) && (!prior.Enabled || !prior.Selected(ActivityCategory.Weekly)))
                    profile.LastWeeklySummary = ActivityPolicy.DayKey(now);
            }
            profile.Activity = p;
            save();
        }
    }
}
