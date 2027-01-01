using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using GrandStrategy.Sim.Core.Governance;

namespace GrandStrategy.GodotClient.Governance;

public static class GovernanceLocaleLoader
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static GovernanceLocale Load(string countryCode)
    {
        var upper = countryCode.ToUpperInvariant();
        string? json = TryReadFromDisk(upper);
        if (!string.IsNullOrWhiteSpace(json))
        {
            var parsed = JsonSerializer.Deserialize<GovernanceLocale>(json, JsonOpts);
            if (parsed != null) return parsed;
        }
        return BuildFallback(upper);
    }

    private static string? TryReadFromDisk(string code)
    {
        try
        {
            var resRoot = ProjectSettings.GlobalizePath("res://");
            var candidate = Path.GetFullPath(Path.Combine(resRoot, "..", "Sim.Data", "governance", $"{code}.json"));
            if (File.Exists(candidate))
                return File.ReadAllText(candidate);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"GovernanceLocaleLoader fallback ({code}): {ex.Message}");
        }
        return null;
    }

    private static GovernanceLocale BuildFallback(string code) => new()
    {
        CountryCode = code,
        RegimeType = RegimeType.AbsoluteMonarchy,
        MergeExecutiveCards = false,
        CapitalFocus = "Başkent",
        ProvinceLabelSingular = "Eyalet",
        Tabs = new()
        {
            ["government"] = "Hükümet",
            ["factions"] = "Zümreler",
            ["laws"] = "Kanunlar",
            ["institutions"] = "Kurumlar",
            ["provinces"] = "Taşra",
            ["decisions"] = "Kararlar",
            ["characters"] = "Karakterler"
        },
        ExecutiveTitles = new()
        {
            ["headOfState"] = "Devlet Başkanı",
            ["headOfGovernment"] = "Hükümet Başkanı"
        }
    };
}
