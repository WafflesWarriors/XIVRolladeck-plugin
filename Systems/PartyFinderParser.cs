using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using XIVRolladeck.Types;

namespace XIVRolladeck.Systems;

public static partial class PartyFinderParser
{
    private static readonly Dictionary<string, string> ServerDatacenterMap = new(StringComparer.OrdinalIgnoreCase)
    {
        // NA — Aether
        { "Adamantoise", "Aether" }, { "Cactuar",  "Aether" }, { "Faerie",  "Aether" },
        { "Gilgamesh",   "Aether" }, { "Jenova",   "Aether" }, { "Midgardsormr", "Aether" },
        { "Sargatanas",  "Aether" }, { "Siren",    "Aether" },
        // NA — Crystal
        { "Balmung",  "Crystal" }, { "Brynhildr", "Crystal" }, { "Coeurl",  "Crystal" },
        { "Diabolos", "Crystal" }, { "Goblin",    "Crystal" }, { "Malboro", "Crystal" },
        { "Mateus",   "Crystal" }, { "Zalera",    "Crystal" },
        // NA — Primal
        { "Behemoth",  "Primal" }, { "Excalibur", "Primal" }, { "Exodus",    "Primal" },
        { "Famfrit",   "Primal" }, { "Hyperion",  "Primal" }, { "Lamia",     "Primal" },
        { "Leviathan", "Primal" }, { "Ultros",    "Primal" },
        // NA — Dynamis
        { "Halicarnassus", "Dynamis" }, { "Maduin",    "Dynamis" }, { "Marilith",  "Dynamis" },
        { "Seraph",        "Dynamis" }, { "Cuchulainn","Dynamis" }, { "Golem",     "Dynamis" },
        { "Kraken",        "Dynamis" }, { "Rafflesia", "Dynamis" },
        // EU — Chaos
        { "Cerberus",   "Chaos" }, { "Louisoix", "Chaos" }, { "Moogle",     "Chaos" },
        { "Omega",      "Chaos" }, { "Phantom",  "Chaos" }, { "Ragnarok",   "Chaos" },
        { "Sagittarius","Chaos" }, { "Spriggan", "Chaos" },
        // EU — Light
        { "Alpha",    "Light" }, { "Lich",   "Light" }, { "Odin",     "Light" },
        { "Phoenix",  "Light" }, { "Raiden", "Light" }, { "Shiva",    "Light" },
        { "Twintania","Light" }, { "Zodiark","Light" },
        // JP — Elemental
        { "Aegis",    "Elemental" }, { "Atomos",   "Elemental" }, { "Carbuncle", "Elemental" },
        { "Garuda",   "Elemental" }, { "Gungnir",  "Elemental" }, { "Kujata",    "Elemental" },
        { "Tonberry", "Elemental" }, { "Typhon",   "Elemental" },
        // JP — Gaia
        { "Alexander", "Gaia" }, { "Bahamut", "Gaia" }, { "Durandal", "Gaia" },
        { "Fenrir",    "Gaia" }, { "Ifrit",   "Gaia" }, { "Ridill",   "Gaia" },
        { "Tiamat",    "Gaia" }, { "Ultima",  "Gaia" },
        // JP — Mana
        { "Anima",        "Mana" }, { "Asura",       "Mana" }, { "Chocobo",      "Mana" },
        { "Hades",        "Mana" }, { "Ixion",       "Mana" }, { "Masamune",     "Mana" },
        { "Pandaemonium", "Mana" }, { "Titan",       "Mana" },
        // JP — Meteor
        { "Belias",    "Meteor" }, { "Mandragora", "Meteor" }, { "Ramuh",   "Meteor" },
        { "Shinryu",   "Meteor" }, { "Unicorn",    "Meteor" }, { "Valefor", "Meteor" },
        { "Yojimbo",   "Meteor" }, { "Zeromus",    "Meteor" },
        // OCE — Materia
        { "Bismarck", "Materia" }, { "Ravana",  "Materia" }, { "Sephirot", "Materia" },
        { "Sophia",   "Materia" }, { "Zurvan",  "Materia" },
    };

    // Common server abbreviations used in PF → canonical server name.
    // Only used when the canonical name exists in the venue directory's knownServers.
    private static readonly (string Abbrev, string Canonical)[] ServerAbbreviations =
    [
        ("Sagi",  "Sagittarius"),
        ("Louis", "Louisoix"),
        ("Cerb",  "Cerberus"),
        ("Twint", "Twintania"),
        ("Behe",  "Behemoth"),
        ("Gils",  "Gilgamesh"),
    ];

    // Ordered: multi-word entries first to avoid "LB" matching inside a longer token,
    // then abbreviations, then full names. Values are canonical district strings from Firestore.
    private static readonly (string Alias, string Canonical)[] DistrictMap =
    [
        ("Lavender Beds", "Lavender Beds"),
        ("The Goblet",    "Goblet"),
        ("Shirogane",     "Shirogane"),
        ("Empyreum",      "Empyreum"),
        ("Goblet",        "Goblet"),
        ("Mist",          "Mist"),
        ("Shiro",         "Shirogane"),
        ("Empy",          "Empyreum"),
        ("LB",            "Lavender Beds"),
        ("Gob",           "Goblet"),
        ("EM",            "Empyreum"),
    ];

