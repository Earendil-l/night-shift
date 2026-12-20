using System;
using System.Collections.Generic;
using System.Linq;
using Nobet.Core.Content;
using Nobet.Core.Heroes;
using Nobet.Core.Missions;
using Nobet.Core.Stats;

namespace Nobet.Core.Dispatching
{
    /// <summary>
    /// FACADE pattern: the single entry point the UI (Unity, console, web, tests) talks to.
    /// It hides the cooperation between factories, team selection, commands, the success
    /// strategy, synergy tracking and hero states behind a handful of intention-revealing methods.
    ///
    /// It is also the OBSERVER subject: the UI subscribes to the events below and redraws itself,
    /// so the core never references any UI type.
    /// </summary>
    public sealed class DispatchGame
    {
        public const int StartingCoffee = 2;
        public const int BaseRest = 1;
        public const int InjuryMissions = 2;
        public const int StressOnSuccess = 15;
        public const int StressOnFailure = 30;
        public const int StressRecoveryWhileOff = 20;
        /// <summary>Per the card design, a failed mission puts the hero in injured mode (100%).</summary>
        public const int InjuryChanceOnFailure = 100;

        private readonly CampaignDef campaign;
        private readonly Dictionary<string, MissionDef> missionDefs;
        private readonly IRandomSource random;
        private readonly ISuccessCalculator calculator;
        private readonly HashSet<string> flags = new HashSet<string>();
        private readonly MissionFactory missionFactory;
        private readonly CommandHistory history = new CommandHistory();
        private readonly List<MissionResult> completed = new List<MissionResult>();

        private TeamSelection team;
        private int eventModifier;
        private DisruptionOutcome pendingDisruption;
        private Hero forcedInjury;
        private bool rewindUsed;

        public DispatchGame(CampaignDef campaign, IReadOnlyList<Hero> heroes,
                            IRandomSource random = null, ISuccessCalculator calculator = null)
        {
            this.campaign = campaign ?? throw new ArgumentNullException(nameof(campaign));
            if (heroes == null || heroes.Count == 0) throw new ArgumentException("At least one hero is required.");
            Heroes = heroes;
            this.random = random ?? new SystemRandomSource();
            this.calculator = calculator ?? new CoverageSuccessCalculator();
            missionDefs = (campaign.missions ?? Array.Empty<MissionDef>())
                .Where(m => m != null && !string.IsNullOrEmpty(m.id))
                .ToDictionary(m => m.id);
            missionFactory = new MissionFactory(flags);
            Coffee = new CoffeeSupply(StartingCoffee);
            Synergies = new SynergyTracker();
            MissionCount = CountChain();
        }

        // ---------- Observer events ----------
        public event Action<GamePhase> PhaseChanged;
        public event Action TeamChanged;
        public event Action<MissionResult> MissionResolved;

        // ---------- State the UI reads ----------
        public string Title => campaign.title;
        public string Intro => campaign.intro;
        public string HqName => string.IsNullOrEmpty(campaign.hqName) ? "Merkez" : campaign.hqName;
        public double HqLatitude => campaign.hqLat;
        public double HqLongitude => campaign.hqLon;
        public int StartHour => campaign.startHour;
        public IReadOnlyList<Hero> Heroes { get; }
        public GamePhase Phase { get; private set; } = GamePhase.NotStarted;
        public Mission CurrentMission { get; private set; }
        public int MissionNumber { get; private set; }
        public int MissionCount { get; }
        public IReadOnlyList<Hero> Team => team?.Members ?? (IReadOnlyList<Hero>)Array.Empty<Hero>();
        public CoffeeSupply Coffee { get; }
        public SynergyTracker Synergies { get; }
        public IReadOnlyCollection<string> Flags => flags;
        public IReadOnlyList<string> ActionLog => history.Log;
        public bool CanUndo => Phase == GamePhase.Planning && history.CanUndo;
        public MissionResult LastResult { get; private set; }
        public DisruptionOutcome LastDisruption => pendingDisruption;
        public IReadOnlyList<MissionResult> Completed => completed;
        public int Successes => completed.Count(r => r.Success);
        public CampaignEnding Ending { get; private set; } = CampaignEnding.None;
        public bool RewindUsed => rewindUsed;

