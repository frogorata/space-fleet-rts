using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace SpaceFleet;

public partial class StrategicEconomy : Node2D
{
    // A station wreck has no ship blueprint.
    public sealed record Ruin(InstallationKind? Kind,InstallationUpgrade Upgrade,ushort Marks,int HeadquartersTier = 0,
        bool Abandoned = false);
    public sealed record Wreck(int Id,Vector2 Position,float Resources,float Rotation,Blueprint? Design,Ruin? Structure = null,byte[]? Tiles = null);
    private sealed record Work(int Id,Team Team,Vector2 Site,InstallationKind? Kind,int WreckId,int DismantleId = 0,int RepairId = 0,
        ShipController? Patient=null,Installation? Factory=null)
    {
        public Vector2 Site { get; set; } = Site;
        public double Progress { get; set; }
        public double? Reclaim { get; set; }
        public bool Waiting { get; set; }
        public bool Working { get; set; }
    }

    public const float BuildRange = 220;
    private const float BlueprintRadius = 78;
    public const float RowSpacing = 235;
    public const int MaxRow = 16;
    public const string ResourceUnit = "спл.";
    private const int MaxPlans = 32;

    public GameManager Game { get; private set; } = null!;
    public List<Installation> Installations { get; } = new();
    internal List<Installation> Interceptors { get; } = new();
    public List<Wreck> Wrecks { get; } = new();
    public float[] Score { get; } = new float[MatchRules.MaxPositions];
    private readonly Dictionary<int,Queue<Work>> _jobs = new();
    private MatchSnapshot.ConstructionState[] _replicaPlan = Array.Empty<MatchSnapshot.ConstructionState>();
    private int _serial;
    private float _clock;
    public void Initialize(GameManager game)
    {
        Game = game;
        TextureFilter = TextureFilterEnum.Nearest;
    }
    public string UpgradeError(Installation[] targets,InstallationUpgrades.Option option)
    {
        var first = targets[0];
        if (targets.Any(s => !s.Alive || s.IsQueuedForDeletion() || s.Team == Team.Neutral || s.Team != first.Team || s.Kind != first.Kind ||
            s.Pending != null || s.Upgrade != option.Parent)) return "Состав группы изменился. Проверьте выделение.";
        int cost = option.Cost * targets.Length;
        if (Game.Economy.Resources(first.Team) < cost) return L.Message("Не хватает сплава. Нужно {0} спл.",cost);
        float radius = Installation.FieldRadius(option.Id);
        if (radius > 0)
        {
            var proposed = targets.ToHashSet();
            if (targets.Any(s => !CanAddField(s,radius,proposed)))
                return "В одной точке могут пересекаться только три союзных поля.";
        }
        return "";
    }

    public string Improve(Installation[] targets,InstallationUpgrade next)
    {
        if (targets.Length == 0) return "Нет выбранных построек.";
        var option = Array.Find(InstallationUpgrades.For(targets[0].Kind),o => o.Id == next);
        if (option == null) return "Улучшение недоступно.";
        string error = UpgradeError(targets,option);
        if (error != "") return error;
        if (!Game.Economy.Spend(targets[0].Team,option.Cost * targets.Length)) return "Не хватает сплава.";
        foreach (var station in targets) station.BeginUpgrade(option);
        return "";
    }

    private bool CanAddField(Installation candidate,float radius,HashSet<Installation> proposed)
    {
        var fields = new List<(Vector2 Center,float Radius)> { (candidate.Position,radius) };
        foreach (var station in Installations)
        {
            if (station == candidate || !station.Alive || !Game.Rules.Allied(candidate.Team,station.Team)) continue;
            float other = proposed.Contains(station) ? radius :
                station.Pending == null ? station.ShieldRadius : Installation.FieldRadius(station.Pending.Id);
            if (other > 0 && station.Position.DistanceTo(candidate.Position) <= other + radius)
                fields.Add((station.Position,other));
        }
        if (fields.Count < 4) return true;
        // A common intersection contains a circle centre or a crossing of two boundaries.
        bool TooMany(Vector2 point) => point.DistanceSquaredTo(candidate.Position) <= radius * radius + 1 &&
            fields.Count(f => point.DistanceSquaredTo(f.Center) <= f.Radius * f.Radius + 1) > 3;
        for (int i = 0; i < fields.Count; i++)
        {
            var (center,r) = fields[i];
            if (TooMany(center)) return false;
            for (int j = 0; j < i; j++)
            {
                var (other,s) = fields[j];
                var delta = other - center;
                float d = delta.Length();
                if (d == 0 || d > r + s || d < Mathf.Abs(r - s)) continue;
                float along = (r * r - s * s + d * d) / (2 * d);
                var axis = delta / d;
                var middle = center + axis * along;
                var side = axis.Orthogonal() * Mathf.Sqrt(Mathf.Max(0,r * r - along * along));
                if (TooMany(middle + side) || TooMany(middle - side)) return false;
            }
        }
        return true;
    }

    public static int Price(InstallationKind kind) => kind switch
    {
        InstallationKind.Mine => 180, InstallationKind.Interceptor => 260, InstallationKind.Defense => 320, InstallationKind.Yard1 => 300, _ => 200
    };
    public Wreck? MineRuins(Vector2 site) =>
        Wrecks.Find(w => w.Structure?.Kind == InstallationKind.Mine && w.Position == site);

    private void MakeWreckRoom()
    {
        // A busy battle must never silently unblock a deposit.
        if (Wrecks.Count < 250 || Game.Sandbox?.DestroyingAll == true) return;
        int index = Wrecks.FindIndex(w => w.Structure?.Kind != InstallationKind.Mine && w.Structure?.Abandoned != true);
        if (index < 0) return;
        int removed = Wrecks[index].Id;
        Wrecks.RemoveAt(index);
        foreach (var work in _sites.Where(w => w.WreckId == removed).ToArray()) Finish(work);
    }

