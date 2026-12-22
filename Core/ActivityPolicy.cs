using System.Text.Json;

namespace SentinelRelay.Core;

[Flags]
public enum ActivityCategory
{
    Daily = 1,
    Weekly = 2,
    Achievement = 4,
    Production = 8,
    Hunts = 16,
    Farms = 32,
    Maps = 64,
    Errors = 128,
    Inventory = 256,
}

// Only the active character can grant this permission. It is intentionally
// separate from chat permissions, webhooks, and portable UI preference backups.
public sealed record ActivityPolicy
{
    public bool Enabled { get; init; }
    public ActivityCategory Categories { get; init; }
    public bool Quiet { get; init; }
    public int QuietStart { get; init; } = 22;
    public int QuietEnd { get; init; } = 8;
    public int SummaryHour { get; init; } = 21;
    public DayOfWeek WeeklyDay { get; init; } = DayOfWeek.Sunday;
    public bool Lines { get; init; }
    public bool Stamp { get; init; }
    public bool HideZero { get; init; } = true;
    public int IdleMinutes { get; init; } = 5;

    public bool Valid => QuietStart is >= 0 and <= 23 && QuietEnd is >= 0 and <= 23
        && SummaryHour is >= 0 and <= 23 && Enum.IsDefined(WeeklyDay)
        && (int)Categories is >= 0 and <= 511 && IdleMinutes is >= 1 and <= 30;

    public bool QuietAt(DateTime now) => Quiet && (QuietStart < QuietEnd
        ? now.Hour >= QuietStart && now.Hour < QuietEnd
        : now.Hour >= QuietStart || now.Hour < QuietEnd);

    public bool Allowed(DateTime now) => Valid && Enabled && Categories != 0 && !QuietAt(now);

    public bool Selected(ActivityCategory which) => (Categories & which) != 0;

    public static int DayKey(DateTime now) => now.Year * 10000 + now.Month * 100 + now.Day;

    // At most one daily/weekly enqueue for the local calendar date, including
    // across a plugin reload or a backwards clock correction.
    public bool Due(DateTime now, bool weekly, int lastDate) =>
        Allowed(now) && Selected(weekly ? ActivityCategory.Weekly : ActivityCategory.Daily)
        && (!weekly || now.DayOfWeek == WeeklyDay) && now.Hour >= SummaryHour && DayKey(now) > lastDate;

    public string? Totals(DateTime now, bool weekly, string? json)
    {
        if (!Allowed(now) || !Selected(weekly ? ActivityCategory.Weekly : ActivityCategory.Daily)
            || json is not { Length: > 1 and <= 2048 }) return null;
        try
        {
            using var doc = JsonDocument.Parse(json, new() { MaxDepth = 2 });
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
            List<string> stats = [];
            bool seen = false;
            foreach (var field in new[] { "Minutes", "Duties", "Deaths", "Crafts", "Leves", "Hunts", "Achievements", "Workflows" })
            {
                if (!doc.RootElement.TryGetProperty(field, out var part) || part.ValueKind != JsonValueKind.Number
                    || !part.TryGetInt32(out var count) || count < 0 || count > 10_000_000) continue;
                if (count > 0) seen = true;
                if (!HideZero || count > 0) stats.Add($"{field} {count}");
            }
            return seen ? Format(now, weekly ? "Last 7 days" : "Today", stats) : null;
        }
        catch (JsonException) { return null; }
    }

    public string Format(DateTime now, string heading, IEnumerable<string> fields)
    {
        var stamp = Stamp ? now.ToString(" · yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) : "";
        var sep = Lines ? "\n" : " · ";
        return $"**Sentinel · {heading}{stamp}**" + sep + string.Join(sep, fields);
    }
}

internal enum Observation
{
    Milestone, Order, A, S, Clear, Map, RemoveMap, Error, LowStock, EndHunt, EndFarm, EndMap,
}

// A session is an in-memory batch of observations from code-only signals.
// No client ID, free-form debug string or chat text enters this class.
internal sealed class ActivityBatch(ActivityPolicy policy)
{
    private sealed class Group
    {
        public readonly Dictionary<Observation, int> Counts = [];
        public DateTime First, Last;
        public bool Closed;
        public string? Previous;
        public DateTime Sent;
    }

