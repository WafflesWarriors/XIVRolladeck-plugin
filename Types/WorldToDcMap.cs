using System;
using System.Collections.Generic;

namespace XIVRolladeck.Types;

public static class WorldToDcMap
{
    public static readonly Dictionary<string, string> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        // Aether
        ["Adamantoise"] = "Aether",
        ["Cactuar"] = "Aether",
        ["Faerie"] = "Aether",
        ["Gilgamesh"] = "Aether",
        ["Jenova"] = "Aether",
        ["Midgardsormr"] = "Aether",
        ["Sargatanas"] = "Aether",
        ["Siren"] = "Aether",

        // Primal
        ["Behemoth"] = "Primal",
        ["Excalibur"] = "Primal",
        ["Exodus"] = "Primal",
        ["Famfrit"] = "Primal",
        ["Hyperion"] = "Primal",
        ["Lamia"] = "Primal",
        ["Leviathan"] = "Primal",
        ["Ultros"] = "Primal",

        // Crystal
        ["Balmung"] = "Crystal",
        ["Brynhildr"] = "Crystal",
        ["Coeurl"] = "Crystal",
        ["Diabolos"] = "Crystal",
        ["Goblin"] = "Crystal",
        ["Malboro"] = "Crystal",
        ["Mateus"] = "Crystal",
        ["Zalera"] = "Crystal",

        // Dynamis
        ["Cuchulainn"] = "Dynamis",
        ["Golem"] = "Dynamis",
        ["Halicarnassus"] = "Dynamis",
        ["Kraken"] = "Dynamis",
        ["Maduin"] = "Dynamis",
        ["Marilith"] = "Dynamis",
        ["Rafflesia"] = "Dynamis",
        ["Seraph"] = "Dynamis",

        // Chaos
        ["Cerberus"] = "Chaos",
        ["Louisoix"] = "Chaos",
        ["Moogle"] = "Chaos",
        ["Omega"] = "Chaos",
        ["Phantom"] = "Chaos",
        ["Ragnarok"] = "Chaos",
        ["Sagittarius"] = "Chaos",
        ["Spriggan"] = "Chaos",

        // Light
        ["Alpha"] = "Light",
        ["Lich"] = "Light",
        ["Odin"] = "Light",
        ["Phoenix"] = "Light",
        ["Raiden"] = "Light",
        ["Shiva"] = "Light",
        ["Twintania"] = "Light",
        ["Zodiark"] = "Light",

        // Elemental
        ["Aegis"] = "Elemental",
        ["Atomos"] = "Elemental",
        ["Carbuncle"] = "Elemental",
        ["Garuda"] = "Elemental",
        ["Gungnir"] = "Elemental",
        ["Kujata"] = "Elemental",
        ["Tonberry"] = "Elemental",
        ["Typhon"] = "Elemental",

        // Gaia
        ["Alexander"] = "Gaia",
        ["Bahamut"] = "Gaia",
        ["Durandal"] = "Gaia",
        ["Fenrir"] = "Gaia",
        ["Ifrit"] = "Gaia",
        ["Ridill"] = "Gaia",
        ["Tiamat"] = "Gaia",
        ["Ultima"] = "Gaia",

        // Mana
        ["Anima"] = "Mana",
        ["Asura"] = "Mana",
        ["Chocobo"] = "Mana",
        ["Hades"] = "Mana",
        ["Ixion"] = "Mana",
        ["Masamune"] = "Mana",
        ["Pandaemonium"] = "Mana",
        ["Titan"] = "Mana",

        // Meteor
        ["Belias"] = "Meteor",
        ["Mandragora"] = "Meteor",
        ["Ramuh"] = "Meteor",
        ["Shinryu"] = "Meteor",
        ["Unicorn"] = "Meteor",
        ["Valefor"] = "Meteor",
        ["Yojimbo"] = "Meteor",
        ["Zeromus"] = "Meteor",

        // Materia
        ["Bismarck"] = "Materia",
        ["Ravana"] = "Materia",
        ["Sephirot"] = "Materia",
        ["Sophia"] = "Materia",
        ["Zurvan"] = "Materia",
    };
}
