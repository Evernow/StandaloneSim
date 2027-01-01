using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Core.UserActions.Jobs;

namespace AnoMech.Core.Game.Health;

// What a bot's press gives besides the tables: for a player their own client's handlers do it.
internal sealed class BotKit(SimCharacter owner)
{
    private const uint Temperance = 16536, Asylum = 3569, SacredSoil = 188, Seraphism = 37014, DeploymentTactics = 3585;
    private const uint Adloquium = 185, Succor = 186, Concitation = 37013, Manifestation = 37015, Accession = 37016;

    private sealed record Lasting(ushort Held, ushort Gives, float Radius, bool OnSpot)
    {
        public Aura Aura { get; } = new();
        public Placement? Spot { get; set; }
    }

    private const float AuraSeconds = 5f;

    private readonly Lasting temperance = new(1872, 1873, 50f, false), asylum = new(JobActions.AsylumStatus, 1912, 15f, true),
        soil = new(JobActions.SacredSoilRegenStatus, 299, 15f, true), oldSoil = new(JobActions.SacredSoilStatus, 299, 15f, true), seraphism = new(3884, 3885, 50f, false);

    // While the press is still being gathered (ActionResult), after the tables' own effects.
    public void Pressed(uint actionId, ActionContext ctx)
    {
        switch (actionId)
        {
            case Adloquium or Manifestation: ScholarStateHandler.Barrier(owner, ctx, catalyzes: true); break;
            case Succor or Concitation or Accession: ScholarStateHandler.Barrier(owner, ctx, catalyzes: false); break;
            case DeploymentTactics: ScholarStateHandler.Deploy(owner, ctx.TargetId); break;
            case Asylum: asylum.Spot = Where(ctx); break;
            case SacredSoil: soil.Spot = oldSoil.Spot = Where(ctx); break;
        }
    }

    // On the ground where whoever it was aimed at stands.
    private Placement Where(ActionContext ctx)
        => (Plugin.Game?.World.Party.ActiveMembers().FirstOrDefault(m => (ulong)m.GameObjectId == ctx.TargetId) ?? owner).Placement();

    public void Tick(float seconds)
    {
        foreach (var it in new[] { temperance, asylum, soil, oldSoil, seraphism })
            it.Aura.TickAura(seconds, owner, it.Held, it.Gives, AuraSeconds, it.Radius, it.OnSpot ? it.Spot : null);
    }
}