    private readonly Dictionary<ActivityCategory, Group> groups = [];
    private readonly Dictionary<(Observation, int), DateTime> last = [];

    public void Add(Observation topic, int source, DateTime utc)
    {
        ActivityCategory key = topic switch
        {
            Observation.Milestone => ActivityCategory.Achievement,
            Observation.Order => ActivityCategory.Production,
            Observation.A or Observation.S or Observation.EndHunt => ActivityCategory.Hunts,
            Observation.Clear or Observation.EndFarm => ActivityCategory.Farms,
            Observation.Map or Observation.RemoveMap or Observation.EndMap => ActivityCategory.Maps,
            Observation.LowStock => ActivityCategory.Inventory,
            Observation.Error => ActivityCategory.Errors,
            _ => 0,
        };
        if (key == 0 || !policy.Enabled || !policy.Selected(key) || source is < 1 or > 100) return;
        if (!groups.TryGetValue(key, out var g)) groups[key] = g = new();
        if (topic is Observation.EndHunt or Observation.EndFarm or Observation.EndMap)
        {
            if (g.Counts.Count != 0) g.Closed = true;
            return;
        }
        if (topic == Observation.RemoveMap)
        {
            if (g.Counts.GetValueOrDefault(Observation.Map) > 0) g.Counts[Observation.Map]--;
            return;
        }

        // A single low-stock or error condition can fire every framework update.
        // Keep separate sources distinct. Multiple real mark credits may arrive together.
        if (topic is Observation.Error or Observation.LowStock or Observation.Order or Observation.Milestone)
        {
            int interval = topic is Observation.LowStock or Observation.Error ? 120 : 1;
            if (last.TryGetValue((topic, source), out var prev) && (utc - prev).TotalSeconds < interval) return;
            last[(topic, source)] = utc;
        }
        if (g.Counts.Count == 0) g.First = utc;
        g.Last = utc;
        g.Counts[topic] = Math.Min(1_000_000, g.Counts.GetValueOrDefault(topic) + 1);
    }

    public void Flush(DateTime utc, DateTime local, Func<string, bool> enqueue)
    {
        if (!policy.Allowed(local)) { groups.Clear(); last.Clear(); return; }
        foreach (var (category, g) in groups)
        {
            if (g.Counts.Count == 0) continue;
            bool session = category is ActivityCategory.Hunts or ActivityCategory.Farms or ActivityCategory.Maps;
            if (!g.Closed && (utc - g.Last).TotalSeconds < (session ? policy.IdleMinutes * 60 : 5)
                && (utc - g.First).TotalSeconds < (session ? 1800 : 30)) continue;
            var lines = new List<string>();
            foreach (var (topic, count) in g.Counts.OrderBy(x => x.Key))
            {
                if (count <= 0) continue;
                var label = topic switch
                {
                    Observation.Milestone => "Milestones",
                    Observation.Order => "Completed orders",
                    Observation.A => "Confirmed A ranks",
                    Observation.S => "Confirmed S ranks",
                    Observation.Clear => "Duty clears",
                    Observation.Map => "Maps logged",
                    Observation.LowStock => "Low stock warnings",
                    _ => "Workflow errors",
                };
                lines.Add($"{label} {count}");
            }
            if (session && lines.Count > 0) lines.Add($"Observed span {Math.Ceiling((g.Last - g.First).TotalMinutes)} min");
            var fingerprint = string.Join("/", lines);
            if (lines.Count > 0 && (g.Previous != fingerprint || (utc - g.Sent).TotalSeconds >= 30))
            {
                if (!enqueue(policy.Format(local, category.ToString(), lines))) continue;
                g.Previous = fingerprint;
                g.Sent = utc;
            }
            g.Counts.Clear();
            g.Closed = false;
        }
    }
}