        public string EndingText
        {
            get
            {
                switch (Ending)
                {
                    case CampaignEnding.Good: return campaign.endingGood;
                    case CampaignEnding.Mixed: return campaign.endingMixed;
                    case CampaignEnding.Bad: return campaign.endingBad;
                    default: return string.Empty;
                }
            }
        }

        // ---------- Flow ----------
        public void Start()
        {
            if (Phase != GamePhase.NotStarted) return;
            LoadMission(campaign.firstMission);
        }

        public SuccessBreakdown PreviewChance() =>
            CurrentMission == null
                ? new SuccessBreakdown()
                : calculator.Calculate(CurrentMission, Team, Synergies, eventModifier);

        public bool CanAssign(Hero hero) =>
            Phase == GamePhase.Planning && hero != null && hero.IsAvailable && !team.IsFull && !team.Contains(hero);

        public bool IsAssigned(Hero hero) => team != null && team.Contains(hero);

        /// <summary>Click on a hero card: add if not in team, remove if already in.</summary>
        public bool ToggleHero(Hero hero)
        {
            if (Phase != GamePhase.Planning || hero == null) return false;
            IDispatchCommand cmd = team.Contains(hero)
                ? new UnassignHeroCommand(team, hero)
                : (IDispatchCommand)new AssignHeroCommand(team, hero);
            bool ok = history.Run(cmd);
            if (ok) TeamChanged?.Invoke();
            return ok;
        }

        public bool CanUseCoffee(Hero hero) =>
            Phase == GamePhase.Planning && Coffee.Remaining > 0 && hero?.Condition is RestingCondition;

        public bool UseCoffee(Hero hero)
        {
            if (!CanUseCoffee(hero)) return false;
            bool ok = history.Run(new UseCoffeeCommand(hero, Coffee));
            if (ok) TeamChanged?.Invoke();
            return ok;
        }

        public bool Undo()
        {
            if (!CanUndo) return false;
            bool ok = history.Undo();
            if (ok) TeamChanged?.Invoke();
            return ok;
        }

        /// <summary>Spend a level-up point (allowed between missions).</summary>
        public bool SpendPoint(Hero hero, StatType stat)
        {
            if (hero == null || (Phase != GamePhase.Debrief && Phase != GamePhase.Planning)) return false;
            bool ok = hero.SpendPoint(stat);
            if (ok) TeamChanged?.Invoke();
            return ok;
        }

        public bool CanDispatch => Phase == GamePhase.Planning && Team.Count > 0;

        // ---------- Fail-safes when nobody can be sent ----------
        public const int RecallStress = 25;

        /// <summary>True when the team is empty and no hero is ready, i.e. the player would be stuck.</summary>
        public bool NoOneAvailable => Phase == GamePhase.Planning && Team.Count == 0 && Heroes.All(h => !h.IsAvailable);

        /// <summary>Overtime: everyone resting can be called back at once, at a stress cost.</summary>
        public bool CanRecallResting => NoOneAvailable && Heroes.Any(h => h.Condition is RestingCondition);

        public int RecallResting()
        {
            if (!CanRecallResting) return 0;
            int count = 0;
            foreach (var hero in Heroes.Where(h => h.Condition is RestingCondition))
            {
                hero.SetCondition(AvailableCondition.Instance);
                hero.AddStress(RecallStress);
                count++;
            }
            TeamChanged?.Invoke();
            return count;
        }

        /// <summary>Last resort when every hero is injured: the call is lost and the story moves on.</summary>
        public bool CanForfeit => NoOneAvailable && !CanRecallResting;

