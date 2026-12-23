using Godot;
using System;
using System.Linq;

namespace SpaceFleet;

public partial class GameManager : Node
{
    [Signal] public delegate void MatchEndedEventHandler(bool victory);
    public static int SelectedLevelId { get; set; } = 1;
    private static bool _enterMatch;
    private static bool _forceMainMenu;
    private static bool _cliLevelApplied;
    private bool _quitting;
    private static bool _windowInitialized;
    private static MatchRules _nextRules = new(Mode: MatchMode.Classic, Fog: false);
    public MatchRules Rules { get; private set; } = null!;
    public Team LocalTeam { get; private set; }
    internal SandboxSession? Sandbox { get; private set; }
    internal void ControlSandboxSide(Team side)
    {
        if (Sandbox == null || Network.InMatch) return;
        InputController.ResetSandboxSelection();
        LocalTeam = side;
    }
    public MatchNetwork Network { get; private set; } = null!;
    public StrategicEconomy Strategy { get; private set; } = null!;
    public BaseStation Home => World.Bases[(int)LocalTeam];
    public int Difficulty { get; private set; }
    public LevelDefinition Level { get; private set; } = null!;
    public SettingsStore Settings { get; private set; } = null!;
    public AudioService Audio { get; private set; } = null!;
    public GameMenus Menus { get; private set; } = null!;
    public bool MainMenuOpen { get; private set; }
    public WorldManager World { get; private set; } = null!;
    public CombatSystem Combat { get; private set; } = null!;
    public EconomySystem Economy { get; private set; } = null!;
    public MatchReport Report { get; private set; } = new();
    private bool _recordMatches;
    public BlueprintLibrary Library { get; private set; } = null!;
    public EnemyAI AI { get; private set; } = null!;
    public CameraController Camera { get; private set; } = null!;
    public PlayerInput InputController { get; private set; } = null!;
    public GameHud Hud { get; private set; } = null!;
    public float Elapsed { get; private set; }
    public bool Finished { get; private set; }
    public bool Victory { get; private set; }
    public Team Winner { get; private set; } = Team.Neutral;
    public bool ManualPause { get; private set; }
    internal static readonly float[] Speeds = { .25f, .5f, 1, 2, 4, 8, 16 };
    public int SpeedIndex { get; private set; } = 2;
    internal static string SpeedLabel(int index) => $"×{Speeds[index]:0.##}";
    private int _normalTicks, _normalSteps;
    public bool ModalOpen { get; private set; }
    public int PlayerLosses { get; private set; }
    public int EnemyLosses { get; private set; }
    private const string TrialArg="--designer-trial=";
    internal bool IsDesignerTrial { get; private set; }
    internal static int LaunchDesignerTrial(Blueprint draft,bool check=false)
    {
        var args=new System.Collections.Generic.List<string>();
        if (OS.HasFeature("editor")) args.AddRange(new[]{ "--path",ProjectSettings.GlobalizePath("res://") });
        if (check || DisplayServer.GetName()=="headless")
            args.AddRange(new[]{ "--headless","--audio-driver","Dummy","--fixed-fps","60","--quit-after","1200" });
        args.Add("--");
        if (check) args.Add("--trial-check");
        args.Add(TrialArg+Convert.ToBase64String(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(draft)));
        return OS.CreateInstance(args.ToArray());
    }
    private static Blueprint? ReadTrial(string[] args)
    {
        var encoded=args.FirstOrDefault(a=>a.StartsWith(TrialArg,StringComparison.Ordinal));
        if (encoded==null || encoded.Length>16000) return null;
        try
        {
            var draft=System.Text.Json.JsonSerializer.Deserialize<Blueprint>(Convert.FromBase64String(encoded[TrialArg.Length..]));
            if (draft==null || draft.Id==null || (draft.Tier==0 ? draft.Validate() : draft.ValidateStrategic())!="") return null;
            return draft;
        }
        catch (Exception ex) when (ex is FormatException or System.Text.Json.JsonException) { return null; }
    }
    private void StartTrial(Blueprint draft)
    {
        Sandbox!.ClearMap();
        var spot=Level.BasePosition(Team.Player);
        Sandbox.Begin(new SandboxSession.Tool(SandboxSession.Action.Target,Team.Neutral));
        if (!Sandbox.Apply(spot,false)) { QuitGame(1); return; }
        var ship=World.SpawnShip(Team.Player,draft,spot+Vector2.Right*260);
        ship.Rotation=Mathf.Pi;
        World.RebuildSpatial();
        InputController.Select(new[]{ship});
        Camera.Focus((spot+ship.Position)/2);
        Camera.Position=Camera.TargetPosition;
        if (draft.Modules.Any(p=>ModuleCatalog.IsWeapon(p.Kind)))
            ship.GiveOrder(OrderKind.Attack,spot,Sandbox.Target);
        Hud.Notify(L.T("Испытание корабля · F2 открывает панель песочницы."));
    }
    public override void _Ready()
    {
        _normalTicks = Engine.PhysicsTicksPerSecond;
        _normalSteps = Engine.MaxPhysicsStepsPerFrame;
        GetWindow().Title = $"Space Fleet RTS · Alpha {VersionLabel}";
        ProcessMode = ProcessModeEnum.Always;
        GetTree().AutoAcceptQuit = false;
        var args = OS.GetCmdlineUserArgs();
        var serverArg = args.FirstOrDefault(a => a == "--dedicated" || a.StartsWith("--dedicated="));
        var trial=serverArg==null ? ReadTrial(args) : null;
        IsDesignerTrial=trial!=null;
        bool aiTest = args.Contains("--ai-test");
        bool mapTest = args.Contains("--map-test");
        bool strategicTest = args.Contains("--strategy-test") || aiTest || mapTest;
        bool hudTest = args.Contains("--hud-test");
        bool longMatch = args.Contains("--long-match-test");
        bool fleetPerf = args.Contains("--fleet-perf") || args.Contains("--battle-perf") || longMatch;
        bool netTest = args.Any(a => a.StartsWith("--network-test"));
        bool roomTest = args.Any(a => a.StartsWith("--room-test"));
        bool testing = strategicTest || hudTest || fleetPerf || netTest || roomTest || args.Any(a => a is "--self-test" or "--smoke-test" or "--feature-test" or "--systems-test" or "--blueprint-test" or "--playability-test" or "--window-test");
        bool strategicCapture = args.Contains("--strategy-visual");
        bool captureMode = args.Contains("--capture-qa") || args.Contains("--audio-qa") || strategicCapture;
        _recordMatches = !testing && !captureMode && !args.Contains("--language-test");
        int levelId = testing && !_enterMatch ? 2 : SelectedLevelId;
        if (!_cliLevelApplied) foreach (var arg in args) if (arg.StartsWith("--level=") && int.TryParse(arg[8..],out int id)) levelId = Mathf.Clamp(id,1,LevelCatalog.Count);
        _cliLevelApplied = true;
        Rules = hudTest || fleetPerf || strategicCapture || (strategicTest && !_enterMatch)
            ? new MatchRules(levelId,MatchMode.Attrition,true,3) : _nextRules with { Map = levelId };
        if (aiTest)
            Rules = Rules with { Mode = args.Contains("--control") ? MatchMode.Control : MatchMode.Attrition,
                Difficulty = args.Contains("--easy") ? 0 : args.Contains("--normal") ? 1 : args.Contains("--hard") ? 2 : 3 };
        if (mapTest) Rules = Rules with { Fog = false,Mode = args.Contains("--control") ? MatchMode.Control : MatchMode.Attrition };
        if ((mapTest || longMatch) && args.Contains("--five-v-five"))
            Rules = Rules with { Seats = MatchSeats.Custom,Positions = Enumerable.Range(0,10)
                .Select(i => new MatchSlot(i / 5,i == 2 ? -1 : 3)).ToArray() };
        if (IsDesignerTrial)
        {
            levelId=1;
            Rules=new MatchRules(levelId,MatchMode.Sandbox,Fog:false);
            _recordMatches=false;
        }
        Level = LevelCatalog.Get(levelId);
        if (Rules.Strategic) Level = Level.StrategicCopy();
        SelectedLevelId = levelId;
        Network = MatchNetwork.Get(this);
        if (Rules.Mode == MatchMode.Sandbox && !Network.InMatch)
        {
            Sandbox = new SandboxSession(this);
            Rules = Rules with { Fog = false, Positions = Enumerable.Range(0,SandboxSession.Teams)
                .Select(i => Sandbox.StartingSlots.ElementAtOrDefault(i) ?? new MatchSlot(i,-1)).ToArray() };
        }
        LocalTeam = Network.LocalTeam;
        if (!Network.InMatch && Rules.Positions != null) LocalTeam = (Team)Array.FindIndex(Rules.Positions,p => !p.Bot);
        Settings = new SettingsStore { Name = "Settings",StoragePath = serverArg != null ? "user://server-settings.cfg" : captureMode ? "user://test-capture-settings-v04.cfg" : testing ? (args.Contains("--feature-test") ? "user://test-feature-settings-v04.cfg" : "user://test-settings-v04.cfg") : "user://settings-v04.cfg" }; AddChild(Settings); Settings.LoadSettings();
        L.SetLanguage(testing || captureMode ? (args.Contains("--english") ? "en" : "ru") : Settings.Language);
        ModelPack.Activate(serverArg==null ? Settings.ModelPackName : "");
        RenderingServer.SetDefaultClearColor(Colors.Black);
        Difficulty = Rules.Strategic ? Rules.Difficulty : Settings.GetDifficulty(levelId);
        if (serverArg == null && (!testing || args.Contains("--window-test")) && !captureMode && !_windowInitialized) { Settings.ApplyWindow(); _windowInitialized = true; }
        Audio = new AudioService { Name = "AudioService" }; AddChild(Audio); Audio.Initialize(this,serverArg != null);
        Library = new BlueprintLibrary { Name = "BlueprintLibrary", StoragePath = serverArg != null ? "user://server-blueprints.json" : hudTest ? "user://test-hud-blueprints-v04.json" : args.Contains("--blueprint-test") ? "user://test-blueprint-library-v04.json" : captureMode ? "user://test-capture-blueprints-v04.json" : testing ? (args.Contains("--feature-test") ? "user://test-feature-blueprints-v04.json" : "user://test-blueprints-v04.json") : "user://blueprints-v04.json" }; AddChild(Library); Library.LoadLibrary();
        if (IsDesignerTrial)
        {
            Settings.StoragePath="user://trial-settings.cfg";
            Library.StoragePath="user://trial-blueprints.json";
        }
        World = new WorldManager { Name = "WorldManager", ProcessMode = ProcessModeEnum.Pausable }; AddChild(World);
        Economy = new EconomySystem { Name = "EconomySystem", ProcessMode = ProcessModeEnum.Pausable }; AddChild(Economy); Economy.Initialize(this);
        Combat = new CombatSystem { Name = "CombatSystem", ProcessMode = ProcessModeEnum.Pausable }; World.AddChild(Combat); Combat.Initialize(this);
        Strategy = new StrategicEconomy { Name = "StrategicEconomy" }; World.AddChild(Strategy); Strategy.Initialize(this);
        World.Initialize(this);
        if (Network.IsClient)
        {
            World.ProcessMode = ProcessModeEnum.Disabled;
            Combat.ProcessMode = ProcessModeEnum.Pausable;
            Combat.SetPhysicsProcess(false);
            Economy.ProcessMode = ProcessModeEnum.Disabled;
        }
        Camera = new CameraController { Name = "CameraController", ProcessMode = ProcessModeEnum.Always }; AddChild(Camera); Camera.Initialize(this);
        if (Rules.PositionCount > 1) AI = AddAI(Team.Enemy);
        if (Rules.Positions != null)
            foreach (var station in World.Bases.Where(b => b.Team != Team.Enemy && (Sandbox != null || Rules.Positions[(int)b.Team].Bot)))
                AddAI(station.Team);
        InputController = new PlayerInput { Name = "PlayerInput", ProcessMode = ProcessModeEnum.Always }; AddChild(InputController); InputController.Initialize(this);
        // A direct sandbox launch has no preceding menu scene to bind the session.
        if (IsDesignerTrial) Network.Attach(this);
        Hud = new GameHud { Name = "UI", ProcessMode = ProcessModeEnum.Always }; AddChild(Hud); Hud.Initialize(this);
        Menus = new GameMenus { Name = "Menus",ProcessMode = ProcessModeEnum.Always }; AddChild(Menus); Menus.Initialize(this);
        InputController.Select(World.Ships.Where(s => s.Team == LocalTeam));
        Hud.Notify(Rules.Mode switch
        {
            MatchMode.Control => L.T("Удерживайте точки. Побеждает сторона, набравшая 500 очков."),
            MatchMode.Attrition when World.Points.All(p => p.Guarded) => L.T("Жёлтые узлы под охраной. Постройте верфь и отправьте боевые корабли расчистить путь к руде."),
            MatchMode.Attrition => L.T("Строителем возведите шахты на рудных точках. Цель — вражеская база."),
            MatchMode.Sandbox => L.T("F2 — панель песочницы. ЛКМ по кораблю — взять управление."),
            _ => L.F("Захватите точки, постройте флот и уничтожьте красную базу. {0} — управление.",Settings.Keys.Label(ShortcutId.Help))
        },9);
        MainMenuOpen = _forceMainMenu || (captureMode && args.Contains("--menu-preview")) || !IsDesignerTrial && !testing && !captureMode && !_enterMatch && !args.Contains("--play") && !args.Contains("--start-paused");
        if (trial!=null) StartTrial(trial);
        if (args.Contains("--trial-check")) HudChecks.VerifyTrial(this);
        if (serverArg != null)
        {
            Engine.MaxFps = 60;
            Hud.ProcessMode = Menus.ProcessMode = InputController.ProcessMode = Camera.ProcessMode = ProcessModeEnum.Disabled;
            Hud.Hide(); Menus.Hide();
            UpdatePause();
        }
        else if (MainMenuOpen) { Hud.SetGameVisible(false); Menus.ShowMain(); UpdatePause(); }
        if (args.Contains("--start-paused")) TogglePause();
        if (args.Contains("--self-test") || args.Contains("--smoke-test"))
        {
            var checks = new SimulationChecks { ProcessMode = ProcessModeEnum.Always }; AddChild(checks);
            checks.Run(this, args.Contains("--self-test"));
        }
        if (args.Contains("--capture-qa"))
        {
            var capture = new VisualChecks { ProcessMode = ProcessModeEnum.Always }; AddChild(capture); capture.Run(this);
        }
        if (args.Contains("--feature-test")) { var checks = new FeatureChecks { ProcessMode = ProcessModeEnum.Always }; AddChild(checks); checks.Run(this); }
        if (args.Contains("--systems-test")) { var checks = new SystemsChecks { ProcessMode = ProcessModeEnum.Always }; AddChild(checks); checks.Run(this); }
        if (args.Contains("--blueprint-test")) { var checks = new BlueprintChecks { ProcessMode = ProcessModeEnum.Always }; AddChild(checks); checks.Run(this); }
        if (args.Contains("--playability-test")) { var checks = new PlayabilityChecks { ProcessMode = ProcessModeEnum.Always }; AddChild(checks); checks.Run(this); }
        if (args.Contains("--window-test")) { var checks = new WindowChecks { ProcessMode = ProcessModeEnum.Always }; AddChild(checks); checks.Run(this); }
        if (!IsDesignerTrial) Network.Attach(this);
        if (args.Contains("--language-test") && MainMenuOpen)
        {
            var checks = new LanguageChecks { ProcessMode = ProcessModeEnum.Always };
            AddChild(checks);
            checks.Run(this);
        }
        if (!MainMenuOpen) Report.Record(this);
        if (serverArg != null && !Network.Dedicated)
        {
            int port = serverArg.Contains('=') && int.TryParse(serverArg[(serverArg.IndexOf('=') + 1)..],out var number) ? number : MatchNetwork.Port;
            CallDeferred(MethodName.StartDedicatedServer,port);
        }
        if (roomTest)
        {
            var check = new RoomChecks { ProcessMode = ProcessModeEnum.Always };
            AddChild(check);
            check.Run(this,args);
        }
        if (hudTest) { var checks = new HudChecks { ProcessMode = ProcessModeEnum.Always }; AddChild(checks); checks.Run(this); }
        if (fleetPerf) { var benchmark = new FleetPerformance(); AddChild(benchmark); benchmark.Run(this,longMatch); }
        if (strategicCapture) { var checks = new VisualChecks { ProcessMode = ProcessModeEnum.Always }; AddChild(checks); checks.RunStrategy(this); }
        if (args.Contains("--audio-qa")) { var checks = new AudioChecks(); AddChild(checks); checks.Run(this); }
        if (strategicTest || netTest)
        {
            var checks = new StrategicChecks { ProcessMode = ProcessModeEnum.Always }; AddChild(checks);
            if (netTest) checks.NetworkTest(this,args);
            else if (mapTest) checks.RunMap(this);
            else if (aiTest) checks.RunOpening(this);
            else checks.Run(this);
        }
    }
    private EnemyAI AddAI(Team side)
    {
        var ai = new EnemyAI { Name = $"AI{(int)side}",ProcessMode = ProcessModeEnum.Pausable,Enabled = !Network.IsClient };
        AddChild(ai); ai.Initialize(this,side);
        return ai;
    }
    public override void _Process(double delta)
    {
        if (GetTree().Paused || Finished || MainMenuOpen) return;
        if (!Network.IsClient)
        {
            Elapsed += (float)delta;
            Report.Record(this);
        }
        Plating.SetTime(Elapsed);
        Combat.RefreshDamage(Elapsed);
        Strategy.RedrawConstructionEffects();
    }
    public void ApplyReplicaTime(float elapsed) => Elapsed = elapsed;
    public void TogglePause() => RequestTempo(SpeedIndex,!ManualPause);
    public void ChangeSpeed(int direction) => RequestTempo(SpeedIndex + Math.Sign(direction),ManualPause);