    // WxPy / W x P y — does NOT match APT (apartment), handled by skip check below
    [GeneratedRegex(@"[Ww](\d{1,2})\s*[Pp](\d{1,3})", RegexOptions.None)]
    private static partial Regex WardPlotCompact();

    // "Ward X Plot Y" prose format
    [GeneratedRegex(@"\bWard\s+(\d{1,2})\s+Plot\s+(\d{1,3})\b", RegexOptions.IgnoreCase)]
    private static partial Regex WardPlotProse();

    [GeneratedRegex(@"\bAPT\b", RegexOptions.IgnoreCase)]
    private static partial Regex HasApartment();

    // Matches common "open right now" signals used in FFXIV venue PF posts.
    // \bnow\b catches "NOW♥", "Open Now", etc. \bopen\b catches "★OPEN", "OPEN!", etc.
    [GeneratedRegex(@"\bnow\b|\bopen\b", RegexOptions.IgnoreCase)]
    private static partial Regex OpenNowSignal();

    public static bool DetectOpenNow(string description) =>
        !string.IsNullOrWhiteSpace(description) && OpenNowSignal().IsMatch(description);

    /// <summary>
    /// Attempts to parse a housing venue address from a raw PF description string.
    /// Returns false if the text contains no recognisable housing address,
    /// or if the listing is for an apartment (excluded by design).
    /// External abbreviation dicts (from apiParsingRules) are tried before the
    /// hardcoded fallbacks so that Firestore updates propagate without a plugin update.
    /// </summary>
    public static bool TryParse(
        string description,
        IReadOnlyCollection<string> knownServers,
        IReadOnlyDictionary<string, string>? externalServerAbbreviations,
        IReadOnlyDictionary<string, string>? externalDistrictAbbreviations,
        out ParsedPFAddress result)
    {
        result = new ParsedPFAddress();

        if (string.IsNullOrWhiteSpace(description))
            return false;

        // Apartments are out of scope
        if (HasApartment().IsMatch(description))
            return false;

        // --- Ward + Plot ---
        var m = WardPlotCompact().Match(description);
        if (!m.Success)
            m = WardPlotProse().Match(description);

        if (!m.Success ||
            !int.TryParse(m.Groups[1].Value, out var ward) ||
            !int.TryParse(m.Groups[2].Value, out var plot))
            return false;

        result.Ward = ward;
        result.Plot = plot;

        // --- District ---
        // Try external (Firestore) abbreviations first, then hardcoded fallbacks.
        if (externalDistrictAbbreviations != null)
        {
            foreach (var (alias, canonical) in externalDistrictAbbreviations)
            {
                var pattern = $@"(?<![A-Za-z]){Regex.Escape(alias)}(?![A-Za-z])";
                if (Regex.IsMatch(description, pattern, RegexOptions.IgnoreCase))
                {
                    result.District = canonical;
                    break;
                }
            }
        }

        if (result.District == null)
        {
            foreach (var (alias, canonical) in DistrictMap)
            {
                var pattern = $@"(?<![A-Za-z]){Regex.Escape(alias)}(?![A-Za-z])";
                if (Regex.IsMatch(description, pattern, RegexOptions.IgnoreCase))
                {
                    result.District = canonical;
                    break;
                }
            }
        }

        // --- Server ---
        // Try external abbreviations first (Levi → Leviathan, Cuchu → Cuchulainn, etc.)
        if (externalServerAbbreviations != null)
        {
            foreach (var (abbrev, canonical) in externalServerAbbreviations)
            {
                if (!knownServers.Any(s => string.Equals(s, canonical, StringComparison.OrdinalIgnoreCase))) continue;
                var pattern = $@"(?<![A-Za-z]){Regex.Escape(abbrev)}(?![A-Za-z])";
                if (Regex.IsMatch(description, pattern, RegexOptions.IgnoreCase))
                {
                    result.Server = canonical;
                    break;
                }
            }
        }

        // Fall back to hardcoded abbreviations
        if (result.Server == null)
        {
            foreach (var (abbrev, canonical) in ServerAbbreviations)
            {
                if (!knownServers.Any(s => string.Equals(s, canonical, StringComparison.OrdinalIgnoreCase))) continue;
                var pattern = $@"(?<![A-Za-z]){Regex.Escape(abbrev)}(?![A-Za-z])";
                if (Regex.IsMatch(description, pattern, RegexOptions.IgnoreCase))
                {
                    result.Server = canonical;
                    break;
                }
            }
        }

        // Then try full server names
        if (result.Server == null)
        {
            foreach (var server in knownServers)
            {
                var pattern = $@"(?<![A-Za-z]){Regex.Escape(server)}(?![A-Za-z])";
                if (Regex.IsMatch(description, pattern, RegexOptions.IgnoreCase))
                {
                    result.Server = server;
                    break;
                }
            }
        }

        if (result.Server != null && ServerDatacenterMap.TryGetValue(result.Server, out var dc))
            result.Datacenter = dc;

        // We need at minimum district + ward + plot to be useful
        return result.District != null && result.Ward.HasValue && result.Plot.HasValue;
    }
}