        public MissionResult Forfeit()
        {
            if (!CanForfeit) throw new InvalidOperationException("There is someone who can still be sent.");
            history.Commit();
            var result = new MissionResult
            {
                Mission = CurrentMission,
                Success = false,
                Roll = 0,
                Breakdown = new SuccessBreakdown { Cap = CurrentMission.ChanceCap },
                Disruption = null,
                WasRewound = false
            };
            LastResult = result;
            ApplyResult(result);
            return result;
        }

        public void Dispatch()
        {
            if (!CanDispatch) throw new InvalidOperationException("Nothing to dispatch right now.");
            history.Commit();
            foreach (var hero in Team) hero.SetCondition(DeployedCondition.Instance);

            if (CurrentMission.HasDisruption) SetPhase(GamePhase.Disruption);
            else RollMission(false);
        }

        public IReadOnlyList<DisruptionChoicePreview> PreviewDisruption()
        {
            var list = new List<DisruptionChoicePreview>();
            if (CurrentMission == null || !CurrentMission.HasDisruption) return list;
            foreach (var option in CurrentMission.Disruption.Options)
            {
                Hero best = null;
                int bestValue = -1;
                foreach (var hero in Team)
                {
                    int value = hero.EffectiveStats[option.Stat] + hero.Trait.DisruptionBonusFor(option.Stat);
                    if (value > bestValue) { bestValue = value; best = hero; }
                }
                int chance = bestValue >= option.Threshold
                    ? 100
                    : Math.Max(5, bestValue * 100 / option.Threshold);
                list.Add(new DisruptionChoicePreview { Option = option, BestHero = best, EffectiveValue = bestValue, Chance = chance });
            }
            return list;
        }

        public DisruptionOutcome ResolveDisruption(int optionIndex)
        {
            if (Phase != GamePhase.Disruption) throw new InvalidOperationException("No disruption is active.");
            var previews = PreviewDisruption();
            if (optionIndex < 0 || optionIndex >= previews.Count) throw new ArgumentOutOfRangeException(nameof(optionIndex));

            var p = previews[optionIndex];
            int roll = p.Chance >= 100 ? 0 : random.Roll100();
            bool success = p.Chance >= 100 || roll <= p.Chance;

            eventModifier = success ? 1 : -1;
            if (!success && p.Option.InjuryOnFail) forcedInjury = p.BestHero;

            pendingDisruption = new DisruptionOutcome
            {
                Option = p.Option, Handler = p.BestHero, Success = success, Roll = roll, Chance = p.Chance
            };
            RollMission(false);
            return pendingDisruption;
        }

        public bool CanRewind => Phase == GamePhase.RewindOffer;

        /// <summary>SAAT's ability: throw the failed roll away and try again once.</summary>
        public MissionResult Rewind()
        {
            if (!CanRewind) throw new InvalidOperationException("Rewind is not available.");
            rewindUsed = true;
            return RollMission(true);
        }

        public MissionResult AcceptFailure()
        {
            if (!CanRewind) throw new InvalidOperationException("Nothing to accept.");
            ApplyResult(LastResult);
            return LastResult;
        }

        /// <summary>From the debrief screen: go to the next mission or finish the campaign.</summary>
        public void Continue()
        {
            if (Phase != GamePhase.Debrief) throw new InvalidOperationException("Finish the debrief first.");
            string next = CurrentMission.NextId;
            if (string.IsNullOrEmpty(next) || !missionDefs.ContainsKey(next)) EndCampaign();
            else LoadMission(next);
        }