    private void RequestTempo(int index,bool pause)
    {
        if (Finished || ModalOpen || MainMenuOpen || index < 0 || index >= Speeds.Length) return;
        if (index>SpeedIndex && Speeds[index]>=8 && Settings.WarnFastSpeed)
        {
            Hud.ConfirmSpeed(index,pause);
            return;
        }
        SetRequestedTempo(index,pause);
    }

    internal void SetRequestedTempo(int index,bool pause)
    {
        if (Network.InMatch) Network.ProposeTempo(index,pause);
        else ApplyTempo(index,pause);
    }

    internal void ApplyTempo(int index,bool pause)
    {
        SpeedIndex = index;
        ManualPause = pause;
        UpdatePause();
    }

    public void SetModal(bool open) { ModalOpen = open; UpdatePause(); }
    private void UpdatePause()
    {
        GetTree().Paused = Finished || MainMenuOpen || ManualPause || (!Network.InMatch && ModalOpen);
        SetClock(GetTree().Paused ? 1 : Speeds[SpeedIndex]);
    }

    private void SetClock(float speed)
    {
        // Preserve the simulation step at every speed so shots and ships cannot skip collisions.
        Engine.TimeScale = speed;
        int factor = Math.Max(1,(int)speed);
        Engine.PhysicsTicksPerSecond = _normalTicks * factor;
        Engine.MaxPhysicsStepsPerFrame = Math.Max(_normalSteps,4 * factor);
    }

