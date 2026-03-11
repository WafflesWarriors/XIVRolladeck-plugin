using System.Collections.Generic;

namespace XIVRolladeck.Types;

public static class RegionData
{
    public static readonly Dictionary<string, Dictionary<string, List<string>>> Regions =
        new()
        {
            ["NA"] = new()
            {
                ["Aether"] = new() { "Adamantoise", "Cactuar", "Faerie", "Gilgamesh", "Jenova", "Midgardsormr", "Sargatanas", "Siren" },
                ["Primal"] = new() { "Behemoth", "Excalibur", "Exodus", "Famfrit", "Hyperion", "Lamia", "Leviathan", "Ultros" },
                ["Crystal"] = new() { "Balmung", "Brynhildr", "Coeurl", "Diabolos", "Goblin", "Malboro", "Mateus", "Zalera" },
                ["Dynamis"] = new() { "Cuchulainn", "Golem", "Halicarnassus", "Kraken", "Maduin", "Marilith", "Rafflesia", "Seraph" }
            },

            ["EU"] = new()
            {
                ["Chaos"] = new() { "Cerberus", "Louisoix", "Moogle", "Omega", "Ragnarok", "Spriggan" },
                ["Light"] = new() { "Lich", "Odin", "Phoenix", "Shiva", "Twintania", "Zodiark" }
            },

            ["JP"] = new()
            {
                ["Elemental"] = new() { "Aegis", "Atomos", "Carbuncle", "Garuda", "Gungnir", "Kujata", "Ramuh", "Tonberry", "Typhon", "Unicorn" },
                ["Gaia"] = new() { "Alexander", "Bahamut", "Durandal", "Fenrir", "Ifrit", "Ridill", "Tiamat", "Ultima", "Valefor", "Yojimbo", "Zeromus" },
                ["Mana"] = new() { "Anima", "Asura", "Chocobo", "Hades", "Ixion", "Masamune", "Pandaemonium", "Shinryu", "Titan" }
            },

            ["OCE"] = new()
            {
                ["Materia"] = new() { "Bismarck", "Ravana", "Sephirot", "Sophia", "Zurvan" }
            }
        };
}
