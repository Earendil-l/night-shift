using System;
using Nobet.Core.Stats;

// Plain data-transfer objects that mirror the JSON content files.
// Field names are lowercase so any JSON serializer (Unity's JsonUtility, System.Text.Json, ...)
// can fill them. The core never parses JSON itself: the host (Unity, a web API, tests) does,
// which keeps this assembly free of engine dependencies.
namespace Nobet.Core.Content
{
    [Serializable]
    public class StatsDef
    {
        // Güç, Hız, Zeka, Konuşma, Dayanıklılık
        public int force, speed, intellect, charisma, grit;

        public StatBlock ToBlock() => new StatBlock(force, speed, intellect, charisma, grit);
    }

    [Serializable]
    public class HeroDef
    {
        public string id;
        public string name;
        public string codename;
        public string role;
        public string bio;
        public string portrait;
        public string color;
        public string trait;
        public StatsDef stats;
        /// <summary>Super mode (after 3 successes in a row): name, text and stat bonus.</summary>
        public string superName;
        public string superDescription;
        public StatsDef superStats;
    }

    [Serializable]
    public class HeroRosterDef
    {
        public HeroDef[] heroes;
    }

    [Serializable]
    public class DisruptionOptionDef
    {
        public string text;
        public string stat;
        public int threshold;
        public int successBonus;
        public int failPenalty;
        public bool injuryOnFail;
        public string successText;
        public string failText;
    }

    [Serializable]
    public class DisruptionDef
    {
        public string text;
        public DisruptionOptionDef[] options;
    }

    [Serializable]
    public class ConditionalDef
    {
        public string flag;
        /// <summary>If true the modifier applies when the flag is NOT set.</summary>
        public bool whenMissing;
        public int requirementDelta;
        public string briefingNote;
    }

    [Serializable]
    public class MissionDef
    {
        public string id;
        public string title;
        public string location;
        public string briefing;
        /// <summary>Map position in WGS84 degrees. The core only stores it; the host decides how to draw it.</summary>
        public float lat;
        public float lon;
        public int slots;
        public int chanceCap;
        public int xpSuccess;
        public int xpFail;
        public StatsDef requirements;
        public string successText;
        public string failText;
        public string successFlag;
        public string failFlag;
        public string next;
        public ConditionalDef[] conditionals;
        public DisruptionDef disruption;
    }

    [Serializable]
    public class CampaignDef
    {
        public string title;
        public string intro;
        public string firstMission;
        public string hqName;
        public float hqLat;
        public float hqLon;
        public int startHour;
        public string endingGood;
        public string endingMixed;
        public string endingBad;
        public MissionDef[] missions;
    }
}
