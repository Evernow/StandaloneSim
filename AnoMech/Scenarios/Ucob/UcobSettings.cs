using System;
using System.Collections.Generic;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.Ucob;

// The host's picks for how the bot tanks play a phase: one for each of its TankStretches, in order, and
// who has its UcobDuty. Null is what the picked strat's groups do.
public class UcobTankPicks
{
    public TankWay? Tanks1 { get; set; }
    public TankWay? Tanks2 { get; set; }
    public TankWay? Tanks3 { get; set; }
    public TankWay? Tanks4 { get; set; }
    public TankWay? Tanks5 { get; set; }
    public TankWay? Tanks6 { get; set; }
    public PartyRole? Duty { get; set; }

    internal TankWay? this[int stretch]
    {
        get => stretch switch { 0 => Tanks1, 1 => Tanks2, 2 => Tanks3, 3 => Tanks4, 4 => Tanks5, _ => Tanks6 };
        set
        {
            switch (stretch)
            {
                case 0: Tanks1 = value; break;
                case 1: Tanks2 = value; break;
                case 2: Tanks3 = value; break;
                case 3: Tanks4 = value; break;
                case 4: Tanks5 = value; break;
                default: Tanks6 = value; break;
            }
        }
    }
}

// The same, with where in its phase a run starts and whether it goes on past that part.
public sealed class UcobSettings(IReadOnlyList<StartPoint> all) : UcobTankPicks, IStartPoints
{
    private int practice;

    // The settings sync makes an empty one for its defaults.
    public UcobSettings() : this([]) { }

    // 0: the whole phase. A host can send any number.
    public int Practice
    {
        get => practice;
        set => practice = value >= 0 && value < all.Count ? value : practice;
    }

    public AfterStart Then { get; set; }

    IReadOnlyList<StartPoint> IStartPoints.All => all;
    int IStartPoints.Picked { get => Practice; set => Practice = value; }

    internal int Part => Math.Max(Practice - 1, 0);
    internal bool KeepsGoing => Practice == 0 || Then == AfterStart.KeepGoing;
}
