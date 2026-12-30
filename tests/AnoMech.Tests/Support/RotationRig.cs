using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;

namespace AnoMech.Tests;

// The player at the inn with a striking dummy, as offline mode stands them (alone, or with a bot in
// every other seat for party buffs), pressing their own actions through the real UserActions module. The rig plays the game client's part: the cast bar,
// the action sequence, the recast it starts, and the linear combo it keeps from the markers the
// module sends back.
internal sealed class RotationRig : IDisposable
{
    public const float Gcd = 2.5f;
    private readonly float frameSeconds;
    private const float ComboSeconds = 30f;
    private const uint DummyBase = 8722;

    public FakeGame Fake { get; }
    public Game Game { get; }
    public UserActions Module { get; }
    public SimEnemy Dummy { get; }
    public FakePlayerActionState Client => Fake.PlayerActionState;
    public SimPlayer Player => Game.Player!;
    public float Time { get; private set; }

    private readonly RotationInput input = new();
    private readonly FakeCharacter self;

    public RotationRig(JobId job, byte level, bool party = false, float framesPerSecond = 60f, RotationStart? start = null, bool bossComesLate = false)
    {
        frameSeconds = 1f / framesPerSecond;
        Fake = FakeGame.Install();
        Natives.PlayerInput = input;
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => Time));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration());
        self = Fake.BattleCharas.Player;
        self.ClassJob = (byte)job;
        self.MaxMana = self.Mana = 10000;
        Client.Level = level;
        Client.HasJobGauge = true;
        Client.SendGauge(new() { ClassJobId = (byte)job });
        Game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), Game);
        Game.World.SeatParty(new LocalPartyProvider { Solo = !party }.Roster((uint)job));
        Dummy = Game.World.SpawnEnemy(new EnemySpawnConfig(DummyBase, Targetable: true, Placement: new Placement(new Vector3(0f, 0f, 3f), 0f)))!;
        Module = new UserActions(input) { OutsideSim = true };
        Natives.UserActions = Module;
        Module.Enable();
        if (Fake.BattleCharas.LocalPlayer is not FakeBattleChara chara) throw new InvalidOperationException("The local player has no fake character.");
        chara.EffectReceived += KeepCombo;
        Module.OnSessionStart();
        if (bossComesLate) Dummy.SetTargetable(false);
        Module.OnScenarioStart(start);
        Frame();
    }

    // The client keeps the combo the marker names; any other weaponskill or spell breaks it.
    private void KeepCombo(ActionEffectData effect)
    {
        var marker = (effect.Targets ?? []).SelectMany(t => t.Effects ?? []).FirstOrDefault(e => e.Type == 0x1B);
        if (marker.Type == 0x1B)
        {
            Client.ComboAction = marker.Value;
            Client.ComboTimer = ComboSeconds;
        }
        else if (Natives.Data.Action(effect.ActionId) is { ActionCategory: 2 or 3, PreservesCombo: false })
        {
            Client.ComboAction = 0;
            Client.ComboTimer = 0f;
        }
    }

    public JobGaugeManager Gauge => JobGaugeEdit.Snapshot();

    public uint Mana => self.Mana;

    // What the client shows on the player: the status list the module sent.
    public StatusSlot? Status(ushort statusId) => Fake.BattleCharas.LocalPlayer.FindStatus(statusId);
    public bool Has(ushort statusId) => Status(statusId) is not null;
    public int Stacks(ushort statusId) => Status(statusId)?.Param ?? 0;
    // As the status was last granted, not counted down since: the client shows a negative time, of one still to
    // land, as that time too.
    public float Remaining(ushort statusId) => MathF.Abs(Array.Find(Fake.BattleCharas.Player.StatusSlots, s => s.StatusId == statusId).RemainingTime);

    // What the client shows on the dummy, with who it is told applied each status.
    public StatusSlot? DummyStatus(ushort statusId) => Shown(Dummy, statusId);

    // What the client shows on anyone, once a press that gave it has landed.
    public StatusSlot? Shown(SimCharacter on, ushort statusId)
    {
        for (var waited = 0f; waited < LandsWithin && on.FindStatus(statusId) is { StartsIn: > 0f }; waited += frameSeconds) Frame();
        return on.Proxy?.FindStatus(statusId);
    }

    private const float LandsWithin = 3f;

    public uint PlayerEntityId => Fake.BattleCharas.LocalPlayer.EntityId;

    // Every other party member (party rigs only).
    public IEnumerable<SimCharacter> Others => Game.World.Party.ActiveMembers().Where(m => !ReferenceEquals(m, Player));

    // The recast the client shows for the action's group.
    public (float Elapsed, float Total) Recast(uint actionId) => Client.Recast(Client.RecastGroup(actionId));

    // Presses an action at the dummy (or `target`) as the client executes it, then lets `after`
    // seconds pass: the rest of a GCD by default.
    public void Press(uint actionId, ulong? target = null, float after = Gcd)
    {
        // The client's answer first, a plugin's hook included, then the module's refinement of it.
        var native = Client.AdjustedActionId(actionId);
        var id = input.AdjustActionId?.Invoke(native) ?? native;
        var targetId = target ?? (ulong)Dummy.GameObjectId;
        var row = Natives.Data.Action(id) ?? throw new ArgumentException($"No action {id}.");
        var cast = input.AdjustCastTime?.Invoke(ActionType.Action, id) is { } ms ? ms / 1000f : CastSeconds(id, row);
        Client.LastActionSequence++;
        if (row.CooldownGroup > 0 && row.RecastSeconds > 0f) Client.StartRecast(row.CooldownGroup - 1, row.RecastSeconds, row.MaxCharges);
        if (cast > 0f)
        {
            self.IsCasting = true;
            self.CastActionId = id;
            self.CurrentCastTime = 0f;
            self.TotalCastTime = cast;
        }
        input.Execute(id, targetId);
        var spent = 0f;
        // The client runs the bar itself, and the module resolves the cast a frame after it ends.
        while (cast > 0f && (self.IsCasting || spent < cast + frameSeconds))
        {
            Frame();
            spent += frameSeconds;
        }
        Wait(MathF.Max(after - spent, 0f));
    }

    // The client's own cast time: the sheet's, made instant by the statuses it reads itself.
    private float CastSeconds(uint id, ActionRow row)
    {
        if (row.CastSeconds <= 0f) return 0f;
        return Player.HasStatus(167) || Player.HasStatus(1211) ? 0f : row.CastSeconds;
    }

    // The client's own verdict on the button now, then the module's answer to it: 0 when usable, else
    // the refusal (572 for want of the right pet, 582 on recast).
    public uint Verdict(uint actionId)
    {
        var native = Client.ActionStatus(ActionType.Action, actionId, true);
        return input.AdjustActionStatus?.Invoke(ActionType.Action, actionId, true, native) ?? native;
    }

    // The client's own pet (UIState.Buddy.PetInfo) and the object Dalamud's PetBuddy resolves it to.
    public byte PetRow => Client.PetRow;
    public FakeCharacter? PetBuddy => Fake.BattleCharas.PetBuddyObject;

    // A pet command from the pet hotbar (UseAction type 11), at a world point for Place.
    public void PetCommand(uint petActionId, Vector3? location = null)
    {
        input.ExecutePet(petActionId, location);
        Frame();
    }

    // /statusoff on a status the client shows on the player.
    public bool StatusOff(ushort statusId)
    {
        var sent = input.StatusOff(Fake.BattleCharas.LocalPlayer, statusId);
        Frame();
        return sent;
    }

    // Called after every frame.
    public void Watch(Action onFrame) => watch += onFrame;
    private Action? watch;

    public bool Casting => self.IsCasting;

    // The dummy's attack on each of them, landing now.
    public void Strike(IEnumerable<SimCharacter> who, Severity? severity = null)
    {
        foreach (var member in who.ToList())
            Dummy.Cast(new EnemyAction(StrikeAction)
            {
                Cast = new() { CastSecondsOverride = 0f },
                Area = new() { CastTypeOverride = CastType.SingleTarget },
                Effects = [EnemyActionEffects.Damage(severity)],
                Timing = new() { ImpactDelay = 0f },
            }, member);
        Wait(0.1f);
    }

    private const uint StrikeAction = 31587;

    // The circles on the ground as the client draws them.
    public IEnumerable<AreaObjectSpawnConfig> Circles => Fake.EventObjects.Areas;

    public void Wait(float seconds)
    {
        var until = Time + seconds;
        while (Time < until - frameSeconds / 2) Frame();
    }

    public void Frame()
    {
        Time += frameSeconds;
        Client.Tick(frameSeconds);
        if (Client.ComboTimer > 0f)
        {
            Client.ComboTimer = MathF.Max(Client.ComboTimer - frameSeconds, 0f);
            if (Client.ComboTimer == 0f) Client.ComboAction = 0;
        }
        Fake.Frame(frameSeconds, dt =>
        {
            Module.Tick(dt);
            Game.Tick(dt);
        });
        watch?.Invoke();
    }

    public void Dispose()
    {
        Module.Dispose();
        Game.Dispose();
    }

    // The client's action hooks: each executed press, and the questions the module answers.
    private sealed class RotationInput : ILocalPlayerInput
    {
        public event Action<ActionType, uint, ulong, Vector3?>? ActionExecuted;
        public void Execute(uint actionId, ulong targetId) => ActionExecuted?.Invoke(ActionType.Action, actionId, targetId, null);
        public void ExecutePet(uint petActionId, Vector3? location) => ActionExecuted?.Invoke(ActionType.PetAction, petActionId, 0xE0000000, location);

        public bool MovementInputActive => false;
        public bool IsJumping => false;
        public bool IsAutoAttacking => false;
        public bool PollActionUsed() => false;
        public bool PollCancelCast() => false;
        public IReadOnlyCollection<(uint ActionId, ActionType Type)> RecentActions => [];
        public void Steer(Vector2? direction, float speed) { }
        public bool InputHeld { get; set; }
        public bool MovementHeld { get; set; }
        public bool BotPlays { get; set; }
        public bool Jump() => false;
        public Func<uint, uint?>? AdjustActionId { get; set; }
        public Func<ActionType, uint, int?>? AdjustCastTime { get; set; }
        public Func<ActionType, uint, bool, uint, uint?>? AdjustActionStatus { get; set; }
        public event Action<uint, uint>? StatusOffRequested;
        public event Action<Sign>? SignPlacedAgain { add { } remove { } }

        // As the client's ExecuteStatusOff: only a status it shows on the player goes to the server.
        public bool StatusOff(IBattleCharaProxy player, ushort statusId)
        {
            if (player.FindStatus(statusId) is null) return false;
            StatusOffRequested?.Invoke(statusId, 0xE0000000);
            return true;
        }
        public bool PressLimitBreakThree(ulong targetId, Vector3? worldLocation) => false;
        public void Dispose() { }
    }
}
