using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace SpaceFleet;

public partial class PlayerInput : Node
{
    private const ulong FormationHoldMs = 320;
    private const float DragThreshold = 7;
    public List<ShipController> Selected { get; } = new();
    public bool Dragging { get; private set; }
    public Vector2 DragStart { get; private set; }
    public Vector2 DragCurrent { get; private set; }
    public bool FormationMode { get; private set; }
    public bool FormationDragging { get; private set; }
    public bool PatrolMode { get; private set; }
    private readonly List<Vector2> _patrolPoints = new();
    public IReadOnlyList<Vector2> PatrolPoints => _patrolPoints;
    public Vector2 FormationCenter { get; private set; }
    public float FormationFacing { get; private set; }
    private readonly List<Shipyard> _selectedYards = new();
    public IReadOnlyList<Shipyard> SelectedYards => _selectedYards;
    public bool YardFocused => _selectedYards.Count > 0;
    public BaseStation? SelectedBase { get; private set; }
    private bool _doubleClick;
    private ulong? _formationHoldStart;
    public bool AttackMode { get; private set; }
    public bool RallyMode { get; private set; }
    public bool BuildYardMode { get; private set; }
    public Shipyard SelectedYard { get; private set; } = null!;
    public RepairDock? SelectedRepairDock { get; private set; }
    public Installation? SelectedInstallation { get; private set; }
    private readonly List<Installation> _structures = new();
    public IReadOnlyList<Installation> Structures => _structures;
    public bool SalvageMode { get; private set; }
    public bool AssistMode { get; private set; }
    public Vector2? SalvageCenter { get; private set; }
    public bool DismantleMode { get; private set; }
    private InstallationKind? _placing;
    public bool PlacementDragging { get; private set; }
    public Vector2 PlacementStart { get; private set; }
    private Vector2 _placementEnd;
    public InstallationKind? Placement => _placing;
    public bool HasBuilderSelected => _game.Rules.Strategic && !GodotObject.IsInstanceValid(SelectedRepairDock)
        && Selected.Any(s => GodotObject.IsInstanceValid(s) && s.CanBuild);
    public IEnumerable<Vector2> PlacementSites()
    {
        var target = _game.World.GetGlobalMousePosition();
        if (PlacementDragging) return StrategicEconomy.Row(PlacementStart,_placementEnd);
        if (_placing == InstallationKind.Mine)
        {
            var deposit = _game.World.Points.MinBy(p => p.Position.DistanceSquaredTo(target));
            if (deposit != null && deposit.Position.DistanceTo(target) <= CapturePoint.CaptureRadius) target = deposit.Position;
        }
        return new[] { _game.Strategy.BlueprintAt(target,_placing)?.Site ?? target };
    }
    public void Place(InstallationKind kind)
    {
        if (!HasBuilderSelected) return;
        if (_placing == null) CancelMode();
        PlacementDragging = false;
        _placing = kind;
        string location = kind == InstallationKind.Mine ? L.T("ЛКМ по месторождению.") : L.T("Протяните ЛКМ, чтобы поставить ряд.");
        _game.Hud.Notify(L.F("{0} Shift+ЛКМ — добавить в очередь.",location));
    }
    public void StartDismantle()
    {
        if (!Selected.Any(s => s.CanBuild)) return;
        CancelMode();
        DismantleMode = true;
        _game.Hud.Notify(L.T("ЛКМ по своей постройке или чертежу — разобрать. Shift добавит разбор в очередь."));
    }
    public void StartAssist()
    {
        if (!HasBuilderSelected) return;
        CancelMode();
        AssistMode = true;
        _game.Hud.Notify(L.T("ЛКМ по другому сборщику — помочь со всем планом строительства. Shift — добавить в очередь."));
    }
    public void StartSalvage()
    {
        if (!Selected.Any(s => s.CanBuild)) return;
        CancelMode();
        SalvageMode = true;
        _game.Hud.Notify(L.T("Зажмите ЛКМ в центре и потяните до края зоны. Shift — добавить в очередь."));
    }
    [Signal] public delegate void YardSelectionChangedEventHandler();
    public Vector2 LastOrderPosition { get; private set; }
    public float LastOrderTime { get; private set; } = -100;
    public bool LastOrderAttack { get; private set; }
    private GameManager _game = null!;
    private readonly Dictionary<Team,Dictionary<Key,List<ShipController>>> _sideGroups = new();
    private Dictionary<Key,List<ShipController>> _groups
    {
        get
        {
            if (!_sideGroups.TryGetValue(_game.LocalTeam,out var groups))
                _sideGroups[_game.LocalTeam] = groups = new();
            return groups;
        }
    }
    private int _lastGroup;
    private ulong _lastGroupTime;
    public int GroupSize(int number) => _groups.TryGetValue((Key)((int)Key.Key0 + number),out var group) ? group.Count(s => GodotObject.IsInstanceValid(s) && s.Alive) : 0;
    public Blueprint? GroupDesign(int number) => _groups.TryGetValue((Key)((int)Key.Key0 + number),out var group)
        ? group.FirstOrDefault(s => GodotObject.IsInstanceValid(s) && s.Alive)?.Design : null;
    public void StoreGroup(int number,bool append = false)
    {
        if (Selected.Count == 0) return;
        var key = (Key)((int)Key.Key0 + number);
        if (!append || !_groups.ContainsKey(key)) _groups[key] = new();
        foreach (var ship in Selected) if (!_groups[key].Contains(ship)) _groups[key].Add(ship);
        _game.Hud.Notify(L.F("Группа {0} · состав: {1}. {2} — выбрать, дважды — камера.",number,GroupSize(number),number));
    }
    public void RemoveGroup(int number)
    {
        _groups.Remove((Key)((int)Key.Key0 + number));
        if (_lastGroup == number) _lastGroup = 0;
    }
    public void RecallGroup(int number,bool append = false)
    {
        if (_groups.TryGetValue((Key)((int)Key.Key0 + number),out var group)) Select(group.Where(s => GodotObject.IsInstanceValid(s) && s.Alive),append);
        ulong now = Time.GetTicksMsec(); if (_lastGroup == number && now - _lastGroupTime < 400) FocusSelected(); _lastGroup = number; _lastGroupTime = now;
    }
    public void Initialize(GameManager game)
    {
        _game = game;
        var yard = game.World.YardsFor(game.LocalTeam).FirstOrDefault();
        if (yard != null) SelectedYard = yard;
    }
    public void SelectYard(Shipyard yard,bool append = false)
    {
        if (yard.Team != _game.LocalTeam) return;
        if (!append || Selected.Count > 0) Select(Array.Empty<ShipController>());
        if (append && _selectedYards.Remove(yard))
        {
            yard.Selected = false; yard.QueueRedraw();
            if (YardFocused) SelectedYard = _selectedYards[0];
        }
        else
        {
            _selectedYards.Add(yard);
            SelectedYard = yard; yard.Selected = true; yard.QueueRedraw();
        }
        EmitSignal(SignalName.YardSelectionChanged);
    }
    public void Select(IEnumerable<ShipController> ships, bool append = false)
    {
        ClearContext();
        if (!append) { foreach (var s in Selected.Where(GodotObject.IsInstanceValid)) { s.Selected = false; s.QueueRedraw(); } Selected.Clear(); }
        foreach (var s in ships.Where(s => s.Alive && s.Team == _game.LocalTeam).Distinct())
            if (!Selected.Contains(s)) { Selected.Add(s); s.Selected = true; s.QueueRedraw(); }
    }
    public override void _Process(double delta)
    {
        Selected.RemoveAll(s => !GodotObject.IsInstanceValid(s) || !s.Alive);
        if (_selectedYards.RemoveAll(y => !GodotObject.IsInstanceValid(y) || y.IsQueuedForDeletion()) > 0 && YardFocused)
            SelectedYard = _selectedYards[0];
        if (_structures.RemoveAll(s => !GodotObject.IsInstanceValid(s) || s.IsQueuedForDeletion() || !s.Alive) > 0)
            SelectedInstallation = _structures.FirstOrDefault();
        if (SelectedBase is { Alive: false }) SelectedBase = null;
        if (!GodotObject.IsInstanceValid(SelectedRepairDock)) SelectedRepairDock = null;
        UpdateFormationHold();
    }
    private void ClearContext()
    {
        SelectedInstallation = null; SelectedBase = null;
        _structures.Clear();
        foreach (var yard in _selectedYards.Where(GodotObject.IsInstanceValid)) { yard.Selected = false; yard.QueueRedraw(); }
        _selectedYards.Clear();
        if (GodotObject.IsInstanceValid(SelectedRepairDock)) { SelectedRepairDock!.Selected = false; SelectedRepairDock.QueueRedraw(); }
        SelectedRepairDock = null;
    }
    public void CancelMode()
    {
        _game.Sandbox?.Cancel();
        _patrolPoints.Clear();
        AttackMode = RallyMode = BuildYardMode = Dragging = FormationMode = FormationDragging = PatrolMode = false;
        _placing = null;
        DismantleMode = false;
        AssistMode = false;
        SalvageMode = false;
        SalvageCenter = null;
        PlacementDragging = false;
        _formationHoldStart = null;
    }
    internal void ResetSandboxSelection(bool clearGroups = false)
    {
        CancelMode();
        Select(Array.Empty<ShipController>());
        SelectedYard = null!;
        if (clearGroups) _sideGroups.Clear();
        _lastGroup = 0;
    }
    public void StartFormation()
    {
        if (Selected.Count == 0) return;
        CancelMode(); FormationMode = true;
        _game.Hud.Notify(L.T("Зажмите ЛКМ на месте построения и потяните в сторону, куда должен смотреть строй."));
    }
    public void StartPatrol()
    {
        if (Selected.Count == 0) return;
        CancelMode(); PatrolMode = true;
        _game.Hud.Notify(L.T("Патруль · ЛКМ — первая точка. ПКМ или Esc — отмена."));
    }
    public void AddPatrolPoint(Vector2 world,bool extend)
    {
        if (!PatrolMode) return;
        world = _game.World.ClampPosition(world,0);
        if (_patrolPoints.Count > 0 && _patrolPoints[^1].DistanceTo(world) < 20) return;
        _patrolPoints.Add(world);
        if (_patrolPoints.Count == 1 || extend && _patrolPoints.Count < FleetOrders.MaxPatrolPoints)
        {
            _game.Hud.Notify(L.T("Патруль · Shift+ЛКМ — ещё точка. ЛКМ — последняя. ПКМ — отмена."));
            return;
        }
        _game.Network.Patrol(Selected,_patrolPoints);
        CancelMode();
        _game.Hud.Notify(L.T("Патруль начат."));
    }
    public void SetAttackMode() { CancelMode(); AttackMode = true; _game.Hud.Notify(L.T("Укажите цель или точку атаки левой кнопкой. Esc — отмена.")); }
    public void SetRallyMode() { CancelMode(); RallyMode = true; _game.Hud.Notify(L.T("Укажите общую точку сбора выбранных верфей.")); }
    public void SetBuildYardMode()
    {
        if (_game.Rules.Strategic) { Place(InstallationKind.Yard1); return; }
        if (_game.World.YardsFor(Team.Player).Count() >= 2) { _game.Hud.Notify(L.T("Обе верфи уже построены.")); return; }
        if (_game.Economy.Resources(Team.Player) < WorldManager.ExtraYardCost) { _game.Hud.Notify(L.T("Для второй верфи нужно 2000 ресурсов.")); return; }
        CancelMode(); BuildYardMode = true; _game.Hud.Notify(L.T("Выберите свободную площадку в радиусе 650 м от базы. ЛКМ — строить; Esc — отмена."),8);
    }
    public void Hold() { _game.Network.Order(Selected,OrderKind.Hold,Vector2.Zero); _game.Hud.Notify(L.T("Удержание позиции")); }
    public void Stop() { _game.Network.Order(Selected,OrderKind.Idle,Vector2.Zero); _game.Hud.Notify(L.T("Приказ остановки")); }
    public void SelectStructures(IEnumerable<Installation> structures)
    {
        var valid = structures.Where(s => GodotObject.IsInstanceValid(s) && s.Alive && s.Team == _game.LocalTeam).ToArray();
        Select(Array.Empty<ShipController>());
        _structures.AddRange(valid);
        SelectedInstallation = _structures.FirstOrDefault();
    }
    public void SelectAll() => Select(_game.World.Ships.Where(s => s.Team == _game.LocalTeam));
    public void SelectRepairDock(RepairDock dock)
    {
        if (dock.Team != _game.LocalTeam) return;
        if (_game.Rules.Strategic) Select(Array.Empty<ShipController>());
        else ClearContext();
        SelectedRepairDock = dock; dock.Selected = true; dock.QueueRedraw();
        SelectedInstallation = _game.Strategy.Installations.Find(s => s.Dock == dock);
        if (SelectedInstallation != null) _structures.Add(SelectedInstallation);
        _game.Hud.Notify(_game.Rules.Strategic ? L.T("Ремонт расходует сплав. Боезапас пополняется бесплатно даже при выключенном ремонте.")
            : L.F("Выделите корабли и нажмите {0} либо ПКМ по верфи. Ремонт — за ресурсы и время.",_game.Settings.Keys.Label(ShortcutId.Repair)),5);
    }
    public void RepairSelected()
    {
        if (Selected.Count == 0) { _game.Hud.Notify(L.T("Сначала выделите корабли для ремонта.")); return; }
        var dock = SelectedRepairDock ?? _game.World.RepairDocks.Where(d => d.Team == _game.LocalTeam).OrderByDescending(d => d.RepairEnabled).ThenBy(d => d.Position.DistanceSquaredTo(Selected[0].Position)).FirstOrDefault();
        if (dock == null || !GodotObject.IsInstanceValid(dock)) { _game.Hud.Notify(L.T("Постройте ремонтную станцию.")); return; }
        if (!dock.RepairEnabled) { _game.Hud.Notify(L.T("Ремонт выключен")); return; }
        _game.Network.Order(Selected,OrderKind.Repair,dock.Position);
        _game.Hud.Notify(L.T("Корабли направлены на ремонт. Оплата по мере восстановления деталей."));
    }
    public void FocusSelected()
    {
        if (Selected.Count > 0) _game.Camera.Focus(Selected.Aggregate(Vector2.Zero,(v,s) => v + s.Position) / Selected.Count);
        else _game.Camera.Focus(_game.Home.Position);
    }
    public override void _Input(InputEvent @event)
    {
        if (_game.Network.Reconnecting) return;
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.F11)
            {
                _game.Settings.ToggleFullscreen(); return;
            }
            if (key.Keycode == Key.Escape)
            {
                if (!_game.ModalOpen && !_game.MainMenuOpen && _game.Hud.Admin?.Dismiss() == true)
                { GetViewport().SetInputAsHandled(); return; }
                if (_game.Menus.HandleEscape()) { GetViewport().SetInputAsHandled(); return; }
                if (_game.ModalOpen) _game.Hud.CloseModal();
                else if (AttackMode || RallyMode || BuildYardMode || _placing != null || FormationMode || PatrolMode || DismantleMode || SalvageMode || AssistMode) CancelMode();
                else _game.Menus.OpenMatchMenu();
                GetViewport().SetInputAsHandled(); return;
            }
            if (_game.ModalOpen || _game.MainMenuOpen || GetViewport().GuiGetFocusOwner() is LineEdit) return;
            var physical = GameBindings.Physical(key);
            if (key.Keycode == Key.F2 && _game.Hud.Admin is { } admin)
            {
                admin.Toggle();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.CtrlPressed && physical == Key.A) { SelectAll(); GetViewport().SetInputAsHandled(); return; }
            if (_game.Settings.Keys.Find(physical) is { } action)
            {
                switch (action)
            {
                    case ShortcutId.Build: _game.Hud.BuildOrShowYard(); break;
                    case ShortcutId.Dismantle: if (HasBuilderSelected) StartDismantle(); break;
                    case ShortcutId.Salvage: if (HasBuilderSelected) StartSalvage(); break;
                    case ShortcutId.Cancel: CancelMode(); break;
                    case ShortcutId.Pause: _game.TogglePause(); break;
                    case ShortcutId.Slower: _game.ChangeSpeed(-1); break;
                    case ShortcutId.Faster: _game.ChangeSpeed(1); break;
                    case ShortcutId.Designer: _game.Hud.OpenDesigner(); break;
                    case ShortcutId.Hold: Hold(); break;
                    case ShortcutId.Stop: CancelMode(); Stop(); break;
                    case ShortcutId.Focus: FocusSelected(); break;
                    case ShortcutId.Home: _game.Camera.Focus(_game.Home.Position); break;
                    case ShortcutId.Help: _game.Hud.ShowHelp(); break;
                    case ShortcutId.Attack: SetAttackMode(); break;
                    case ShortcutId.Yard: SetBuildYardMode(); break;
                    case ShortcutId.Repair: RepairSelected(); break;
                    case ShortcutId.Patrol: StartPatrol(); break;
                    case ShortcutId.Formation: StartFormation(); break;
                    default: return;
                }
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode >= Key.Key1 && key.Keycode <= Key.Key9)
            {
                int number = (int)key.Keycode - (int)Key.Key0;
                if (key.CtrlPressed || key.ShiftPressed) StoreGroup(number,key.CtrlPressed && key.ShiftPressed);
                else RecallGroup(number);
                GetViewport().SetInputAsHandled(); return;
            }
        }
        if (_game.Sandbox is { ShipOrigin:not null } sandbox &&
            @event is InputEventMouseButton { ButtonIndex:MouseButton.Left,Pressed:false } releaseShip)
        {
            sandbox.FinishShip(releaseShip.Position,releaseShip.ShiftPressed);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (SalvageCenter is { } center && @event is InputEventMouseButton { ButtonIndex: MouseButton.Left,Pressed: false } releaseArea)
        {
            var edge = _game.World.GetCanvasTransform().AffineInverse() * releaseArea.Position;
            _game.Network.ClearArea(Selected,center,Mathf.Max(1,center.DistanceTo(edge)),releaseArea.ShiftPressed);
            CancelMode();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (FormationDragging)
        {
            if (@event is InputEventMouseMotion motionEvent) AimFormation(motionEvent.Position);
            if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left,Pressed: false } end)
            {
                AimFormation(end.Position);
                _game.Network.Formation(Selected,FormationCenter,FormationFacing);
                CancelMode();
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if (PlacementDragging)
        {
            if (@event is InputEventMouseMotion position)
                _placementEnd = _game.World.GetCanvasTransform().AffineInverse() * position.Position;
            if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left,Pressed: false } releasePlacement)
            {
                var end = _game.World.GetCanvasTransform().AffineInverse() * releasePlacement.Position;
                SubmitPlacement(PlacementStart,end,releasePlacement.ShiftPressed);
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if (!Dragging) return;
        if (@event is InputEventMouseMotion motion)
        {
            UpdateFormationHold();
            if (FormationDragging) AimFormation(motion.Position);
            else
            {
                DragCurrent = motion.Position;
                if (DragStart.DistanceTo(DragCurrent) >= DragThreshold) _formationHoldStart = null;
            }
        }
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } release)
        {
            DragCurrent = release.Position; FinishSelection(release.ShiftPressed); GetViewport().SetInputAsHandled();
        }
    }
    private void UpdateFormationHold()
    {
        if (_formationHoldStart is not { } since || Time.GetTicksMsec() - since < FormationHoldMs) return;
        _formationHoldStart = null;
        if (Selected.Count < 2) return;
        Dragging = false;
        BeginFormationDrag(FormationCenter);
    }

    private void BeginFormationDrag(Vector2 world)
    {
        FormationMode = FormationDragging = true;
        FormationCenter = world;
        FormationFacing = Selected.Count > 0 ? Selected[0].Rotation : 0;
    }

    private void AimFormation(Vector2 screen)
    {
        var world = _game.World.GetCanvasTransform().AffineInverse() * screen;
        if (world.DistanceSquaredTo(FormationCenter) > 25) FormationFacing = (world - FormationCenter).Angle();
    }
    public override void _UnhandledInput(InputEvent @event)
    {
        if (_game.Network.Reconnecting || _game.ModalOpen || _game.Finished || _game.MainMenuOpen) return;
        if (@event is not InputEventMouseButton { Pressed: true } b) return;
        Vector2 world = _game.World.GetCanvasTransform().AffineInverse() * b.Position;
        if (_game.Sandbox is { Active:not null } sandbox && b.ButtonIndex is MouseButton.Left or MouseButton.Right)
        {
            if (b.ButtonIndex == MouseButton.Right) sandbox.Cancel();
            else if (sandbox.Active.Mode==SandboxSession.Action.Ship) sandbox.StartShip(world,b.Position);
            else sandbox.Apply(world,b.ShiftPressed);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (b.ButtonIndex == MouseButton.Left)
        {
            if (AssistMode)
            {
                if (ShipAt(world) is { CanBuild: true } lead)
                {
                    _game.Network.AssistBuilder(Selected,lead.Serial,b.ShiftPressed);
                    CancelMode();
                }
                else _game.Hud.Notify(L.T("Выберите другого сборщика."));
                GetViewport().SetInputAsHandled();
                return;
            }
            if (SalvageMode)
            {
                SalvageCenter = world;
                GetViewport().SetInputAsHandled(); return;
            }
            if (DismantleMode)
            {
                var target = _game.Strategy.Installations.Where(s => s.Alive && s.Team == _game.LocalTeam &&
                    (s.Position.DistanceTo(world) < 80 || s.Yard?.ContainsPoint(world) == true)).MinBy(s => s.Position.DistanceSquaredTo(world));
                if (target != null) _game.Network.Dismantle(Selected,target,b.ShiftPressed);
                else if (_game.Strategy.BlueprintAt(world) is { } plan)
                    _game.Network.DismantleSite(Selected,plan.Id,b.ShiftPressed);
                else { _game.Hud.Notify(L.T("Укажите свою постройку или чертёж.")); GetViewport().SetInputAsHandled(); return; }
                if (!b.ShiftPressed) CancelMode();
                GetViewport().SetInputAsHandled(); return;
            }
            if (FormationMode)
            {
                BeginFormationDrag(world);
                GetViewport().SetInputAsHandled(); return;
            }
            if (PatrolMode)
            {
                AddPatrolPoint(world,b.ShiftPressed);
                GetViewport().SetInputAsHandled(); return;
            }
            if (_placing is { } kind)
            {
                if (kind == InstallationKind.Mine) SubmitPlacement(world,world,b.ShiftPressed);
                else { PlacementDragging = true; PlacementStart = _placementEnd = world; }
                GetViewport().SetInputAsHandled(); return;
            }
            if (BuildYardMode)
            {
                if (_game.World.TryBuildYard(Team.Player,world,out string message)) { SelectYard(_game.World.YardsFor(Team.Player).Last()); BuildYardMode = false; }
                _game.Hud.Notify(message); return;
            }
            if (RallyMode) { SetRallyPoint(world); GetViewport().SetInputAsHandled(); return; }
            if (AttackMode) { Command(world,true,b.ShiftPressed); if (!b.ShiftPressed) AttackMode = false; return; }
            Dragging = true; _doubleClick = b.DoubleClick; DragStart = DragCurrent = b.Position;
            if (!b.ShiftPressed && !b.DoubleClick && Selected.Count >= 2 && !HasSelectableAt(world))
            {
                FormationCenter = world;
                _formationHoldStart = Time.GetTicksMsec();
            }
            GetViewport().SetInputAsHandled();
        }
        if (b.ButtonIndex == MouseButton.Right)
        {
            if (PatrolMode || _placing != null || DismantleMode || SalvageMode || AssistMode) CancelMode();
            else if ((SelectedBase!=null || _structures.Any(s=>s.HasGun)) &&
                _game.World.TargetAt(_game.LocalTeam,world) is { } hostile)
                _game.Network.TurretOrder(_structures,hostile,b.ShiftPressed,SelectedBase!=null);
            else if (_structures.Any(s => s.Dock != null) && DamagedBuildingAt(world) is { } building)
            {
                var repair = _structures.Where(s => s.Dock != null && s != building)
                    .MinBy(s => s.Position.DistanceSquaredTo(building.Position)) ?? building;
                _game.Network.PrioritizeRepair(repair,building);
            }
            else if (ShipAt(world) is { } target && _structures.Any(s => s.Dock != null))
            {
                var repair = _structures.Where(s => s.Dock != null).MinBy(s => s.Position.DistanceSquaredTo(target.Position))!;
                _game.Network.PrioritizeRepair(repair,target);
            }
            else if (YardFocused && GodotObject.IsInstanceValid(SelectedYard)) SetRallyPoint(world);
            else if (!b.ShiftPressed && (SelectedBase!=null || _structures.Any(s=>s.HasGun)))
                _game.Network.TurretOrder(_structures,null,false,SelectedBase!=null);
            else { CancelMode(); Command(world,false,b.ShiftPressed); }
            GetViewport().SetInputAsHandled();
        }
    }
    public void SubmitPlacement(Vector2 start,Vector2 end,bool append)
    {
        if (_placing is { } kind)
            _game.Network.BuildRow(Selected.Where(s => s.CanBuild),kind,start,end,append);
        PlacementDragging = false;
        if (!append) CancelMode();
    }

    private void SetRallyPoint(Vector2 at)
    {
        CancelMode();
        foreach (var yard in _selectedYards.Where(GodotObject.IsInstanceValid)) _game.Network.Rally(yard,at);
        _game.Hud.Notify(L.T("Точка сбора установлена"));
    }
    private void FinishSelection(bool append)
    {
        Dragging = false;
        _formationHoldStart = null;
        if (DragStart.DistanceTo(DragCurrent) < DragThreshold)
        {
            Vector2 at = _game.World.GetCanvasTransform().AffineInverse() * DragCurrent;
            if (!append && _game.Sandbox is { } sandbox)
            {
                var side = sandbox.ShipAt(at)?.Team ?? sandbox.BuildingAt(at)?.Team ?? sandbox.BaseAt(at)?.Team;
                if (side is { } owner && owner != Team.Neutral && owner != _game.LocalTeam)
                    sandbox.Control(owner);
            }
            if (append || _doubleClick)
            {
                var hit = StructureAt(at);
                var canvas = _game.World.GetCanvasTransform();
                bool InView(Node2D node) => GetViewport().GetVisibleRect().HasPoint(canvas * node.GlobalPosition);
                if (hit is Shipyard yard)
                {
                    if (append) SelectYard(yard,true);
                    else
                    {
                        Select(Array.Empty<ShipController>());
                        foreach (var other in _game.World.YardsFor(_game.LocalTeam))
                            if (other.Tier == yard.Tier && InView(other) && !_selectedYards.Contains(other))
                                SelectYard(other,true);
                    }
                    return;
                }
                var station = hit is RepairDock dock ? dock.Structure : hit as Installation;
                if (station != null)
                {
                    if (!append || Selected.Count > 0) Select(Array.Empty<ShipController>());
                    if (_doubleClick && !append)
                    {
                        foreach (var other in _game.Strategy.Installations)
                            if (other.Alive && other.Team == _game.LocalTeam && other.Kind == station.Kind &&
                                other.Upgrade == station.Upgrade && InView(other) && !_structures.Contains(other))
                                _structures.Add(other);
                    }
                    else if (!_structures.Remove(station)) _structures.Add(station);
                    if (SelectedRepairDock != null && !_structures.Contains(SelectedRepairDock.Structure!))
                    {
                        SelectedRepairDock.Selected = false;
                        SelectedRepairDock.QueueRedraw();
                        SelectedRepairDock = null;
                    }
                    SelectedInstallation = _structures.FirstOrDefault();
                    return;
                }
                if (hit is BaseStation home && append)
                {
                    if (Selected.Count > 0) Select(Array.Empty<ShipController>());
                    SelectedBase = SelectedBase == home ? null : home;
                    return;
                }
            }
            if (!append && TrySelectStructure(at)) return;
            var ship = ShipAt(at);
            if (ship != null && _doubleClick)
                Select(_game.World.Ships.Where(other => other.Team == ship.Team && other.Visible && other.Design.Id == ship.Design.Id),append);
            else if (ship != null && append && Selected.Contains(ship)) { Selected.Remove(ship); ship.Selected = false; ship.QueueRedraw(); }
            else Select(ship == null ? Array.Empty<ShipController>() : new[] { ship },append);
            return;
        }
        var rect = new Rect2(DragStart,DragCurrent - DragStart).Abs();
        var transform = _game.World.GetCanvasTransform();
        if (!append && _game.Sandbox is { } editor)
        {
            var within = _game.World.Ships.Where(s => s.Alive && rect.HasPoint(transform*s.GlobalPosition))
                .OrderByDescending(s => s.Team == _game.LocalTeam).FirstOrDefault();
            if (within != null && within.Team != _game.LocalTeam)
                editor.Control(within.Team);
        }
        var ships = _game.World.Ships.Where(s => s.Team == _game.LocalTeam && s.Alive && rect.HasPoint(transform * s.GlobalPosition)).ToArray();
        if (ships.Length == 0)
        {
            bool Inside(Node2D node) => rect.HasPoint(transform * node.GlobalPosition);
            if (!append || Selected.Count > 0) Select(Array.Empty<ShipController>());
            foreach (var yard in _game.World.YardsFor(_game.LocalTeam).Where(Inside))
                if (!_selectedYards.Contains(yard)) SelectYard(yard,true);
            foreach (var station in _game.Strategy.Installations)
                if (station.Team == _game.LocalTeam && station.Alive && station.Yard == null && Inside(station) && !_structures.Contains(station))
                    _structures.Add(station);
            SelectedInstallation = _structures.FirstOrDefault();
            if (_game.Home.Alive && Inside(_game.Home)) SelectedBase = _game.Home;
            if (!_game.Rules.Strategic && !YardFocused && SelectedBase == null)
            {
                var dock = _game.World.RepairDocks.FirstOrDefault(d => d.Team == _game.LocalTeam && Inside(d));
                if (dock != null) SelectRepairDock(dock);
            }
            return;
        }
        Select(ships,append);
    }

    private ShipController? ShipAt(Vector2 at) => _game.World.Ships
        .Where(s => s.Team == _game.LocalTeam && s.Alive && s.Position.DistanceTo(at) < Mathf.Max(s.Radius + 15,14 / _game.Camera.Zoom.X))
        .OrderBy(s => s.Position.DistanceSquaredTo(at)).FirstOrDefault();

    private bool HasSelectableAt(Vector2 at) => StructureAt(at) != null || ShipAt(at) != null ||
        (_game.Sandbox is { } sandbox && (sandbox.ShipAt(at) != null || sandbox.BuildingAt(at) != null || sandbox.BaseAt(at) != null));

    private Node2D? StructureAt(Vector2 at)
    {
        var repair = _game.World.RepairDocks.FirstOrDefault(d => d.Team == _game.LocalTeam && d.Position.DistanceTo(at) < 75);
        if (repair != null) return repair;
        var yard = _game.World.YardsFor(_game.LocalTeam).Where(y => y.ContainsPoint(at)).MinBy(y => y.Position.DistanceSquaredTo(at));
        if (yard != null) return yard;
        var installation = _game.Strategy.Installations.FirstOrDefault(s => s.Team == _game.LocalTeam && s.Alive && s.Position.DistanceTo(at) < 80);
        if (installation != null) return installation;
        return _game.Home.Alive && _game.Home.Position.DistanceTo(at) < _game.Home.Radius ? _game.Home : null;
    }

    public bool TrySelectStructure(Vector2 at)
    {
        var structure = StructureAt(at);
        if (structure == null) return false;
        if (structure is RepairDock repair)
        {
            SelectRepairDock(repair);
            return true;
        }
        Select(Array.Empty<ShipController>());
        if (structure is Shipyard yard) SelectYard(yard);
        if (structure is Installation installation)
        {
            SelectedInstallation = installation;
            _structures.Add(installation);
        }
        if (structure is BaseStation station) SelectedBase = station;
        return true;
    }
    private Installation? DamagedBuildingAt(Vector2 at) => _game.Strategy.Installations
        .Where(s => s.Team == _game.LocalTeam && s.NeedsRepair && (s.Position.DistanceTo(at) < 75 || s.Yard?.ContainsPoint(at) == true))
        .MinBy(s => s.Position.DistanceSquaredTo(at));

    public void Command(Vector2 at, bool attackMove,bool append = false)
    {
        if (Selected.Count == 0) return;
        if (!attackMove)
        {
            var builder = Selected.FirstOrDefault(s => s.CanBuild);
            if (builder!=null && ShipAt(at) is { NeedsRepair:true } patient &&
                Selected.Any(s=>s.CanBuild && s!=patient))
            {
                _game.Network.RepairShip(Selected,patient,append);
                return;
            }
            if (builder != null && DamagedBuildingAt(at) is { } damaged)
            {
                _game.Network.RepairBuilding(Selected,damaged,append);
                return;
            }
            if (builder != null && _game.Strategy.BlueprintAt(at) is { } blueprint)
            {
                _game.Network.Assist(Selected.Where(s => s.CanBuild),blueprint.Id,append);
                return;
            }
            if (builder!=null && StructureAt(at) is Shipyard { Structure: { } factory })
            {
                _game.Network.AssistProduction(Selected,factory,append);
                return;
            }
            var wreck = _game.Strategy.Wrecks.Where(w => w.Position.DistanceTo(at) < 90 && _game.World.CanSee(_game.LocalTeam,w.Position))
                .MinBy(w => w.Position.DistanceSquaredTo(at));
            if (wreck != null && builder != null) { _game.Network.Reclaim(Selected,wreck.Id,append); return; }
        }
        var target = _game.World.TargetAt(_game.LocalTeam,at);
        _game.Network.Order(Selected,attackMove ? OrderKind.AttackMove : OrderKind.Move,at,append);
        LastOrderAttack = target != null;
        LastOrderPosition = target?.GlobalPosition ?? at;
        LastOrderTime = _game.Elapsed;
    }
}
