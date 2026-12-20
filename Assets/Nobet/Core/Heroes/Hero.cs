using System;
using Nobet.Core.Stats;

namespace Nobet.Core.Heroes
{
    /// <summary>Which of a hero's three cards is shown.</summary>
    public enum CardState
    {
        Normal,
        Injured, // after a failed mission, until the injury heals
        Super    // after 3 successful missions in a row, until the next failure
    }

    public sealed class Hero
    {
        public const int StressedThreshold = 70;
        public const int MaxStress = 100;
        public const int MaxLevel = 5;
        public const int SuperStreak = 3;

        // Cumulative XP needed to reach level 2, 3, 4, 5.
        private static readonly int[] LevelThresholds = { 100, 250, 450, 700 };

        public Hero(string id, string name, string codename, string role, string bio,
                    string portraitId, string colorHex, StatBlock baseStats, ITrait trait,
                    StatBlock superBonus = null, string superName = null, string superDescription = null)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name ?? string.Empty;
            Codename = codename ?? id.ToUpperInvariant();
            Role = role ?? string.Empty;
            Bio = bio ?? string.Empty;
            PortraitId = string.IsNullOrEmpty(portraitId) ? id : portraitId;
            ColorHex = string.IsNullOrEmpty(colorHex) ? "#888888" : colorHex;
            BaseStats = baseStats ?? StatBlock.Zero;
            Trait = trait ?? new NoTrait();
            SuperBonus = superBonus != null && superBonus.Total > 0 ? superBonus : new StatBlock(1, 1, 1, 1, 1);
            SuperName = string.IsNullOrEmpty(superName) ? "Süper Mod" : superName;
            SuperDescription = string.IsNullOrEmpty(superDescription) ? "Tüm özellikler +1." : superDescription;
            Condition = AvailableCondition.Instance;
        }

        public string Id { get; }
        public string Name { get; }
        public string Codename { get; }
        public string Role { get; }
        public string Bio { get; }
        public string PortraitId { get; }
        public string ColorHex { get; }
        public ITrait Trait { get; }

        /// <summary>Extra stats while super mode is active.</summary>
        public StatBlock SuperBonus { get; }
        public string SuperName { get; }
        public string SuperDescription { get; }

        public StatBlock BaseStats { get; private set; }
        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }
        public int UnspentPoints { get; private set; }
        public int Stress { get; private set; }
        public IHeroCondition Condition { get; private set; }

        /// <summary>Successful missions in a row that this hero took part in.</summary>
        public int SuccessStreak { get; private set; }
        public bool IsSuper { get; private set; }

        public bool IsAvailable => Condition.IsAvailable;
        public bool IsStressed => Stress >= StressedThreshold;
        public bool IsInjured => Condition is InjuredCondition;

        /// <summary>Injured beats super: an injured hero always shows the injured card.</summary>
        public CardState CardState => (IsInjured || Condition is DemoralizedCondition) ? CardState.Injured : IsSuper ? CardState.Super : CardState.Normal;

        /// <summary>Stats actually used in checks: super bonus added, stressed heroes 1 point worse everywhere.</summary>
        public StatBlock EffectiveStats
        {
            get
            {
                var stats = IsSuper ? StatBlock.FromFunc(s => BaseStats[s] + SuperBonus[s]) : BaseStats;
                return IsStressed ? stats.AddToAll(-1) : stats;
            }
        }

        public int XpForNextLevel => Level >= MaxLevel ? Xp : LevelThresholds[Level - 1];

        /// <summary>OBSERVER hook: UI and other systems react to hero changes without the hero knowing them.</summary>
        public event Action<Hero> Changed;

        public void SetCondition(IHeroCondition condition)
        {
            Condition = condition ?? AvailableCondition.Instance;
            Changed?.Invoke(this);
        }

        public void PassMissionWithoutHero()
        {
            Condition = Condition.OnMissionPassed();
            Changed?.Invoke(this);
        }

        /// <summary>
        /// Updates the success streak after a mission this hero was on.
        /// 3 successes in a row switch super mode on; any failure switches it off.
        /// Returns +1 if super mode started, -1 if it ended, 0 otherwise.
        /// </summary>
        public int RecordMissionOutcome(bool success)
        {
            bool wasSuper = IsSuper;
            if (success)
            {
                SuccessStreak++;
                if (SuccessStreak >= SuperStreak) IsSuper = true;
            }
            else
            {
                SuccessStreak = 0;
                IsSuper = false;
            }
            Changed?.Invoke(this);
            return IsSuper == wasSuper ? 0 : (IsSuper ? 1 : -1);
        }

        /// <summary>Returns the number of levels gained.</summary>
        public int AddXp(int amount)
        {
            if (amount <= 0) return 0;
            Xp += amount;
            int gained = 0;
            while (Level < MaxLevel && Xp >= LevelThresholds[Level - 1])
            {
                Level++;
                UnspentPoints++;
                gained++;
            }
            Changed?.Invoke(this);
            return gained;
        }

        internal void RestoreProgress(Nobet.Core.Dispatching.HeroProgress saved)
        {
            if(saved.stats==null || saved.stats.Length!=5 || saved.xp<0 || saved.points<0 || saved.stress<0 || saved.stress>MaxStress || saved.streak<0 || saved.remaining<0)
                throw new InvalidOperationException("Invalid hero checkpoint.");
            foreach(int value in saved.stats)if(value<0 || value>StatBlock.Max)throw new InvalidOperationException("Invalid saved stats.");
            BaseStats=new StatBlock(saved.stats[0],saved.stats[1],saved.stats[2],saved.stats[3],saved.stats[4]);
            Xp=0;Level=1;UnspentPoints=0;AddXp(saved.xp);UnspentPoints=saved.points;
            Stress=saved.stress;SuccessStreak=saved.streak;IsSuper=SuccessStreak>=SuperStreak;
            switch(saved.condition){
                case "available": Condition=AvailableCondition.Instance;break;
                case "resting": Condition=new RestingCondition(saved.remaining);break;
                case "injured": Condition=new InjuredCondition(saved.remaining);break;
                case "demoralized": Condition=new DemoralizedCondition(saved.remaining);break;
                default: throw new InvalidOperationException("Invalid saved condition.");
            }
        }

        public bool CanSpendPointOn(StatType stat) => UnspentPoints > 0 && BaseStats[stat] < StatBlock.Max;

        public bool SpendPoint(StatType stat)
        {
            if (!CanSpendPointOn(stat)) return false;
            BaseStats = BaseStats.With(stat, BaseStats[stat] + 1);
            UnspentPoints--;
            Changed?.Invoke(this);
            return true;
        }

        public void AddStress(int amount)
        {
            Stress = Math.Max(0, Math.Min(MaxStress, Stress + amount));
            Changed?.Invoke(this);
        }
    }
}
