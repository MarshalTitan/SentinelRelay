using SentinelCore.UI;

namespace SentinelRelay;

// Keep UI settings outside the standalone relay policy and migration assembly.
public sealed partial class Configuration
{
    public ObsidianOptions Design { get; set; } = new();
}
