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

    // WxPy / W x P y — W# and P# may be joined by any short run of punctuation, spaces or symbols
    // (up to 6 non-alphanumeric characters): "W21 P30", "W21-P30", "W21|P30", "W21, P30", "W21 ★ P30",
    // bullet glyphs (・ • ·) and FFXIV's own icon characters. Letters and digits are NOT allowed in
    // between, so unrelated text can't be stitched into an address. Space after [Pp] allowed for "p 24".
    // Does NOT match APT (apartment), handled by skip check below.
    [GeneratedRegex(@"[Ww](\d{1,2})[^\p{L}\p{N}]{0,6}[Pp]\s*(\d{1,3})", RegexOptions.None)]
    private static partial Regex WardPlotCompact();

    // "Ward X Plot Y" prose format — any short run of punctuation/spaces between the ward number
    // and "Plot" ("Ward 21, Plot 30", "Ward 21 | Plot 30"), but no letters or digits.
    [GeneratedRegex(@"\bWard\s+(\d{1,2})[^\p{L}\p{N}]{1,6}Plot\s+(\d{1,3})\b", RegexOptions.IgnoreCase)]
    private static partial Regex WardPlotProse();

    // Two adjacent 1-2 digit numbers separated only by non-alphanumeric characters.
    // Used as a last-resort fallback when district is found but no W/P prefix is present
    // (e.g. "GOB 11, 35" or "Goblet Ward 11, Plot 35" after prose fails).
    [GeneratedRegex(@"(?<!\d)(\d{1,2})[^A-Za-z0-9]+(\d{1,2})(?!\d)")]
    private static partial Regex TwoAdjacentNumbers();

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
        // Track match end position so the bare-numbers fallback can search after it.
        // Try external (Firestore) abbreviations first, then hardcoded fallbacks.
        int districtMatchEnd = -1;

        if (externalDistrictAbbreviations != null)
        {
            foreach (var (alias, canonical) in externalDistrictAbbreviations)
            {
                var pattern = $@"(?<![A-Za-z]){Regex.Escape(alias)}(?![A-Za-z])";
                var dm = Regex.Match(description, pattern, RegexOptions.IgnoreCase);
                if (dm.Success)
                {
                    result.District = canonical;
                    districtMatchEnd = dm.Index + dm.Length;
                    break;
                }
            }
        }

        if (result.District == null)
        {
            foreach (var (alias, canonical) in DistrictMap)
            {
                var pattern = $@"(?<![A-Za-z]){Regex.Escape(alias)}(?![A-Za-z])";
                var dm = Regex.Match(description, pattern, RegexOptions.IgnoreCase);
                if (dm.Success)
                {
                    result.District = canonical;
                    districtMatchEnd = dm.Index + dm.Length;
                    break;
                }
            }
        }

        // --- Ward + Plot fallback: bare numbers after district (e.g. "GOB 11, 35") ---
        // Only fires when district was found but the standard W#P# regexes didn't match.
        if (result.District != null && (!result.Ward.HasValue || !result.Plot.HasValue) && districtMatchEnd >= 0)
        {
            var afterDistrict = description.Substring(districtMatchEnd);
            foreach (Match tm in TwoAdjacentNumbers().Matches(afterDistrict))
            {
                if (!int.TryParse(tm.Groups[1].Value, out var tw) ||
                    !int.TryParse(tm.Groups[2].Value, out var tp)) continue;
                if (tw >= 1 && tw <= 30 && tp >= 1 && tp <= 60)
                {
                    result.Ward = tw;
                    result.Plot = tp;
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
