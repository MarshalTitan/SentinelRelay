namespace SentinelRelay.Core;

internal static class HubSummary
{
    // Never pass the profile, endpoint or chat messages into summary formatting.
    internal static string Format(bool configured, bool paused, int channels)
    {
        var status = paused ? "Relay paused" : configured ? "Webhook configured" : "No webhook";
        return $"{status}\n{Math.Max(0, channels)} inbound {(channels == 1 ? "channel" : "channels")}";
    }
}
