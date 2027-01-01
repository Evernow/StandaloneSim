using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Health;

// A party member's HP and what each of their shields still holds.
public sealed class Vitals(uint max)
{
    private readonly List<(SimStatus Status, uint Left)> shields = [];

    public uint Max { get; private set; } = max;
    public uint Hp { get; private set; } = max;

    public float Fraction => (float)Hp / Max;
    public uint Shield => (uint)Shields.Sum(s => s.Left);

    private IEnumerable<(SimStatus Status, uint Left)> Shields => shields.Where(s => s.Status.IsActive);

    public void StartAt(uint hp) => Hp = Math.Min(hp, Max);

    // More max HP brings that much HP along; losing it takes only what no longer fits.
    public void ChangeMax(uint to, bool bringsHp = true)
    {
        if (to > Max && bringsHp) Hp += to - Max;
        Max = to;
        Hp = Math.Min(Hp, Max);
    }

    // The same shield given again replaces what was left of it, unless that was more.
    public bool Give(SimStatus status, uint amount)
    {
        var held = shields.FindIndex(s => s.Status == status);
        if (held >= 0)
        {
            if (status.IsActive && shields[held].Left > amount) return false;
            shields.RemoveAt(held);
        }
        shields.Add((status, amount));
        return true;
    }

    public uint LeftIn(SimStatus status) => Shields.FirstOrDefault(s => s.Status == status).Left;

    // The oldest shield goes first. Returns those it used up.
    public IReadOnlyList<SimStatus> Take(uint amount, bool stopsAtOne, bool pastShields = false)
    {
        var broken = new List<SimStatus>();
        for (var i = 0; !pastShields && i < shields.Count && amount > 0; i++)
        {
            var (status, left) = shields[i];
            if (!status.IsActive) continue;
            var absorbed = Math.Min(left, amount);
            amount -= absorbed;
            shields[i] = (status, left - absorbed);
            if (left == absorbed) broken.Add(status);
        }
        shields.RemoveAll(s => s.Left == 0 || !s.Status.IsActive);
        Hp = amount >= Hp ? stopsAtOne ? Math.Min(Hp, 1u) : 0u : Hp - amount;
        return broken;
    }

    public uint Heal(uint amount)
    {
        var healed = Hp == 0 ? 0 : Math.Min(amount, Max - Hp);
        Hp += healed;
        return healed;
    }

    public void Die()
    {
        Hp = 0;
        shields.Clear();
    }
}
