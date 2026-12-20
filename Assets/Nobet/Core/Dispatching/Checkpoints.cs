using System;
using System.Linq;
using Nobet.Core.Heroes;
using Nobet.Core.Stats;
namespace Nobet.Core.Dispatching
{
    [Serializable] public sealed class HeroProgress {
        public string id,condition;public int[] stats;public int xp,stress,streak,remaining,points;
    }
    [Serializable] public sealed class CompletedProgress {
        public string mission;public bool success;public int roll,chance;
    }
    [Serializable] public sealed class SynergyProgress { public string a,b;public int count; }
    [Serializable] public sealed class GameCheckpoint {
        public int version=1;public string nextMission;public HeroProgress[] heroes;
        public CompletedProgress[] completed;public string[] flags;public int coffee;public bool rewind;
        public SynergyProgress[] synergies;
    }
}
