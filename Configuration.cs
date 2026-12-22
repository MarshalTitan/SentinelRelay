using Dalamud.Configuration;
using SentinelRelay.Models;

namespace SentinelRelay;

public sealed partial class Configuration : IPluginConfiguration
{
    public const int CurrentVersion = 5;
    public const int ClassicTheme = 0;
    public const int SentinelModernTheme = 1;
    public const int ObsidianTheme = 2;

    public int Version { get; set; } = CurrentVersion;

    // Keep Classic as the legacy deserialization fallback. Only a fresh install opts into Obsidian.
    public int ConfigurationTheme { get; set; } = ClassicTheme;

    // Custom Modern header state. Classic keeps Dalamud's native window behavior.
    public float WindowOpacity { get; set; } = 1f;

    public bool ModernWindowCollapsed { get; set; }

    public float ModernExpandedWidth { get; set; }

    public float ModernExpandedHeight { get; set; }

    public Dictionary<string, CharacterProfile> CharacterProfiles { get; set; } = new(StringComparer.Ordinal);

    public bool ShowPrivacyWarning { get; set; } = true;

    public bool NormalizeAndMigrate()
    {
        var changed = false;

        if (Version < CurrentVersion)
        {
            ConfigurationTheme = ClassicTheme;
            Version = CurrentVersion;
            changed = true;
        }

        if (ConfigurationTheme is not ClassicTheme and not SentinelModernTheme and not ObsidianTheme)
        {
            ConfigurationTheme = ClassicTheme;
            changed = true;
        }

        CharacterProfiles ??= new Dictionary<string, CharacterProfile>(StringComparer.Ordinal);
        foreach (var profile in CharacterProfiles.Values)
        {
            profile.EnabledInboundChannels ??= [];
            profile.EnabledOutboundChannels ??= [];
            profile.Keywords ??= [];
            if (profile.Activity is not { Valid: true })
            {
                profile.Activity = new();
                changed = true;
            }
        }

        return changed;
    }

    public CharacterProfile GetOrCreateProfile(string characterKey, string characterName, string homeWorld)
    {
        if (!CharacterProfiles.TryGetValue(characterKey, out var profile))
        {
            profile = new CharacterProfile
            {
                CharacterKey = characterKey,
                CharacterName = characterName,
                HomeWorld = homeWorld,
            };
            CharacterProfiles[characterKey] = profile;
        }

        profile.CharacterName = characterName;
        profile.HomeWorld = homeWorld;
        profile.EnabledInboundChannels ??= [];
        profile.EnabledOutboundChannels ??= [];
        profile.Keywords ??= [];
        return profile;
    }
}
