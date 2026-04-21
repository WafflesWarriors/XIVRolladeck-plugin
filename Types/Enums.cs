using System;
using System.Collections.Generic;
using System.Text;

namespace XIVRolladeck.Types;

public enum DjSortMode { Random, ViewerCount, Alphabetical, DataCenter, Proximity }

public enum WatchMode { InGame, RolladeckPage, Twitch }

public enum ViewMode { Card, Compact }

public enum DataCenter
{
    Aether,
    Primal,
    Crystal,
    Dynamis,
    Chaos,
    Light,
    Elemental,
    Gaia,
    Mana,
    Meteor,
    Materia
}

public enum World
{
    // Aether
    Adamantoise,
    Cactuar,
    Faerie,
    Gilgamesh,
    Jenova,
    Midgardsormr,
    Sargatanas,
    Siren,

    // Primal
    Behemoth,
    Excalibur,
    Exodus,
    Famfrit,
    Hyperion,
    Lamia,
    Leviathan,
    Ultros,

    // Crystal
    Balmung,
    Brynhildr,
    Coeurl,
    Diabolos,
    Goblin,
    Malboro,
    Mateus,
    Zalera,

    // Dynamis
    Cuchulainn,
    Golem,
    Halicarnassus,
    Kraken,
    Maduin,
    Marilith,
    Rafflesia,
    Seraph,

    // Chaos
    Cerberus,
    Louisoix,
    Moogle,
    Omega,
    Phantom,
    Ragnarok,
    Sagittarius,
    Spriggan,

    // Light
    Alpha,
    Lich,
    Odin,
    Phoenix,
    Raiden,
    Shiva,
    Twintania,
    Zodiark,

    // Elemental
    Aegis,
    Atomos,
    Carbuncle,
    Garuda,
    Gungnir,
    Kujata,
    Tonberry,
    Typhon,
    
    // Gaia
    Alexander,
    Bahamut,
    Durandal,
    Fenrir,
    Ifrit,
    Ridill,
    Tiamat,
    Ultima,
    
    // Mana
    Anima,
    Asura,
    Chocobo,
    Hades,
    Ixion,
    Masamune,
    Pandaemonium,
    Titan,

    // Meteor
    Belias,
    Mandragora,
    Ramuh,
    Shinryu,
    Unicorn,
    Valefor,
    Yojimbo,
    Zeromus,

    //Materia
    Bismarck,
    Ravana,
    Sephirot,
    Sophia,
    Zurvan
}

public enum HousingZone : uint 
{ 
    Mist = 339,
    LavenderBeds = 340,
    Goblet = 341,
    Shirogane = 641,
    Empyreum = 979
}

public enum Subdivision : byte
{
    Main = 0,
    Sub = 1
}

public enum ResidenceType
{
    House,
    Apartment
}


