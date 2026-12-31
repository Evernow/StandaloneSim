using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// The game client behind Natives for a headless run. A multiplayer test runs one per client and
// Activates whichever it is driving.
internal sealed class FakeGame
{
    public SimTimeline Timeline { get; } = new();
    public FakeBattleCharas BattleCharas { get; }
    public FakeEventObjects EventObjects { get; }
    public FakeFramework Framework { get; } = FakeFramework.Create();
    public FakeZoneControl Zone { get; }
    public FakeArena Arena { get; }
    public FakeMapEffects MapEffects { get; }
    public FakeUserActions UserActions { get; } = new();
    public FakeLocalPlayerInput PlayerInput { get; }
    public FakeReadyCheck ReadyCheck { get; } = new();
    public FakePlayerConditions PlayerConditions { get; }
    public FakePlayerActionState PlayerActionState { get; }
    public FakePartyHud PartyHud { get; }
    public FakeMarkings Markings { get; }
    public FakeChat Chat { get; }
    public FakeEmotes Emotes { get; }
    public FakeWeapon Weapon { get; }
    public FakeInactivityTimer InactivityTimer { get; }
    public FakeMusicOutput Music { get; } = new();

    private readonly FakeRsvFunctions rsv;
    private readonly DataminingGameData data;
    private readonly FakeLayoutFunctions layout = new();
    private readonly FakeInstanceContentDirector director;
    private readonly FakeRsfFunctions rsf;
    private readonly FakeHaterList haterList;
    public FakeHaterList Haters => haterList;
    private readonly FakeLimitBreakController limitBreak;
    private readonly FakeWaymarks waymarks;
    private readonly FakeBgm bgm;

    private FakeGame()
    {
        rsv = new FakeRsvFunctions(Timeline);
        rsf = new FakeRsfFunctions(Timeline);
        Markings = new FakeMarkings(Timeline);
        waymarks = new FakeWaymarks(Timeline, Markings);
        data = new DataminingGameData(rsv);
        BattleCharas = new FakeBattleCharas(Timeline) { Markings = Markings };
        Emotes = new FakeEmotes(BattleCharas, Timeline);
        Weapon = new FakeWeapon(BattleCharas, Timeline);
        PartyHud = new FakePartyHud(BattleCharas);
        Chat = new FakeChat(Timeline);
        PlayerActionState = new FakePlayerActionState(BattleCharas);
        Arena = new FakeArena(() => Timeline.Clock(), () => Zone!.HasLoaded);
        EventObjects = new FakeEventObjects(Timeline, Arena);
        MapEffects = new FakeMapEffects(Timeline, Arena, () => Zone!.HasLoaded);
        Zone = new FakeZoneControl(BattleCharas.Player, Arena, BattleCharas.AttackLists, Timeline);
        InactivityTimer = new FakeInactivityTimer(Zone);
        PlayerInput = new FakeLocalPlayerInput(BattleCharas, UserActions) { Pressed = Zone.NoteBusy, TookOff = Emotes.EndLoop };
        Zone.Airborne = () => PlayerInput.IsJumping;
        Markings.PlacedAgain = PlayerInput.PlaceSignAgain;
        Zone.Posing = () => Emotes.InLoop;
        limitBreak = new FakeLimitBreakController(BattleCharas.Player);
        PlayerConditions = new FakePlayerConditions(Timeline);
        director = new FakeInstanceContentDirector(Zone, Arena, BattleCharas.AttackLists, Timeline);
        haterList = new FakeHaterList(Timeline);
        bgm = new FakeBgm(Timeline, Music);
    }

    public static FakeGame Install()
    {
        var game = Create();
        game.Activate();
        return game;
    }

    public static FakeGame Create() => new();

    // Points Natives and Plugin.Framework at this client's fakes.
    public void Activate()
    {
        Natives.Data = data;
        Natives.BattleCharas = BattleCharas;
        Natives.EventObjects = EventObjects;
        Natives.PlayerInput = PlayerInput;
        Natives.UserActions = UserActions;
        Natives.Zone = Zone;
        Natives.MapEffects = MapEffects;
        Natives.Layout = layout;
        Natives.Director = director;
        Natives.Rsv = rsv;
        Natives.Rsf = rsf;
        Natives.PartyHud = PartyHud;
        Natives.HaterList = haterList;
        Natives.PlayerConditions = PlayerConditions;
        Natives.LimitBreak = limitBreak;
        Natives.PlayerActionState = PlayerActionState;
        Natives.Waymarks = waymarks;
        Natives.Markings = Markings;
        Natives.Emotes = Emotes;
        Natives.Weapon = Weapon;
        Natives.Chat = Chat;
        Natives.Bgm = bgm;
        Natives.ReadyCheck = ReadyCheck;
        Natives.InactivityTimer = InactivityTimer;
        DalamudServices.Install(nameof(Plugin.Framework), Framework);
    }

    // One client frame in the real order: Dalamud drains queued Framework.Run work, then raises
    // Update (the plugin, UserActions first), then the game runs its own update (cast bars,
    // carries, spawns, the inactivity count, the music).
    public void Frame(float deltaSeconds, Action<float> update)
    {
        Framework.RunPending();
        PlayerInput.Tick();
        update(deltaSeconds);
        WalkSteeredPlayer(deltaSeconds);
        PlayerInput.Fly(deltaSeconds);
        if (BattleCharas.Player.IsCasting) Zone.NoteBusy();
        BattleCharas.Tick(deltaSeconds);
        InactivityTimer.Tick(deltaSeconds);
        Music.Tick(deltaSeconds);
    }

    private void WalkSteeredPlayer(float deltaSeconds)
    {
        if (PlayerInput.Walk is not var (dir, speed)) return;
        var player = BattleCharas.Player;
        if (player.Statuses.Values.Any(s => s.StatusId == ThinIce))
        {
            SlideOnThinIce(player, dir);
            return;
        }
        var step = dir * speed * deltaSeconds;
        player.Position += new System.Numerics.Vector3(step.X, 0f, step.Y);
        player.Rotation = MathF.Atan2(dir.X, dir.Y);
    }

    private const ushort ThinIce = 911;
    private const float ThinIceSlideSpeed = 20f;

    // The client's own slide: along the movement input, the status's param in tenths of a yalm, deaf
    // to input until it stops. A key still held then starts the next one.
    private static void SlideOnThinIce(FakeCharacter player, System.Numerics.Vector2 dir)
    {
        if (player.Sliding) return;
        var distance = player.Statuses.Values.First(s => s.StatusId == ThinIce).Param / 10f;
        player.StartSlide(player.Position + new System.Numerics.Vector3(dir.X, 0f, dir.Y) * distance, MathF.Atan2(dir.X, dir.Y), distance / ThinIceSlideSpeed);
    }
}
