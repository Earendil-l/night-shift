using System;
using System.Collections.Generic;

namespace Nobet.Core.Stats
{
    /// <summary>The five attributes every hero has and every mission requires.</summary>
    public enum StatType
    {
        Force = 0,     // Güç
        Speed = 1,     // Hız
        Intellect = 2, // Zeka
        Charisma = 3,  // Konuşma
        Grit = 4       // Dayanıklılık
    }

    /// <summary>
    /// Immutable value object holding one value per <see cref="StatType"/>.
    /// Every "change" returns a new instance, so a hero's base stats can't be corrupted by accident.
    /// </summary>
    public sealed class StatBlock : IEquatable<StatBlock>
    {
        public const int Min = 0;
        public const int Max = 10;

        public static readonly IReadOnlyList<StatType> All =
            (StatType[])Enum.GetValues(typeof(StatType));

        public static readonly StatBlock Zero = new StatBlock(0, 0, 0, 0, 0);

        private readonly int[] values;

        public StatBlock(int force, int speed, int intellect, int charisma, int grit)
            : this(new[] { force, speed, intellect, charisma, grit })
        {
        }

        private StatBlock(int[] raw)
        {
            values = new int[raw.Length];
            for (int i = 0; i < raw.Length; i++) values[i] = Clamp(raw[i]);
        }

        public int this[StatType stat] => values[(int)stat];

        public int Total
        {
            get
            {
                int sum = 0;
                foreach (int v in values) sum += v;
                return sum;
            }
        }

        public StatBlock With(StatType stat, int value)
        {
            var copy = (int[])values.Clone();
            copy[(int)stat] = value;
            return new StatBlock(copy);
        }

        /// <summary>Adds the same delta to every stat (used for stress penalties, difficulty modifiers).</summary>
        public StatBlock AddToAll(int delta)
        {
            var copy = (int[])values.Clone();
            for (int i = 0; i < copy.Length; i++) copy[i] += delta;
            return new StatBlock(copy);
        }

        /// <summary>Adds delta only to stats that are already above zero (difficulty shouldn't invent new requirements).</summary>
        public StatBlock AddToNonZero(int delta)
        {
            var copy = (int[])values.Clone();
            for (int i = 0; i < copy.Length; i++)
                if (copy[i] > 0) copy[i] = Math.Max(1, copy[i] + delta);
            return new StatBlock(copy);
        }

        public static StatBlock FromFunc(Func<StatType, int> selector)
        {
            var raw = new int[All.Count];
            foreach (var s in All) raw[(int)s] = selector(s);
            return new StatBlock(raw);
        }

        private static int Clamp(int v) => v < Min ? Min : (v > Max ? Max : v);

        public bool Equals(StatBlock other)
        {
            if (other is null) return false;
            for (int i = 0; i < values.Length; i++)
                if (values[i] != other.values[i]) return false;
            return true;
        }

        public override bool Equals(object obj) => Equals(obj as StatBlock);

        public override int GetHashCode()
        {
            int h = 17;
            foreach (int v in values) h = h * 31 + v;
            return h;
        }

        public override string ToString() =>
            $"Güç {values[0]} · Hız {values[1]} · Zeka {values[2]} · Konuşma {values[3]} · Dayanıklılık {values[4]}";

        /// <summary>Parses a stat name from content files. Old names (agility/tech/empathy) are still accepted.</summary>
        public static bool TryParse(string name, out StatType stat)
        {
            switch ((name ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "force": stat = StatType.Force; return true;
                case "speed":
                case "agility": stat = StatType.Speed; return true;
                case "intellect":
                case "tech": stat = StatType.Intellect; return true;
                case "charisma":
                case "empathy": stat = StatType.Charisma; return true;
                case "grit": stat = StatType.Grit; return true;
                default: stat = StatType.Force; return false;
            }
        }
    }
}
