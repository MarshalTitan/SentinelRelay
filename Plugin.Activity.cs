using System.Text.Json;
using SentinelCore.Diagnostics;
using SentinelCore.UI;
using SentinelRelay.Core;
using SentinelRelay.Models;

namespace SentinelRelay;

public sealed partial class Plugin
{
    private IDisposable? activitySubscription, planning;
    private readonly object activityLock = new();
    private ActivityBatch? pendingActivity;
    private ActivityPolicy? activityGrant;
    private CancellationTokenSource? grantLifetime;
    private DateTime nextDigest;

    private void AttachPlanning()
    {
        try
        {
            activitySubscription = SentinelSignals.Listen(PluginInterface, ReceiveActivity);
        }
        catch { Log.Warning("Optional activity signal listener unavailable."); }

        planning = new PlanningPort(PluginInterface, "SentinelRelay", () => [],
            snapshot: () => JsonSerializer.Serialize(new
            {
                Configuration.WindowOpacity,
                Configuration.Design.IconRail,
                Configuration.Design.ReducedMotion,
            }), restore: RestoreAppearance);
    }

    // The restore path cannot enable activity sharing, change routing, or touch any secrets.
    private bool RestoreAppearance(string json, bool apply)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var opacity = root.GetProperty("WindowOpacity").GetSingle();
            if (!float.IsFinite(opacity) || opacity is < 0 or > 1 || root.EnumerateObject().Count() != 3) return false;
            var rail = root.GetProperty("IconRail").GetBoolean();
            var motion = root.GetProperty("ReducedMotion").GetBoolean();
            if (apply)
            {
                Configuration.WindowOpacity = SentinelWindowOpacity.Normalize(opacity);
                Configuration.Design.IconRail = rail;
                Configuration.Design.ReducedMotion = motion;
                SaveConfiguration();
            }
            return true;
        }
        catch { return false; }
    }

    private void ReceiveActivity(SentinelSignal e)
    {
        if (!e.Valid || e.Source == SignalSource.Relay) return;
        // Restrict the channel to codes. Signal values are never routed to Discord.
        Observation? kind = (e.Source, e.Kind) switch
        {
            (SignalSource.Goals, SignalKind.Milestone) => Observation.Milestone,
            (SignalSource.Workshop, SignalKind.Milestone) when e.Value == 1 => Observation.Order,
            (SignalSource.Train, SignalKind.ConfirmedA) => Observation.A,
            (SignalSource.SRank, SignalKind.ConfirmedS) => Observation.S,
            (SignalSource.Train or SignalSource.SRank, SignalKind.Stopped) => Observation.EndHunt,
            (SignalSource.Farms, SignalKind.DutyCompleted) => Observation.Clear,
            (SignalSource.Farms, SignalKind.Stopped) => Observation.EndFarm,
            (SignalSource.Spoils, SignalKind.MapAdded) => Observation.Map,
            (SignalSource.Spoils, SignalKind.MapRemoved) => Observation.RemoveMap,
            (SignalSource.Spoils, SignalKind.ActivityCompleted) => Observation.EndMap,
            (SignalSource.Inventory, SignalKind.SupplyLow) => Observation.LowStock,
            (_, SignalKind.Error or SignalKind.UnexpectedStop or SignalKind.WorkflowFailed
                or SignalKind.DependencyFailed or SignalKind.ControllerFailed) => Observation.Error,
            _ => null,
        };
        if (kind.HasValue)
            lock (activityLock) pendingActivity?.Add(kind.Value, (int)e.Source, DateTime.UtcNow);
    }

    private void StopActivity()
    {
        if (activityGrant == null) return;
        lock (activityLock) pendingActivity = null;
        activityGrant = null;
        grantLifetime?.Cancel();
        grantLifetime?.Dispose();
        grantLifetime = null;
        nextDigest = default;
    }

    private void UpdateActivity(DateTime utc)
    {
        try
        {
            var local = utc.ToLocalTime();
            if (activeProfile is not { Paused: false, Activity: { Enabled: true } p } character ||
                !p.Allowed(local) || activeIdentity == null || !PlayerState.IsLoaded || activeIdentity.ContentId == 0 ||
                activeIdentity.ContentId != PlayerState.ContentId || activeWebhookEndpoint == null ||
                PlanningPort.Private(PluginInterface))
            {
                StopActivity();
                return;
            }
            if (p != activityGrant)
            {
                StopActivity();
                activityGrant = p;
                grantLifetime = new();
                lock (activityLock) pendingActivity = new(p);
            }
            bool Queue(string message) => message.Length is > 0 and < 1800 && activityGrant == p
                && webhookRelay.TryEnqueue(activeIdentity.CharacterKey, activeWebhookEndpoint,
                    [new DiscordWebhookPayload(message, null, new DiscordAllowedMentions([]))],
                    permission: grantLifetime!.Token);
            lock (activityLock) pendingActivity!.Flush(utc, local, Queue);
            if (utc < nextDigest) return;
            nextDigest = utc.AddSeconds(60);
            void Digest(bool weekly)
            {
                if (!p.Due(local, weekly, weekly ? character.LastWeeklySummary : character.LastDailySummary)) return;
                var source = PluginInterface.GetIpcSubscriber<int, string>("Sentinel.SentinelHub.Totals.v1");
                if (!source.HasFunction) return;
                var text = p.Totals(local, weekly, source.InvokeFunc(weekly ? 7 : 1));
                if (text == null || !Queue(text)) return;
                if (weekly) character.LastWeeklySummary = ActivityPolicy.DayKey(local);
                else character.LastDailySummary = ActivityPolicy.DayKey(local);
                SaveConfiguration();
            }
            Digest(false);
            Digest(true);
        }
        catch
        {
            // An unavailable peer must never disable or change normal chat routing.
            StopActivity();
            nextDigest = utc.AddMinutes(1);
        }
    }
}