    public void AddRuins(Vector2 site,int value,Ruin? structure = null,float angle = 0)
    {
        MakeWreckRoom();
        Wrecks.Add(new Wreck(++_serial,site,value,angle,null,structure));
        QueueRedraw();
    }

    internal void AddDerelict(Vector2 site,float angle)
    {
        var hull = FleetCatalogue.Design("Перехватчик",1," BA","EHT","CH"," E ");
        Wrecks.Add(new Wreck(++_serial,site,80,angle,hull));
        QueueRedraw();
    }

    public void AddWreck(ShipController ship)
    {
        if (ship.Modules.Count == 0) return;
        MakeWreckRoom();
        var remaining = ship.Design.Copy();
        remaining.Modules = ship.Modules.Select(m => m.Placement.Copy()).ToList();
        // Slots in the wreck follow the surviving modules, not the original blueprint.
        var frames=ship.BrokenFrames().ToArray();
        var tiles = new byte[(ship.Modules.Count+frames.Length)*4];
        foreach (var (part,marks,side) in frames)
        {
            int offset=remaining.Modules.Count*4;
            remaining.Modules.Add(part.Copy());
            tiles[offset]=(byte)marks;
            tiles[offset+1]=(byte)(marks>>8);
            tiles[offset+3]=side;
        }
        for (int i=0;i<ship.Modules.Count;i++)
        {
            var m = ship.Modules[i];
            tiles[i*4]=(byte)m.Skin.Marks;
            tiles[i*4+1]=(byte)(m.Skin.Marks>>8);
            tiles[i*4+2]=(byte)m.HullMask;
            tiles[i*4+3]=m.Scorch;
        }
        var center = ship.ToGlobal((remaining.Pivot-ship.Pivot)*ModuleCatalog.CellSize);
        Wrecks.Add(new Wreck(++_serial,center,Mathf.Max(12,ship.Modules.Sum(m => m.Definition.Cost * m.Hp / m.Definition.HitPoints) * .45f),ship.Rotation,remaining,Tiles:tiles));
        QueueRedraw();
    }
    public static IEnumerable<Vector2> Row(Vector2 start,Vector2 end)
    {
        var offset = end - start;
        int count = Math.Min(MaxRow,1 + Mathf.FloorToInt(offset.Length() / RowSpacing));
        var direction = offset.Normalized();
        for (int i = 0; i < count; i++) yield return start + direction * (RowSpacing * i);
    }

    public string Build(ShipController builder,InstallationKind kind,Vector2 at,bool append = false)
        => BuildGroup(new[] { builder },kind,new[] { at },append);

    private Work? FindSite(Team team,Vector2 at,InstallationKind? kind)
    {
        Work? result = null;
        float nearest = BlueprintRadius * BlueprintRadius;
        foreach (var work in _sites)
        {
            if (work.Team != team || work.Kind == null || (kind != null && work.Kind != kind)) continue;
            float distance = at.DistanceSquaredTo(work.Site);
            if (distance >= nearest) continue;
            result = work;
            nearest = distance;
        }
        return result;
    }

    public (int Id,Vector2 Site)? BlueprintAt(Vector2 at,InstallationKind? kind = null)
    {
        if (!Game.Network.IsClient)
        {
            var work = FindSite(Game.LocalTeam,at,kind);
            return work == null ? null : (work.Id,work.Site);
        }
        float nearest = BlueprintRadius * BlueprintRadius;
        (int Id,Vector2 Site)? result = null;
        foreach (var plan in _replicaPlan)
        {
            if (!plan.Owned || plan.Kind == null || (kind != null && plan.Kind != kind)) continue;
            var site = new Vector2(plan.X,plan.Y);
            float distance = at.DistanceSquaredTo(site);
            if (distance >= nearest) continue;
            result = (plan.SiteId,site);
            nearest = distance;
        }
        return result;
    }

    public string Assist(Team team,ShipController[] ships,int siteId,bool append)
    {
        var work = _sites.Find(w => w.Id == siteId && w.Team == team && w.Kind != null);
        if (work == null) return "Стройка уже завершена или отменена.";
        if (work.Reclaim != null) return "Идёт разбор. Остановите сборщиков, чтобы продолжить стройку.";
        var builders = ships.Where(s => s.Team == team && s.CanBuild).ToArray();
        if (builders.Length == 0) return "Выберите сборщика.";
        return Assign(builders,new[] { work },append);
    }

    public string AssistBuilder(Team team,ShipController[] ships,int leaderId,bool append)
    {
        var lead = Game.World.Ships.Find(s => s.Serial == leaderId && s.Team == team && s.CanBuild);
        if (lead == null || !_jobs.TryGetValue(leaderId,out var queue)) return "У сборщика нет плана строительства.";
        var plan = queue.Where(w => w.Team == team && w.Kind != null && w.Reclaim == null).ToArray();
        if (plan.Length == 0) return "У сборщика нет плана строительства.";
        var helpers = ships.Where(s => s != lead && s.Team == team && s.CanBuild).ToArray();
        if (helpers.Length == 0) return "Выберите другого сборщика.";
        return Assign(helpers,plan,append);
    }