        // A checkpoint always resumes at a mission boundary, never mid-animation.
        public GameCheckpoint CaptureCheckpoint()
        {
            if(Phase!=GamePhase.Planning && Phase!=GamePhase.Debrief && Phase!=GamePhase.CampaignEnd)
                throw new InvalidOperationException("Checkpoint requires a mission boundary.");
            return new GameCheckpoint {
                nextMission=Phase==GamePhase.Planning?CurrentMission.Id:(LastResult?.Mission.NextId ?? ""),
                heroes=Heroes.Select(h=>new HeroProgress {id=h.Id,stats=StatBlock.All.Select(s=>h.BaseStats[s]).ToArray(),
                    xp=h.Xp,points=h.UnspentPoints,stress=h.Stress,streak=h.SuccessStreak,
                    condition=h.Condition.Key,remaining=h.Condition.MissionsRemaining}).ToArray(),
                completed=completed.Select(c=>new CompletedProgress {mission=c.Mission.Id,success=c.Success,roll=c.Roll,chance=c.Breakdown.FinalChance}).ToArray(),
                flags=flags.ToArray(),coffee=Coffee.Remaining,rewind=rewindUsed,synergies=Synergies.Capture(Heroes)
            };
        }

        public void RestoreCheckpoint(GameCheckpoint saved)
        {
            if(Phase!=GamePhase.NotStarted || saved==null || saved.version!=1 || saved.heroes==null || saved.heroes.Length!=Heroes.Count || saved.completed==null || saved.coffee<0 || saved.coffee>StartingCoffee)
                throw new InvalidOperationException("Unsupported checkpoint.");
            if(saved.heroes.Select(h=>h.id).Distinct().Count()!=Heroes.Count)throw new InvalidOperationException("Duplicate saved heroes.");
            string expected=campaign.firstMission;
            foreach(var item in saved.completed){
                if(item.mission!=expected || !missionDefs.ContainsKey(item.mission))throw new InvalidOperationException("Invalid saved mission order.");
                expected=missionDefs[item.mission].next;
            }
            if((saved.nextMission ?? "")!=(expected ?? ""))throw new InvalidOperationException("Invalid next mission.");
            foreach(var h in Heroes){var progress=saved.heroes.FirstOrDefault(p=>p.id==h.Id);if(progress==null)throw new InvalidOperationException("Missing hero.");h.RestoreProgress(progress);}
            flags.Clear();foreach(var flag in saved.flags ?? Array.Empty<string>())flags.Add(flag);
            completed.Clear();
            foreach(var item in saved.completed)completed.Add(new MissionResult {
                Mission=missionFactory.Create(missionDefs[item.mission]),Success=item.success,Roll=item.roll,
                Breakdown=new SuccessBreakdown {FinalChance=item.chance}
            });
            Coffee.Remaining=saved.coffee;rewindUsed=saved.rewind;Synergies.Restore(saved.synergies,Heroes);
            MissionNumber=completed.Count;
            if(string.IsNullOrEmpty(saved.nextMission)){LastResult=completed.LastOrDefault();EndCampaign();}
            else LoadMission(saved.nextMission);
        }

        // ---------- Internals ----------
        private void LoadMission(string id)
        {
            if (!missionDefs.TryGetValue(id ?? string.Empty, out var def))
                throw new InvalidOperationException($"Mission '{id}' not found in campaign.");
            CurrentMission = missionFactory.Create(def);
            MissionNumber++;
            team = new TeamSelection(CurrentMission.Slots);
            eventModifier = 0;
            pendingDisruption = null;
            forcedInjury = null;
            LastResult = null;
            SetPhase(GamePhase.Planning);
            TeamChanged?.Invoke();
        }

        private MissionResult RollMission(bool isRewind)
        {
            var breakdown = PreviewChance();
            int roll = random.Roll100();
            bool success = roll <= breakdown.FinalChance;

            var result = new MissionResult
            {
                Mission = CurrentMission,
                Success = success,
                Roll = roll,
                Breakdown = breakdown,
                Disruption = pendingDisruption,
                WasRewound = isRewind
            };
            LastResult = result;

            bool rewindPossible = !success && !isRewind && !rewindUsed && Team.Any(h => h.Trait.CanRewindFailure);
            if (rewindPossible)
            {
                SetPhase(GamePhase.RewindOffer);
                return result;
            }

            ApplyResult(result);
            return result;
        }