    internal static float RealDelta(double delta) => (float)(delta / Engine.TimeScale);
    public void OnShipLost(Team team) { if (team == Team.Player) PlayerLosses++; else EnemyLosses++; }
    public static string VersionLabel => ProjectSettings.GetSetting("application/config/version").AsString();
    public void EndMatch(bool victory)
        => EndMatch(victory ? LocalTeam : World.Bases.First(b => !Rules.Allied(b.Team,LocalTeam)).Team);
    public void EndMatch(Team winner,MatchReport? report = null)
    {
        // Clients wait for the full, reliable result even if the last snapshot shows a winner.
        if (Finished || (Network.IsClient && report == null)) return;
        if (report != null)
        {
            Report = report;
            Elapsed = report.Final.Time;
            for (int i=0;i<Rules.PositionCount;i++) Strategy.Score[i] = report.Final.Sides[i].Score;
        }
        else Report.Record(this,true);
        Finished = true; Winner = winner; Victory = Rules.Allied(winner,LocalTeam);
        if (_recordMatches && !Network.Dedicated) MatchArchive.Capture(this).Save();
        UpdatePause(); EmitSignal(SignalName.MatchEnded,Victory); Hud.ShowResult(Victory);
    }
    public void Restart() { if (Network.InMatch) ReturnToMainMenu(); else StartLevel(Level.Id); }
    public void StartMatch(MatchRules rules) { _nextRules = rules; StartLevel(rules.Map); }
    public void StartNetworkMatch(string payload) => StartMatch(System.Text.Json.JsonSerializer.Deserialize<MatchRules>(payload)!);
    private void StartDedicatedServer(int port)
    {
        if (!Network.StartDedicated(port,OS.GetCmdlineUserArgs().Contains("--loopback"))) GetTree().Quit(1);
    }
    public void ResetDedicated()
    {
        _nextRules = new(Mode: MatchMode.Classic,Fog: false);
        _enterMatch = false; _forceMainMenu = true;
        Reload();
    }
    public void StartLevel(int id) { SelectedLevelId = Mathf.Clamp(id,1,LevelCatalog.Count); _enterMatch = true; _forceMainMenu = false; Reload(); }
    public void ReturnToMainMenu() { if (IsDesignerTrial) { QuitGame(); return; } Network.Close(); _nextRules = new(Mode: MatchMode.Classic,Fog: false); _enterMatch = false; _forceMainMenu = true; Reload(); }
    private void Reload() { Settings.Save(); GetTree().Paused = false; SetClock(1); GetTree().ReloadCurrentScene(); }
    public async void QuitGame(int code = 0)
    {
        if (_quitting) return; _quitting = true; Settings.Save(); Audio.Shutdown();
        Network.Shutdown();
        // Let the audio mixer retire its playback voices before engine shutdown.
        for (int i = 0; i < 4; i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        GetTree().Quit(code);
    }
    public override void _Notification(int what) { if (what == NotificationWMCloseRequest && Audio != null) QuitGame(); }
    public override void _ExitTree() { SetClock(1); if (Settings != null && GodotObject.IsInstanceValid(Settings)) Settings.Save(); VisualStyle.ReleaseResources(); }
}