    public string BuildGroup(ShipController[] builders,InstallationKind kind,Vector2[] positions,bool append)
    {
        if (!Enum.IsDefined(kind)) return "Неизвестная постройка.";
        builders = builders.Where(s => s.CanBuild).Distinct().OrderBy(s => s.Serial).ToArray();
        if (builders.Length == 0) return "Выберите корабль со строительным модулем.";
        var team = builders[0].Team;
        var added = new List<Work>();
        string problem = "Не удалось поставить план.";
        foreach (var requested in positions.Take(MaxRow))
        {
            Vector2 at = requested;
            if (kind == InstallationKind.Mine)
            {
                if (!Game.Rules.Mining) return "В режиме захвата точек шахты недоступны.";
                var deposit = Game.World.Points.MinBy(p => p.Position.DistanceSquaredTo(at));
                if (deposit == null || deposit.Position.DistanceTo(at) > CapturePoint.CaptureRadius)
                { problem = "Укажите месторождение."; continue; }
                at = deposit.Position;
            }
            var existing = FindSite(team,at,kind);
            if (existing?.Reclaim != null) { problem = "На площадке идёт разбор."; continue; }
            if (existing != null) at = existing.Site;
            string error = ValidateSite(kind,at);
            if (error.Length > 0) { problem = error; continue; }
            if (added.Any(job => SitesOverlap(job.Site,at))) continue;
            if (existing != null) { added.Add(existing); continue; }
            var conflicting = _sites.Any(job => job.Kind != null && job.Progress > 0 && SitesOverlap(job.Site,at) &&
                (job.Team == team || Game.World.CanSee(team,job.Site)));
            if (conflicting) { problem = "На площадке уже началось строительство."; continue; }
            added.Add(new Work(++_serial,team,at,kind,0));
        }
        if (added.Count == 0) return problem;
        return Assign(builders,added,append);
    }

    private string Assign(ShipController[] builders,IReadOnlyList<Work> added,bool append)
    {
        int accepted = 0;
        foreach (var builder in builders)
        {
            if (added.Count == 1 && _jobs.TryGetValue(builder.Serial,out var queue) && queue.Peek() == added[0])
            {
                // Adding helpers to a selection must preserve the lead builder's remaining row.
                accepted++;
                continue;
            }
            if (!append) Cancel(builder,added);
            foreach (var job in added)
                if (QueueJob(builder,job)) accepted++;
        }
        return accepted > 0 ? "" : L.Message("Очередь уже содержит эти планы или заполнена ({0}).",MaxPlans);
    }

    private static bool SitesOverlap(Vector2 a,Vector2 b) => a.DistanceSquaredTo(b) < 150 * 150;

    internal string ValidateSite(InstallationKind kind,Vector2 at)
    {
        if (kind == InstallationKind.Mine && MineRuins(at) != null)
            return "Сначала разберите руины шахты. ПКМ по руинам сборщиком.";
        if (kind == InstallationKind.Mine && Game.World.Points.Any(p => p.Position == at && p.Guarded))
            return "Сначала уничтожьте нейтральную охрану точки.";
        if (!Game.World.IsClear(at,105) || Installations.Any(s => s.Position.DistanceTo(at) < 150)
            || Game.World.Yards.Any(y => y.Position.DistanceTo(at) < 135)) return "Площадка занята.";
        if (kind != InstallationKind.Mine && Game.World.Points.Any(p => p.Position.DistanceTo(at) < 170)) return "Оставьте месторождение свободным.";
        return "";
    }

    public void Salvage(ShipController builder,Wreck wreck,bool append = false)
    {
        if (!builder.CanBuild) return;
        var job = _sites.FirstOrDefault(j => j.WreckId == wreck.Id && j.Team == builder.Team) ??
            new Work(++_serial,builder.Team,wreck.Position,null,wreck.Id);
        if (!append) Cancel(builder,new[] { job });
        QueueJob(builder,job);
    }

    public int ClearArea(Team team,ShipController[] ships,Vector2 center,float radius,bool append)
    {
        var builders = ships.Where(s => s.Team == team && s.CanBuild).ToArray();
        if (builders.Length == 0) return 0;
        var targets = Wrecks.Where(w => center.DistanceSquaredTo(w.Position) <= radius * radius && Game.World.CanSee(team,w.Position)).ToList();
        if (targets.Count == 0) return 0;
        var cursor = builders[0].Position;
        var jobs = new List<Work>();
        while (targets.Count > 0)
        {
            var next = targets.MinBy(w => cursor.DistanceSquaredTo(w.Position))!;
            targets.Remove(next);
            cursor = next.Position;
            jobs.Add(_sites.FirstOrDefault(w => w.Team == team && w.WreckId == next.Id) ??
                new Work(++_serial,team,cursor,null,next.Id));
        }
        foreach (var builder in builders)
        {
            if (!append) Cancel(builder,jobs);
            foreach (var job in jobs) QueueJob(builder,job);
        }
        return jobs.Count(job => _sites.Contains(job));
    }

    public string DismantleSite(Team team,ShipController[] ships,int siteId,bool append)
    {
        var site = _sites.Find(w => w.Id == siteId && w.Team == team && w.Kind != null);
        if (site == null) return "Чертёж уже снят или постройка готова.";
        var builders = ships.Where(s => s.Team == team && s.CanBuild).ToArray();
        if (builders.Length == 0) return "Выберите сборщика.";
        if (site.Reclaim == null)
        {
            // Detach every construction order before assigning the shared demolition job.
            if (append && site.Progress > 0 && builders.All(b => _jobs.TryGetValue(b.Serial,out var q)
                && q.Count >= MaxPlans && !q.Contains(site))) return "Очередь заполнена.";
            Finish(site);
            if (site.Progress <= 0) return "План снят. Сплав ещё не расходовался.";
            site.Working = site.Waiting = false;
            site.Reclaim = 0;
        }
        var error = Assign(builders,new[] { site },append);
        return error.Length == 0 ? "Разбор стройки назначен." : error;
    }

    public bool Dismantling(Installation station) => _sites.Any(w => w.DismantleId == station.Serial);

