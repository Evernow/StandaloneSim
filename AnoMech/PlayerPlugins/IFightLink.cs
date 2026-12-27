using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;

namespace AnoMech.PlayerPlugins;

// A plugin of the player's own that follows a fight from its pull.
internal interface IFightLink
{
    string Name { get; }

    // As a run starts, before anything in it has happened, in the zone plugins are told.
    void RunStarted(uint territory);

    // Who holds each role this run, by entity id. False until the plugin has them all in its party;
    // the caller retries.
    bool Seat(IReadOnlyDictionary<uint, PartyRole> party);

    // False while the plugin can't be put there yet; the caller retries.
    bool Join(FightMoment moment, float elapsed, Vector3 center, out string outcome);

    // A status that says nothing about the fight landed on these, by entity id.
    void Shielded(IReadOnlyList<uint> party);

    void RunEnded();
}
