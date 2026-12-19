using System.Collections.Generic;
using Nobet.Core.Heroes;

namespace Nobet.Core.Dispatching
{
    /// <summary>
    /// COMMAND pattern: every planning action the dispatcher takes is an object that knows how to
    /// undo itself. That gives a free "Geri Al" button and a log of what the player did.
    /// </summary>
    public interface IDispatchCommand
    {
        string Description { get; }
        bool Execute();
        void Undo();
    }

    /// <summary>The team being assembled for the current mission.</summary>
    public sealed class TeamSelection
    {
        private readonly List<Hero> members = new List<Hero>();

        public TeamSelection(int capacity) { Capacity = capacity; }

        public int Capacity { get; }
        public IReadOnlyList<Hero> Members => members;
        public bool IsFull => members.Count >= Capacity;
        public bool Contains(Hero hero) => members.Contains(hero);

        internal bool Add(Hero hero)
        {
            if (hero == null || IsFull || members.Contains(hero) || !hero.IsAvailable) return false;
            members.Add(hero);
            return true;
        }

        internal bool Remove(Hero hero) => members.Remove(hero);
        internal void Insert(int index, Hero hero) => members.Insert(System.Math.Min(index, members.Count), hero);
        internal int IndexOf(Hero hero) => members.IndexOf(hero);
    }

    public sealed class AssignHeroCommand : IDispatchCommand
    {
        private readonly TeamSelection team;
        private readonly Hero hero;
        public AssignHeroCommand(TeamSelection team, Hero hero) { this.team = team; this.hero = hero; }
        public string Description => $"{hero.Codename} ekibe eklendi";
        public bool Execute() => team.Add(hero);
        public void Undo() => team.Remove(hero);
    }

    public sealed class UnassignHeroCommand : IDispatchCommand
    {
        private readonly TeamSelection team;
        private readonly Hero hero;
        private int index = -1;
        public UnassignHeroCommand(TeamSelection team, Hero hero) { this.team = team; this.hero = hero; }
        public string Description => $"{hero.Codename} ekipten çıkarıldı";
        public bool Execute()
        {
            index = team.IndexOf(hero);
            return index >= 0 && team.Remove(hero);
        }
        public void Undo() { if (index >= 0) team.Insert(index, hero); }
    }

    /// <summary>A pot of coffee gets a resting hero back on duty immediately.</summary>
    public sealed class UseCoffeeCommand : IDispatchCommand
    {
        private readonly Hero hero;
        private readonly CoffeeSupply supply;
        private IHeroCondition previous;
        public UseCoffeeCommand(Hero hero, CoffeeSupply supply) { this.hero = hero; this.supply = supply; }
        public string Description => $"{hero.Codename} için kahve demlendi";
        public bool Execute()
        {
            if (supply.Remaining <= 0 || !(hero.Condition is RestingCondition)) return false;
            previous = hero.Condition;
            supply.Remaining--;
            hero.SetCondition(AvailableCondition.Instance);
            return true;
        }
        public void Undo()
        {
            if (previous == null) return;
            supply.Remaining++;
            hero.SetCondition(previous);
        }
    }

    public sealed class CoffeeSupply
    {
        public CoffeeSupply(int amount) { Remaining = amount; }
        public int Remaining { get; internal set; }
    }

    public sealed class CommandHistory
    {
        private readonly Stack<IDispatchCommand> done = new Stack<IDispatchCommand>();
        private readonly List<string> log = new List<string>();

        public bool CanUndo => done.Count > 0;
        public IReadOnlyList<string> Log => log;

        public bool Run(IDispatchCommand command)
        {
            if (!command.Execute()) return false;
            done.Push(command);
            log.Add(command.Description);
            return true;
        }

        public bool Undo()
        {
            if (done.Count == 0) return false;
            var command = done.Pop();
            command.Undo();
            log.Add("Geri alındı: " + command.Description);
            return true;
        }

        /// <summary>Once a team is dispatched the plan is final.</summary>
        public void Commit() => done.Clear();
    }
}