    public string Repair(ShipController[] ships,Installation station,bool append)
    {
        if (!station.NeedsRepair || !Installations.Contains(station)) return "Ремонт не требуется.";
        if (Dismantling(station)) return "Сначала остановите разбор.";
        var builders = ships.Where(s => s.CanBuild && s.Team == station.Team).ToArray();
        if (builders.Length == 0) return "Выберите сборщика.";
        var job = _sites.Find(w => w.RepairId == station.Serial) ??
            new Work(++_serial,station.Team,station.Position,null,0,RepairId:station.Serial);
        return Assign(builders,new[] { job },append);
    }

    public string RepairShip(ShipController[] ships,ShipController target,bool append)
    {
        if (!target.NeedsRepair) return "Ремонт не требуется.";
        var helpers=ships.Where(s=>s.Team==target.Team && s.CanBuild && s!=target).ToArray();
        if (helpers.Length==0) return "Выберите другого сборщика.";
        var job=_sites.Find(w=>w.Patient==target) ??
            new Work(++_serial,target.Team,target.Position,null,0,Patient:target);
        return Assign(helpers,new[]{ job },append);
    }

    public string AssistProduction(ShipController[] ships,Installation station,bool append)
    {
        if (!station.Alive || station.Yard==null || Dismantling(station)) return "Верфь недоступна.";
        var helpers=ships.Where(s=>s.Team==station.Team && s.CanBuild).ToArray();
        if (helpers.Length==0) return "Выберите сборщика.";
        var job=_sites.Find(w=>w.Factory==station) ??
            new Work(++_serial,station.Team,station.Position,null,0,Factory:station);
        return Assign(helpers,new[]{ job },append);
    }

    public bool Dismantle(ShipController[] ships,Installation station,bool append)
    {
        if (!station.Alive || !Installations.Contains(station)) return false;
        var job = _sites.FirstOrDefault(j => j.DismantleId == station.Serial) ??
            new Work(++_serial,station.Team,station.Position,null,0,station.Serial);
        int accepted = 0;
        foreach (var builder in ships.Where(s => s.Team == station.Team && s.CanBuild))
        {
            if (!append) Cancel(builder,new[] { job });
            if (QueueJob(builder,job)) accepted++;
        }
        return accepted > 0;
    }

    private readonly List<Work> _sites = new();

    // Let allied builders avoid duplicate plans without exposing enemy orders.
    internal IEnumerable<(int Id,Team Owner,InstallationKind Kind,Vector2 At,double Remaining,bool Active)> AlliedSites(Team side)
    {
        foreach (var job in _sites)
            if (job.Kind is { } kind && job.Reclaim == null && Game.Rules.Allied(side,job.Team))
                yield return (job.Id,job.Team,kind,job.Site,Price(kind)-job.Progress,
                    _jobs.Values.Any(queue => queue.Contains(job)));
    }

    private bool QueueJob(ShipController builder,Work work)
    {
        if (!_jobs.TryGetValue(builder.Serial,out var queue)) _jobs[builder.Serial] = queue = new();
        if (queue.Contains(work) || queue.Count >= (work.WreckId == 0 ? MaxPlans : 250 + MaxPlans)) return false;
        if (!_sites.Contains(work)) _sites.Add(work);
        queue.Enqueue(work);
        if (queue.Count == 1) Approach(builder,work,true);
        QueueRedraw();
        return true;
    }

    private static void Approach(ShipController builder,Work work,bool first = false)
    {
        var site = work.Site;
        var direction = (builder.Position - site).Normalized();
        if (direction == Vector2.Zero) direction = Vector2.Left;
        // Leave the entire original hull clear so missing modules can grow back.
        float distance = work.Patient is { } patient && IsInstanceValid(patient)
            ? Mathf.Clamp(patient.DesignRadius + builder.Radius + 24,128,BuildRange - 8) : 128;
        var destination = site + direction * distance;
        if (first) builder.GiveOrder(OrderKind.Move,destination);
        else builder.ApproachSite(destination);
    }

    public bool Busy(ShipController ship) => _jobs.ContainsKey(ship.Serial);
    public IEnumerable<(int Id,Vector2 At,int Number)> SalvageTargets(int builderId)
    {
        if (Game.Network.IsClient)
        {
            foreach (var p in _replicaPlan)
                if (p.Owned && p.BuilderId == builderId && p.Kind == null && !p.Repairing && !p.Dismantling && !p.Assisting)
                    yield return (p.SiteId,new Vector2(p.X,p.Y),p.Number);
        }
        else if (_jobs.TryGetValue(builderId,out var queue))
        {
            int number = 0;
            foreach (var work in queue)
            {
                number++;
                if (work.WreckId != 0) yield return (work.Id,work.Site,number);
            }
        }
    }
    public void Cancel(ShipController ship) => Cancel(ship,Array.Empty<Work>());

    private void Cancel(ShipController ship,IEnumerable<Work> keep)
    {
        if (!_jobs.Remove(ship.Serial,out var queue)) return;
        foreach (var work in queue)
        {
            if (_jobs.Values.Any(other => other.Contains(work))) continue;
            work.Working = false;
            work.Waiting = false;
            if (!keep.Contains(work)) work.Reclaim = null;
            if ((work.Progress <= 0 || work.Kind == null) && !keep.Contains(work)) _sites.Remove(work);
        }
        QueueRedraw();
    }

    private void Finish(Work work)
    {
        _sites.Remove(work);
        foreach (var (id,queue) in _jobs.ToArray())
        {
            if (!queue.Contains(work)) continue;
            bool wasNext = queue.Peek() == work;
            var next = queue.Where(j => j != work).ToArray();
            queue.Clear();
            foreach (var job in next) queue.Enqueue(job);
            if (next.Length == 0) _jobs.Remove(id);
            if (!wasNext) continue;
            var ship = Game.World.Ships.Find(s => s.Serial == id);
            if (ship == null || !ship.Alive) continue;
            if (next.Length == 0) ship.CompleteOrder();
            else Approach(ship,next[0]);
        }
    }

