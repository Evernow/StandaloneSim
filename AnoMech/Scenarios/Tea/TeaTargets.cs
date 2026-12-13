using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Tea;

// An AreaSpec.AdjustTargets written out at its action.
internal sealed class TeaTargets(Func<EnemyActionContext, IReadOnlyList<SimCharacter>, IEnumerable<SimCharacter>> pick) : ITargetAdjustment
{
    public IReadOnlyList<SimCharacter> Adjust(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits) => pick(ctx, hits).ToList();
}
