using System;
using System.Collections.Generic;
using System.Linq;
using Nobet.Core.Heroes;
using Nobet.Core.Missions;
using Nobet.Core.Stats;

namespace Nobet.Core.Dispatching
{
    /// <summary>Source of randomness, injected so tests can force outcomes.</summary>
    public interface IRandomSource
    {
        /// <summary>Uniform integer in [1, 100].</summary>
        int Roll100();
    }

    public sealed class SystemRandomSource : IRandomSource
    {
        private readonly Random random;
        public SystemRandomSource(int? seed = null) { random = seed.HasValue ? new Random(seed.Value) : new Random(); }
        public int Roll100() => random.Next(1, 101);
    }

    /// <summary>STRATEGY: how individual hero stats combine into one team value.</summary>
    public interface ITeamStatAggregator
    {
        StatBlock Aggregate(IReadOnlyList<Hero> team);
    }

    /// <summary>Best hero counts fully, every extra hero adds half of their value (diminishing returns).</summary>
    public sealed class DiminishingAggregator : ITeamStatAggregator
    {
        public StatBlock Aggregate(IReadOnlyList<Hero> team)
        {
            if (team == null || team.Count == 0) return StatBlock.Zero;
            return StatBlock.FromFunc(stat =>
            {
                var values = team.Select(h => h.EffectiveStats[stat]).OrderByDescending(v => v).ToList();
                int total = values[0];
                for (int i = 1; i < values.Count; i++) total += values[i] / 2;
                return total;
            });
        }
    }

    public sealed class SuccessBreakdown
    {
        public StatBlock TeamStats { get; internal set; } = StatBlock.Zero;
        public int CoveragePercent { get; internal set; }
        public int SynergyBonus { get; internal set; }
        public int EventModifier { get; internal set; }
        public int Cap { get; internal set; }
        public int FinalChance { get; internal set; }
    }

    /// <summary>STRATEGY: turns a team + mission into a success percentage.</summary>
    public interface ISuccessCalculator
    {
        SuccessBreakdown Calculate(Mission mission, IReadOnlyList<Hero> team, SynergyTracker synergies, int eventModifier);
    }

    /// <summary>
    /// Default rule: chance = how much of the mission's requirement "shape" the team covers,
    /// plus synergy and disruption modifiers, clamped by the mission's cap.
    /// </summary>
    public sealed class CoverageSuccessCalculator : ISuccessCalculator
    {
        public const int MinChance = 5;
        private readonly ITeamStatAggregator aggregator;

        public CoverageSuccessCalculator(ITeamStatAggregator aggregator = null)
        {
            this.aggregator = aggregator ?? new DiminishingAggregator();
        }

        public SuccessBreakdown Calculate(Mission mission, IReadOnlyList<Hero> team, SynergyTracker synergies, int eventModifier)
        {
            var result = new SuccessBreakdown { Cap = mission.ChanceCap, EventModifier = eventModifier };
            if (team == null || team.Count == 0) return result;

            var teamStats = aggregator.Aggregate(team);
            int required = 0, covered = 0;
            foreach (var stat in StatBlock.All)
            {
                int need = mission.Requirements[stat];
                required += need;
                covered += Math.Min(need, teamStats[stat]);
            }

            result.TeamStats = teamStats;
            result.CoveragePercent = required == 0 ? 100 : (int)Math.Round(covered * 100.0 / required);
            result.SynergyBonus = synergies?.BonusFor(team) ?? 0;

            int raw = result.CoveragePercent + result.SynergyBonus + eventModifier;
            result.FinalChance = Math.Max(MinChance, Math.Min(mission.ChanceCap, raw));
            return result;
        }
    }

    /// <summary>Remembers which pairs succeeded together; repeated teamwork earns a bonus.</summary>
    public sealed class SynergyTracker
    {
        public const int MaxLevel = 3;
        public const int BonusPerLevel = 5;

        private readonly Dictionary<string, int> successes = new Dictionary<string, int>();

        public static string PairKey(Hero a, Hero b) =>
            string.CompareOrdinal(a.Id, b.Id) < 0 ? a.Id + "+" + b.Id : b.Id + "+" + a.Id;

        public int LevelOf(Hero a, Hero b) =>
            successes.TryGetValue(PairKey(a, b), out int n) ? Math.Min(MaxLevel, n) : 0;

        public int BonusFor(IReadOnlyList<Hero> team)
        {
            int bonus = 0;
            foreach (var (a, b) in Pairs(team)) bonus += LevelOf(a, b) * BonusPerLevel;
            return bonus;
        }

        /// <summary>Returns pairs whose synergy level went up.</summary>
        public List<(Hero, Hero, int)> RecordSuccess(IReadOnlyList<Hero> team)
        {
            var leveled = new List<(Hero, Hero, int)>();
            foreach (var (a, b) in Pairs(team))
            {
                string key = PairKey(a, b);
                int before = LevelOf(a, b);
                successes[key] = successes.TryGetValue(key, out int n) ? n + 1 : 1;
                int after = LevelOf(a, b);
                if (after > before) leveled.Add((a, b, after));
            }
            return leveled;
        }

        private static IEnumerable<(Hero, Hero)> Pairs(IReadOnlyList<Hero> team)
        {
            if (team == null) yield break;
            for (int i = 0; i < team.Count; i++)
                for (int j = i + 1; j < team.Count; j++)
                    yield return (team[i], team[j]);
        }
    }
}