    public void AdvanceConstruction(float dt)
    {
        foreach (var job in _sites.ToArray())
        {
            if (job.Patient is { } patient)
            {
                if (!IsInstanceValid(patient) || !patient.NeedsRepair) { Finish(job); continue; }
                job.Site=patient.Position;
            }
            if (job.Factory is { } factory && (!IsInstanceValid(factory) || !factory.Alive ||
                Dismantling(factory) || factory.Yard==null ||
                (factory.Yard.Queue.Count==0 && factory.Yard.RepeatPlan==null && job.Progress>0)))
                Finish(job);
        }
        // Progress and Working change within this tick. Record value hashes are unstable as job keys.
        var available = new Dictionary<Work,List<ShipController>>(ReferenceEqualityComparer.Instance);
        foreach (var ship in Game.World.Ships)
        {
            if (!_jobs.TryGetValue(ship.Serial,out var queue)) continue;
            if (!ship.CanBuild) { Cancel(ship); continue; }
            var work = queue.Peek();
            if (ship.Position.DistanceSquaredTo(work.Site) > BuildRange * BuildRange)
            {
                if (ship.Order == OrderKind.Idle || (work.Patient!=null && ship.Destination.DistanceTo(work.Site)>BuildRange))
                    Approach(ship,work);
                continue;
            }
            if (work.Patient is { } patient && ship.Order==OrderKind.Idle &&
                ship.Position.DistanceTo(work.Site)<Mathf.Min(BuildRange-16,patient.DesignRadius+ship.Radius+4))
                Approach(ship,work);
            if (!available.TryGetValue(work,out var group)) available.Add(work,group = new());
            group.Add(ship);
        }
        foreach (var work in _sites.OrderBy(w => available.TryGetValue(w,out var group)
            ? group.Min(ship => ship.Position.DistanceSquaredTo(w.Site)) : float.PositiveInfinity).ToArray())
        {
            if (!_sites.Contains(work)) continue;
            work.Working = false;
            work.Waiting = false;
            if (work.Patient is { } patient)
            {
                if (!available.TryGetValue(work,out var mechanics)) continue;
                work.Working=patient.RepairStep(mechanics.Sum(s=>s.BuildPower)*2*dt)>0;
                work.Waiting=!work.Working;
                if (!patient.NeedsRepair) Finish(work);
                continue;
            }
            if (work.Factory?.Yard is { } yard)
            {
                if (!available.TryGetValue(work,out var assistants)) continue;
                if (yard.Queue.Count==0)
                {
                    if (assistants.Any(s=>_jobs[s.Serial].Count>1)) Finish(work);
                    continue;
                }
                work.Progress=1;
                work.Working=true;
                yard.Assist(assistants.Sum(s=>s.BuildPower),dt);
                continue;
            }
            if (work.RepairId != 0)
            {
                var target = Installations.Find(s => s.Serial == work.RepairId);
                if (target == null || !target.NeedsRepair || Dismantling(target)) { Finish(work); continue; }
                if (!available.TryGetValue(work,out var helpers)) continue;
                work.Working = target.RepairStep(helpers.Sum(s => s.BuildPower)*2*dt) > 0;
                work.Waiting = !work.Working;
                if (!target.NeedsRepair) Finish(work);
                continue;
            }
            if (!available.TryGetValue(work,out var builders)) continue;
            if (work.Reclaim is { } reclaimed)
            {
                work.Working = true;
                work.Reclaim = reclaimed + builders.Sum(s => s.BuildPower) * dt;
                if (work.Reclaim < ReclaimCost(work)) continue;
                int recovered = (int)(work.Progress * .45);
                Finish(work);
                Game.Economy.Refund(work.Team,recovered);
                Game.Network.Notice(work.Team,L.Message("Стройка разобрана · +{0} {1}",recovered,ResourceUnit),SoundCue.Reclaim);
            }
            else if (work.DismantleId != 0)
            {
                var station = Installations.Find(s => s.Serial == work.DismantleId && s.Alive);
                if (station == null) { Finish(work); continue; }
                work.Progress += builders.Sum(s => s.BuildPower) * dt;
                work.Working = true;
                if (work.Progress < DismantleCost(station)) continue;
                int recovered = (int)(station.SalvageValue * .45f * station.Hp / station.MaxHp);
                if (station.Pending != null) station.CancelUpgrade(station.Pending.Id);
                station.Yard?.CancelProduction();
                Remove(station);
                Game.Economy.Refund(work.Team,recovered);
                Game.Network.Notice(work.Team,L.Message("Постройка разобрана · +{0} {1}",recovered,ResourceUnit),SoundCue.Reclaim);
                Finish(work);
            }
            else if (work.Kind == null)
            {
                var wreck = Wrecks.Find(w => w.Id == work.WreckId);
                if (wreck == null) { Finish(work); continue; }
                work.Progress += builders.Sum(s => s.BuildPower) * dt;
                work.Working = true;
                if (work.Progress < SalvageCost(wreck)) continue;
                Wrecks.Remove(wreck);
                if (wreck.Structure?.Kind == InstallationKind.Mine)
                    Game.World.Points.Find(p => p.Position == wreck.Position)?.QueueRedraw();
                Game.Economy.Collect(work.Team,(int)wreck.Resources);
                Game.Network.Notice(work.Team,L.Message("Обломки разобраны · +{0} {1}",(int)wreck.Resources,ResourceUnit),SoundCue.Reclaim);
                foreach (var other in _sites.Where(j => j.WreckId == wreck.Id).ToArray()) Finish(other);
            }
            else
            {
                var kind = work.Kind.Value;
                string error = ValidateSite(kind,work.Site);
                if (error.Length > 0)
                {
                    Finish(work);
                    Game.Network.Notice(work.Team,error);
                    continue;
                }
                var blocker = _sites.FirstOrDefault(other => other != work && other.Kind != null &&
                    other.Progress > 0 && SitesOverlap(other.Site,work.Site));
                if (blocker != null) { Finish(work); Game.Network.Notice(work.Team,"Площадка занята."); continue; }
                double demand = Math.Min(Price(kind) - work.Progress,builders.Sum(s => s.BuildPower) * dt);
                double paid = Math.Min(demand,Game.Economy.Resources(work.Team));
                work.Waiting = paid + .001 < demand;
                if (paid <= 0 || !Game.Economy.Spend(work.Team,paid)) continue;
                work.Working = true;
                if (work.Progress == 0)
                    foreach (var other in _sites.Where(j => j != work && j.Kind != null && SitesOverlap(j.Site,work.Site)).ToArray())
                    {
                        Finish(other);
                        Game.Network.Notice(other.Team,"План снят: другой строитель занял площадку.");
                        available.Remove(other);
                    }
                work.Progress += paid;
                if (work.Progress + .001 < Price(kind)) continue;
                Spawn(kind,work.Team,work.Site);
                Game.Network.Notice(work.Team,L.Message("{0} · строительство завершено",NameOf(kind)),SoundCue.YardBuild);
                Finish(work);
            }
        }
        QueueRedraw();
    }

