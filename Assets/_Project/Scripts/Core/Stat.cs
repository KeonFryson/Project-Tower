using System;
using System.Collections.Generic;
using UnityEngine;

namespace TowerClimber.Core
{
    public enum ModifierType { Flat, Percent }

    public readonly struct StatModifier
    {
        public readonly float Value; public readonly ModifierType Type; public readonly object Source;
        public StatModifier(float v, ModifierType t, object s = null) { Value = v; Type = t; Source = s; }
    }

    /// <summary>Base value + flat/percent modifiers, recalculated lazily.</summary>
    [Serializable]
    public class Stat
    {
        [SerializeField] float baseValue;
        readonly List<StatModifier> mods = new List<StatModifier>();
        float cached; bool dirty = true;

        public Stat() { }
        public Stat(float b) { baseValue = b; }

        public float BaseValue { get => baseValue; set { baseValue = value; dirty = true; } }
        public float Value { get { if (dirty) Recalc(); return cached; } }

        public void AddModifier(StatModifier m) { mods.Add(m); dirty = true; }
        public void RemoveModifiersFromSource(object src) { mods.RemoveAll(m => m.Source == src); dirty = true; }

        void Recalc()
        {
            float flat = 0, pct = 0;
            foreach (var m in mods) { if (m.Type == ModifierType.Flat) flat += m.Value; else pct += m.Value; }
            cached = (baseValue + flat) * (1f + pct);
            dirty = false;
        }
    }
}