        private void ApplyResult(MissionResult result)
        {
            var deployed = Team.ToList();
            bool teamProtected = deployed.Any(h => h.Trait.ProtectsTeamFromInjury);
            float teamStressMultiplier = deployed.Aggregate(1f, (acc, h) => acc * h.Trait.TeamStressMultiplier);

            foreach (var hero in deployed)
            {
                var report = new HeroReport { Hero = hero };

                bool injured = false;
                if (hero.Trait.CanBeInjured && !(teamProtected && !hero.Trait.ProtectsTeamFromInjury))
                {
                    // A failed mission always injures (the injured card stays until it heals);
                    // a failed disruption check can injure its handler even if the mission succeeds.
                    if (hero == forcedInjury) injured = true;
                    else if (!result.Success) injured = random.Roll100() <= InjuryChanceOnFailure;
                }
                report.Injured = injured;

                int superChange = hero.RecordMissionOutcome(result.Success);
                report.BecameSuper = superChange > 0;
                report.LostSuper = superChange < 0;

                int baseStress = result.Success ? StressOnSuccess : StressOnFailure;
                int stress = (int)Math.Round(baseStress * hero.Trait.SelfStressMultiplier * teamStressMultiplier);
                hero.AddStress(stress);
                report.StressGained = stress;

                int xp = result.Success ? result.Mission.XpSuccess : result.Mission.XpFail;
                report.LevelsGained = hero.AddXp(xp);
                report.XpGained = xp;

                IHeroCondition next;
                var failureCondition = !result.Success ? hero.Trait.FailureCondition : null;
                if (failureCondition != null) next = failureCondition;
                else if (injured) next = new InjuredCondition(hero.Trait.ModifyInjuryLength(InjuryMissions));
                else
                {
                    int rest = hero.IsSuper ? 0 : hero.Trait.ModifyRestLength(BaseRest);
                    next = rest > 0 ? new RestingCondition(rest) : (IHeroCondition)AvailableCondition.Instance;
                }
                hero.SetCondition(next);
                report.NewCondition = next;
                result.Heroes.Add(report);
            }

            foreach (var hero in Heroes.Where(h => !deployed.Contains(h)))
            {
                hero.PassMissionWithoutHero();
                hero.AddStress(-StressRecoveryWhileOff);
            }

            if (result.Success)
            {
                foreach (var (a, b, level) in Synergies.RecordSuccess(deployed))
                    result.SynergyMessages.Add($"{a.Codename} + {b.Codename} uyumu seviye {level} oldu (+%{level * SynergyTracker.BonusPerLevel}).");
            }

            string flag = result.Success ? result.Mission.SuccessFlag : result.Mission.FailFlag;
            if (!string.IsNullOrEmpty(flag)) flags.Add(flag);

            completed.Add(result);
            SetPhase(GamePhase.Debrief);
            MissionResolved?.Invoke(result);
        }

        private void EndCampaign()
        {
            var final = completed.LastOrDefault();
            bool finalWon = final != null && final.Success;
            if (finalWon && Successes >= MissionCount - 1) Ending = CampaignEnding.Good;
            else if (finalWon) Ending = CampaignEnding.Mixed;
            else Ending = CampaignEnding.Bad;
            SetPhase(GamePhase.CampaignEnd);
        }

        private void SetPhase(GamePhase phase)
        {
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }

        private int CountChain()
        {
            int count = 0;
            var seen = new HashSet<string>();
            string id = campaign.firstMission;
            while (!string.IsNullOrEmpty(id) && missionDefs.TryGetValue(id, out var def) && seen.Add(id))
            {
                count++;
                id = def.next;
            }
            return count;
        }

        /// <summary>Convenience for hosts: build a game straight from content definitions.</summary>
        public static DispatchGame FromContent(CampaignDef campaign, HeroRosterDef roster, IRandomSource random = null)
        {
            var heroes = new HeroFactory().CreateAll(roster);
            return new DispatchGame(campaign, heroes, random);
        }
    }
}