    private static double SalvageCost(Wreck wreck) => 90 + wreck.Resources * .67;
    private static double ReclaimCost(Work site) => Math.Max(10,site.Progress * .4);
    private static double DismantleCost(Installation station) => 50 + station.SalvageValue * .4;

    public override void _PhysicsProcess(double delta)
    {
        if (Game.Finished || !Game.Rules.Strategic) return;
        _clock += (float)delta;
        if (_clock < .12f) return;
        float dt = _clock; _clock = 0;
        if (Game.Rules.Mode == MatchMode.Control)
        {
            for (int i = 0; i < Game.Rules.PositionCount; i++)
                Score[i] += Game.Economy.PointCount((Team)i) * dt;
            var winners = Game.World.Bases.GroupBy(b => Game.Rules.Group(b.Team))
                .OrderByDescending(group => group.Sum(b => Score[(int)b.Team])).First();
            if (winners.Sum(b => Score[(int)b.Team]) >= MatchRules.TargetScore)
            {
                Game.EndMatch(winners.First().Team);
                return;
            }
        }
        AdvanceConstruction(dt);
    }

    public MatchSnapshot.ConstructionState[] ConstructionPlan(Team team)
    {
        if (Game.Network.IsClient) return _replicaPlan;
        var ships = Game.World.Ships.ToDictionary(ship => ship.Serial);
        MatchSnapshot.ConstructionState State(Work work,int builder,int index,bool working)
        {
            if (work.Patient is { } patient && IsInstanceValid(patient))
                return new(builder,work.Site.X,work.Site.Y,null,index,patient.Hp/Mathf.Max(1,patient.InitialHp),
                    work.Waiting,work.Id,working,false,true,true,Game.Elapsed-patient.LastDamaged<4);
            if (work.Factory!=null)
                return new(builder,work.Site.X,work.Site.Y,null,index,0,false,work.Id,working,false,true,Assisting:true);
            if (work.RepairId != 0)
            {
                var target = Installations.Find(s => s.Serial == work.RepairId);
                return new(builder,work.Site.X,work.Site.Y,null,index,target == null ? 0 : target.Hp/target.MaxHp,
                    work.Waiting,work.Id,working,false,work.Team == team,true,target?.UnderFire == true);
            }
            var wreck = work.Kind == null ? Wrecks.Find(w => w.Id == work.WreckId) : null;
            var station = work.DismantleId == 0 ? null : Installations.Find(s => s.Serial == work.DismantleId);
            double total = work.Kind is { } kind ? Price(kind) : wreck != null ? SalvageCost(wreck) : station != null ? DismantleCost(station) : 90;
            double fraction = work.Reclaim is { } reclaimed ? reclaimed / ReclaimCost(work) : work.Progress / total;
            return new(builder,work.Site.X,work.Site.Y,work.Kind,index,(float)fraction,work.Waiting,
                work.Id,working,work.DismantleId != 0 || work.Reclaim != null,work.Team == team);
        }
        var result = new List<MatchSnapshot.ConstructionState>();
        var represented = new HashSet<int>();
        foreach (var (id,queue) in _jobs)
        {
            if (!ships.TryGetValue(id,out var ship)) continue;
            int number = 0;
            foreach (var work in queue)
            {
                number++;
                if (work.Team != team && (work.Factory!=null || !(number == 1 && work.Progress > 0 && Game.World.CanSee(team,work.Site)))) continue;
                result.Add(State(work,id,number,number == 1 && work.Working && ship.Position.DistanceSquaredTo(work.Site) <= BuildRange * BuildRange));
                represented.Add(work.Id);
            }
        }
        foreach (var work in _sites.Where(w => w.Kind != null && w.Progress > 0 && !represented.Contains(w.Id) &&
            (w.Team == team || Game.World.CanSee(team,w.Site))))
            result.Add(State(work,0,1,false));
        return result.ToArray();
    }

    public void ApplyConstructionPlan(MatchSnapshot.ConstructionState[] plan)
    {
        _replicaPlan = plan;
        if (Game.ManualPause) QueueRedraw();
    }

    public void RedrawConstructionEffects()
    {
        if (Game.Network.IsClient ? _replicaPlan.Any(plan => plan.Working) : _sites.Any(work => work.Working))
            QueueRedraw();
    }

    public static string NameOf(InstallationKind kind) => kind switch
    {
        InstallationKind.Mine => "Шахта", InstallationKind.Defense => "Турель", InstallationKind.Interceptor => "Лазерный перехватчик",
        InstallationKind.Yard1 => "Верфь T1", _ => "Станция"
    };
    public Installation Spawn(InstallationKind kind,Team team,Vector2 at,int serial = 0,int yard = 0)
    {
        if (serial == 0) serial = ++_serial;
        var station = new Installation { Serial = serial,Kind = kind,Team = team,Position = at,Site = at,System = this };
        station.Hp = station.MaxHp;
        Installations.Add(station);
        if (kind == InstallationKind.Interceptor) Interceptors.Add(station);
        AddChild(station);
        if (kind == InstallationKind.Mine) Game.World.Points.Find(p => p.Position == at)?.QueueRedraw();
        if (kind != InstallationKind.Yard1)
        {
            var body = new StaticBody2D { Name = "StructureBody",CollisionLayer = 1,CollisionMask = 0 };
            body.AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = Installation.CollisionRadius } });
            station.AddChild(body);
        }
        if (kind == InstallationKind.Yard1)
        {
            station.Yard = Game.World.AddYard(team,at,1,yard);
            station.Yard.Structure = station;
        }
        return station;
    }

    public void RefreshDock(Installation station)
    {
        bool repairs = station.Upgrade is InstallationUpgrade.Repair or InstallationUpgrade.Repair2;
        if (repairs && station.Dock == null)
        {
            station.Dock = new RepairDock { Structure=station };
            station.Dock.Initialize(Game,station.Team,station.Position);
            Game.World.RepairDocks.Add(station.Dock);
            Game.World.AddChild(station.Dock);
        }
        else if (!repairs) RemoveDock(station);
        if (station.Dock is { } dock)
        {
            dock.Tier = station.Upgrade == InstallationUpgrade.Repair2 ? 2 : 1;
            dock.QueueRedraw();
        }
        station.GetNodeOrNull<StaticBody2D>("StructureBody")?.SetDeferred(CollisionObject2D.PropertyName.CollisionLayer,repairs ? 0 : 1);
    }
    internal void ClearSandboxPlans(bool keepWrecks=false)
    {
        _clock = 0;
        _jobs.Clear();
        _sites.Clear();
        if (!keepWrecks) Wrecks.Clear();
        foreach (var point in Game.World.Points) point.QueueRedraw();
        QueueRedraw();
    }

    internal bool PlannedAt(Vector2 at) => _sites.Any(w => w.Kind != null && SitesOverlap(at,w.Site));

    internal bool EraseSandboxPlan(Vector2 at)
    {
        var plan = _sites.Where(w => w.Kind != null && w.Site.DistanceTo(at) < BlueprintRadius)
            .MinBy(w => w.Site.DistanceSquaredTo(at));
        if (plan != null) { Finish(plan); QueueRedraw(); return true; }
        var wreck = Wrecks.Where(w => w.Position.DistanceTo(at)<90).MinBy(w => w.Position.DistanceSquaredTo(at));
        if (wreck == null) return false;
        Wrecks.Remove(wreck);
        foreach (var job in _sites.Where(w => w.WreckId == wreck.Id).ToArray()) Finish(job);
        Game.World.Points.Find(p => p.Position == wreck.Position)?.QueueRedraw();
        QueueRedraw();
        return true;
    }

    public void Remove(Installation station)
    {
        if (!Installations.Remove(station)) return;
        station.GuardPost?.ChangeGuards(-1);
        if (station.Kind == InstallationKind.Interceptor) Interceptors.Remove(station);
        if (station.Kind == InstallationKind.Mine) Game.World.Points.Find(p => p.Position == station.Position)?.QueueRedraw();
        if (station.Yard != null) Game.World.RemoveYard(station.Yard);
        RemoveDock(station);
        station.Hide(); station.QueueFree();
    }

    private void RemoveDock(Installation station)
    {
        if (station.Dock != null)
        {
            foreach (var ship in Game.World.Ships.Where(s => s.RepairStation == station.Dock))
            {
                ship.RepairStation = null;
                if (!Game.Network.IsClient && ship.Order == OrderKind.Repair) ship.CompleteOrder();
            }
            Game.World.RepairDocks.Remove(station.Dock); station.Dock.QueueFree();
            station.Dock.Hide();
            station.Dock = null;
        }
    }
    internal void Abandon(Team side)
    {
        foreach (var work in _sites.Where(w => w.Team==side && w.Kind!=null).ToArray()) Finish(work);
        foreach (var station in Installations.Where(s => s.Team==side && s.Alive).ToArray())
        {
            AddRuins(station.Position,station.SalvageValue/4,
                new Ruin(station.Kind,station.Upgrade,station.Skin.Marks,Abandoned:true),station.TurretAngle);
            station.Hp = 0;
            station.Yard?.SetPhysicsProcess(false);
            station.Dock?.SetPhysicsProcess(false);
            Remove(station);
        }
    }

    public void DestroyBuilding(Installation station)
    {
        if (!Installations.Contains(station)) return;
        int value = station.Team == Team.Neutral ? 110 : station.SalvageValue / 4;
        AddRuins(station.Position,value,new Ruin(station.Kind,station.Upgrade,station.Skin.Marks),station.TurretAngle);
        Remove(station);
    }

    public void Blast(Installation station)
    {
        var at = station.Position;
        DestroyBuilding(station);
        foreach (var ship in Game.World.Nearby(at,Installation.BlastRadius).ToArray())
            ship.ReceiveHit(380,at,ship.AimPoint(at));
        foreach (var other in Installations.Where(s => s.Alive && s.Position.DistanceTo(at) <= Installation.BlastRadius).ToArray())
            other.ReceiveHit(380,at,other.Position);
        Game.Combat.AddBurst(at,VisualStyle.Amber,Installation.BlastRadius);
    }
    public override void _Draw()
    {
        foreach (var wreck in Wrecks)
        {
            if (!Game.World.CanSee(Game.LocalTeam,wreck.Position)) continue;
            if (wreck.Design == null) { RuinPainter.Draw(this,wreck); continue; }
            var atlas = ModuleAtlas.Get(new Color("65738a"));
            var pivot=wreck.Design.Pivot;
            if (wreck.Tiles != null && Material == null) Material = Plating.Material;
            for (int i=0;i<wreck.Design.Modules.Count;i++)
            {
                var part = wreck.Design.Modules[i];
                var at = wreck.Position + ((part.Center-pivot) * ModuleCatalog.CellSize).Rotated(wreck.Rotation);
                atlas.Wreck(this,part,at,wreck.Rotation,wreck.Tiles,i*4);
            }
        }
        DrawSetTransform(Vector2.Zero);
        var plans = ConstructionPlan(Game.LocalTeam);
        float beamTime = Game.Elapsed;
        foreach (var site in plans.GroupBy(p => p.SiteId))
        {
            var plan = site.First();
            var at = new Vector2(plan.X,plan.Y);
            if (plan.Assisting)
                DrawString(ThemeDB.FallbackFont,at + new Vector2(-110,-90),L.T("Помощь верфи"),
                    HorizontalAlignment.Center,220,14,VisualStyle.Cyan);
            else if (plan.Repairing)
            {
                string text = plan.Number > 1 ? L.F("Ремонт · очередь {0}",plan.Number) :
                    plan.Waiting ? (plan.UnderFire ? L.T("Под огнём") : L.T("Нужен сплав")) : L.F("Ремонт · {0:P0}",plan.Progress);
                DrawString(ThemeDB.FallbackFont,at + new Vector2(-105,110),text,
                    HorizontalAlignment.Center,210,14,plan.Waiting ? VisualStyle.Amber : VisualStyle.Cyan);
            }
            else if (plan.Dismantling)
            {
                if (plan.Kind is { } unfinished) DrawBlueprint(this,unfinished,at,1,VisualStyle.Amber,plan.Progress);
                else
                {
                    var bar = new Rect2(at + new Vector2(-44,90),new Vector2(88,5));
                    DrawRect(bar,VisualStyle.Navy);
                    DrawRect(new Rect2(bar.Position,new Vector2(bar.Size.X * plan.Progress,bar.Size.Y)),VisualStyle.Amber);
                }
                DrawString(ThemeDB.FallbackFont,at + new Vector2(-35,111),L.T("Разбор"),HorizontalAlignment.Left,-1,14,VisualStyle.Amber);
            }
            else if (plan.Kind is { } kind)
            {
                DrawBlueprint(this,kind,at,1,VisualStyle.Cyan,plan.Progress);
                float labelY = kind == InstallationKind.Mine ? -61 : 72;
                bool paused = plan.Owned && plan.BuilderId == 0;
                string text = paused ? L.F("{0} · Пауза · {1:0}%",L.T(NameOf(kind)),plan.Progress * 100) :
                    plan.Waiting ? L.T("НЕ ХВАТАЕТ СПЛАВА") : L.T(NameOf(kind));
                DrawString(ThemeDB.FallbackFont,at + new Vector2(-120,labelY),text,
                    HorizontalAlignment.Center,240,14,paused || plan.Waiting ? VisualStyle.Amber : ModuleCatalog.Ink);
            }
            foreach (var beam in site.Where(p => p.Working))
            {
                var builder = Game.World.Ships.Find(ship => ship.Serial == beam.BuilderId);
                if (builder == null) continue;
                foreach (var tool in builder.Fabricators)
                {
                    var jitter = Vector2.Right.Rotated(beamTime * 8 + tool.Position.X) * 14;
                    DrawLine(tool.GlobalPosition,at + jitter,new Color(VisualStyle.Cyan,.26f),6,true);
                    DrawLine(tool.GlobalPosition,at + jitter,new Color(VisualStyle.Cyan,.88f),1.6f,true);
                    for (int i = 0; i < 3; i++)
                        DrawCircle(tool.GlobalPosition.Lerp(at + jitter,(beamTime * 2.4f + i / 3f) % 1),2,VisualStyle.Amber);
                }
            }
        }
    }

    public static void DrawBlueprint(CanvasItem canvas,InstallationKind kind,Vector2 at,float scale,Color color,float progress = 0)
    {
        Vector2[] outline;
        if (kind == InstallationKind.Yard1)
            outline = new[] { new Vector2(-55,-42), new Vector2(55,-42), new Vector2(55,42), new Vector2(-55,42) };
        else
            outline = Enumerable.Range(0,6).Select(i => Vector2.Right.Rotated(i * Mathf.Tau / 6) * 50).ToArray();
        var points = outline.Select(p => at + p * scale).ToArray();
        canvas.DrawColoredPolygon(points,new Color(color,.14f + progress * .23f));
        canvas.DrawPolyline(points.Append(points[0]).ToArray(),color,Mathf.Max(1,2 * scale),true);
        canvas.DrawLine(at - Vector2.Right * 24 * scale,at + Vector2.Right * 24 * scale,new Color(color,.5f),1,true);
        canvas.DrawLine(at - Vector2.Down * 24 * scale,at + Vector2.Down * 24 * scale,new Color(color,.5f),1,true);
        var bar = new Rect2(at + new Vector2(-54,50) * scale,new Vector2(108,7) * scale);
        canvas.DrawRect(bar,VisualStyle.Navy);
        canvas.DrawRect(new Rect2(bar.Position,new Vector2(bar.Size.X * Mathf.Clamp(progress,0,1),bar.Size.Y)),color);
    }
}
