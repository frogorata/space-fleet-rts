using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;

namespace SpaceFleet;

public partial class MatchNetwork : Node
{
    public const int Port = 24731;
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private readonly Dictionary<int,Team> _seats = new();
    private readonly Dictionary<int,(ulong Start,int Count)> _commandWindows = new();
    private ENetMultiplayerPeer? _peer;
    private GameManager _game = null!;
    private float _clock;
    private bool _readyForState;
    private readonly List<TacticalContact>[] _alerts = Enumerable.Range(0,MatchRules.MaxPositions).Select(_ => new List<TacticalContact>()).ToArray();
    public IReadOnlyList<TacticalContact> Contacts => _alerts[(int)(_game?.Sandbox != null ? _game.LocalTeam : LocalTeam)];
    internal void ClearSandboxAlerts()
    {
        if (_game.Sandbox != null) foreach (var list in _alerts) list.Clear();
    }
    private bool _sentResult;
    private byte[]? _resultData;
    private readonly List<byte> _resultParts = new();
    public Team LocalTeam { get; private set; }
    public bool InMatch { get; private set; }
    public bool IsClient => InMatch && _resumeKey.Length != 0;
    public bool IsHosting => _peer != null && !IsClient && Multiplayer.IsServer();
    public int Connected => _peer == null ? 0 : Multiplayer.GetPeers().Length + 1;
    public int RequiredPlayers => _rules.Seats == MatchSeats.Teams ? 4 : 2;
    public string Status { get; private set; } = "";
    public bool Dedicated { get; private set; }
    public bool LocalRoom { get; private set; }
    private bool ServesRooms => Dedicated || LocalRoom;
    public int LocalRoomPort { get; private set; }
    public string LanEndpoint { get; private set; } = "";
    public string InternetEndpoint { get; private set; } = "";
    public string Reachability { get; private set; } = "";
    private RoomPortMapping? _portMapping;
    public bool OnlineLobby { get; private set; }
    public string RoomCode { get; private set; } = "";
    public MatchRules LobbyRules => _rules;
    public int[] Occupants { get; private set; } = Array.Empty<int>();
    public bool OwnsRoom => _owner != 0 && _owner == Multiplayer.GetUniqueId();
    public int SelfPeer => Multiplayer.GetUniqueId();
    public int LobbyRevision { get; private set; }
    public bool LobbyReady => Occupants.Length > 0;
    public bool Connecting { get; private set; }
    public bool DirectLobbyConnected => !OnlineLobby && !IsHosting &&
        _peer?.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected;
    private ulong _connectStarted;
    public static bool ValidRoomCode(string code) =>
        code.Trim().Length == 8 && code.Trim().ToUpperInvariant().All(c => CodeAlphabet.Contains(c));
    public static bool TryInvitation(string input,out string endpoint,out string code)
    {
        string[] fields = input.Trim().Split('#',2);
        endpoint = fields.Length == 2 ? fields[0].Trim() : "";
        code = fields[^1].Trim().ToUpperInvariant();
        return ValidRoomCode(code) && (fields.Length == 1 || TryEndpoint(endpoint,out _,out _));
    }

    public static string Invitation(string endpoint,string code) => $"{endpoint}#{code}";
    private int _owner;
    private string? _onlineRequest;
    private string _serverAddress = "";
    private int _serverPort = Port;
    private readonly Dictionary<int,ulong> _pendingPeers = new();
    private sealed record CreateRoom(MatchRules Rules,int Position);
    private MatchRules _rules = new();
    private readonly List<int> _joinOrder = new();

    public static MatchNetwork Get(Node node)
    {
        var current = node.GetTree().Root.GetNodeOrNull<MatchNetwork>("MatchNetwork");
        if (current != null) return current;
        var result = new MatchNetwork { Name = "MatchNetwork",ProcessMode = ProcessModeEnum.Always };
        node.GetTree().Root.CallDeferred(Node.MethodName.AddChild,result);
        return result;
    }

    public override void _Ready()
    {
        if (Multiplayer is SceneMultiplayer scene) scene.ServerRelay = false;
        Multiplayer.ConnectedToServer += () =>
        {
            if (Reconnecting)
            {
                RpcId(1,MethodName.ResumeMatch,_resumeKey);
                RequestStream();
                return;
            }
            if (OnlineLobby)
            {
                Status = L.T("Подключено. Ожидаем ответа сервера.");
                RpcId(1,MethodName.RequestRoom,GameManager.VersionLabel + "|" + _onlineRequest);
            }
            else { Connecting = false; Status = L.T("Подключено. Ожидаем запуска матча."); }
        };
        Multiplayer.ConnectionFailed += () => ConnectionLost(L.T("Не удалось подключиться."));
        Multiplayer.ServerDisconnected += () => ConnectionLost(L.T("Соединение с сервером закрыто."));
        Multiplayer.PeerDisconnected += id =>
        {
            _joinOrder.Remove((int)id);
            _pendingPeers.Remove((int)id);
            if (InMatch)
            {
                ReserveSeat((int)id);
                return;
            }
            if (ServesRooms)
            {
                if (!_seats.Remove((int)id,out var position)) return;
                Occupants[(int)position] = 0;
                _commandWindows.Remove((int)id);
                if (_seats.Count == 0) CallDeferred(MethodName.ResetDedicatedRoom);
                else
                {
                    if (_owner == id) _owner = _seats.Keys.First();
                    BroadcastRoom();
                }
                return;
            }
        };
        Multiplayer.PeerConnected += id =>
        {
            if (!IsHosting) return;
            if (ServesRooms || InMatch) _pendingPeers[(int)id] = Time.GetTicksMsec();
            else _joinOrder.Add((int)id);
        };
    }
    public int BotDifficulty(Team side)
    {
        if (_game.Rules.Positions != null) return _game.Rules.Positions[(int)side].Difficulty;
        return side == Team.Enemy && (!InMatch || _rules.Seats == MatchSeats.Coop) ? _game.Difficulty : -1;
    }
    public bool IsBot(Team team) => BotDifficulty(team) >= 0;
    public void Attach(GameManager game)
    {
        _game = game; _readyForState = InMatch && !game.MainMenuOpen; _sentResult = false;
        _resultData = null;
        _resultParts.Clear();
        ResetStream();
        ResetTempoVote();
        if (IsClient)
        {
            _lastSnapshot = Time.GetTicksMsec();
            RequestStream();
        }
        foreach (var alerts in _alerts) alerts.Clear();
    }
    public void Host(MatchRules rules,int? loopbackPort = null)
    {
        Close();
        _rules = rules;
        var peer = new ENetMultiplayerPeer();
        if (loopbackPort.HasValue) peer.SetBindIP("127.0.0.1");
        int port = loopbackPort ?? Port;
        var result = peer.CreateServer(port,rules.Seats == MatchSeats.Teams ? 3 : 1);
        if (result != Error.Ok) { peer.Dispose(); Status = L.F("Не удалось открыть UDP {0}: {1}",port,result); return; }
        _peer = peer; Multiplayer.MultiplayerPeer = peer;
        Status = L.F("Комната открыта · UDP {0}",port);
    }
    public bool StartDedicated(int port,bool loopback = false)
    {
        if (Dedicated) return true;
        var peer = new ENetMultiplayerPeer();
        if (loopback) peer.SetBindIP("127.0.0.1");
        var error = peer.CreateServer(port,24);
        if (error != Error.Ok) { peer.Dispose(); GD.PushError($"UDP {port}: {error}"); return false; }
        Dedicated = true;
        _peer = peer;
        Multiplayer.MultiplayerPeer = peer;
        GD.Print($"Space Fleet server listening on UDP {(loopback ? "127.0.0.1" : "*")}:{port}");
        return true;
    }

    public static bool ValidTunnel(string endpoint)
    {
        if (!TryEndpoint(endpoint,out var host,out _) || !endpoint.Contains(':') || endpoint.Contains('#') ||
            host.Equals("localhost",StringComparison.OrdinalIgnoreCase)) return false;
        return System.Net.IPAddress.TryParse(host,out _) ? RoomPortMapping.IsPublicIPv4(host) : host.Contains('.');
    }

    public bool HostLocalRoom(MatchRules rules,int port = Port,bool mapRouter = true,string tunnel = "")
    {
        Close();
        if (tunnel.Length > 0 && !ValidTunnel(tunnel))
        { Status = L.T("Укажите публичный адрес туннеля с внешним портом."); return false; }
        if (Dedicated || !rules.ValidLobby(true) || rules.Positions![0].Bot)
        { Status = L.T("Проверьте состав участников и команд."); return false; }
        var peer = new ENetMultiplayerPeer();
        if (tunnel.Length > 0) peer.SetBindIP("127.0.0.1");
        var error = peer.CreateServer(port,24);
        if (error != Error.Ok)
        {
            peer.Dispose();
            Status = L.F("Не удалось открыть сервер на UDP {0}. Возможно, этот порт уже занят.",port);
            return false;
        }
        _peer = peer;
        Multiplayer.MultiplayerPeer = peer;
        LocalRoom = true;
        OnlineLobby = true;
        LocalRoomPort = port;
        LanEndpoint = tunnel.Length > 0 ? "" : $"{RoomPortMapping.LanAddress()}:{port}";
        _rules = rules;
        Occupants = new int[rules.PositionCount];
        _owner = Multiplayer.GetUniqueId();
        Occupants[0] = _owner;
        _seats[_owner] = Team.Player;
        ChangeCode();
        Status = L.T("Комната открыта на этом ПК");
        Reachability = mapRouter ? L.T("Проверяем доступ через роутер…") : L.T("Доступно по локальной сети.");
        if (tunnel.Length > 0)
        {
            InternetEndpoint = tunnel;
            Reachability = L.F("Playit · {0}   →   UDP 127.0.0.1:{1}   ·   Держите агент открытым. Доступ извне не проверен.",tunnel,port);
        }
        else if (mapRouter) _portMapping = new RoomPortMapping(port);
        LobbyRevision++;
        return true;
    }

    private void ConnectionError(string message)
    {
        string host = _serverAddress;
        int port = _serverPort;
        Close();
        bool loopback = string.Equals(host,"localhost",StringComparison.OrdinalIgnoreCase) ||
            System.Net.IPAddress.TryParse(host,out var ip) && System.Net.IPAddress.IsLoopback(ip);
        Status = loopback ? L.F("Локальный сервер на UDP {0} не ответил. Выберите «Создать комнату» на компьютере хозяина.",port)
            : L.F("{0} Проверьте приглашение и доступ к UDP {1} на компьютере хозяина.",message,port);
    }

    public void OpenOnline(string endpoint,MatchRules? rules,string code = "",int position = 0)
    {
        Close();
        if (rules == null && !ValidRoomCode(code))
        { Status = L.T("Введите код комнаты из 8 символов."); return; }
        if (!TryEndpoint(endpoint,out _serverAddress,out _serverPort))
        { Status = L.T("Укажите адрес сервера и допустимый порт."); return; }
        OnlineLobby = true;
        _onlineRequest = rules != null ? JsonSerializer.Serialize(new CreateRoom(rules,position)) : code.Trim().ToUpperInvariant();
        var peer = new ENetMultiplayerPeer();
        var error = peer.CreateClient(_serverAddress,_serverPort);
        if (error != Error.Ok) { peer.Dispose(); Status = L.F("Не удалось подключиться: {0}",error); return; }
        _peer = peer;
        Multiplayer.MultiplayerPeer = peer;
        Status = L.T("Подключение к серверу…");
        Connecting = true; _connectStarted = Time.GetTicksMsec();
    }

    public static bool TryEndpoint(string endpoint,out string address,out int port)
    {
        address = endpoint.Trim(); port = Port;
        if (address.StartsWith('['))
        {
            int end = address.IndexOf(']');
            if (end < 0) return false;
            string suffix = address[(end + 1)..];
            address = address[1..end];
            if (!System.Net.IPAddress.TryParse(address,out _)) return false;
            return suffix.Length == 0 || suffix[0] == ':' && int.TryParse(suffix[1..],out port) && port is >= 1 and <= 65535;
        }
        if (System.Net.IPAddress.TryParse(address,out _)) return true;
        var fields = address.Split(':',2);
        address = fields[0];
        return Uri.CheckHostName(address) != UriHostNameType.Unknown &&
            (fields.Length == 1 || int.TryParse(fields[1],out port) && port is >= 1 and <= 65535);
    }

    private void ChangeCode()
    {
        string previous = RoomCode;
        do
        {
            RoomCode = new string(Enumerable.Range(0,8).Select(_ =>
                CodeAlphabet[System.Security.Cryptography.RandomNumberGenerator.GetInt32(CodeAlphabet.Length)]).ToArray());
        } while (RoomCode == previous);
    }

    public void RegenerateCode()
    {
        if (LocalRoom) RotateCodeFor(SelfPeer);
        else RpcId(1,MethodName.RotateCode);
    }
    [Rpc(MultiplayerApi.RpcMode.AnyPeer,TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RotateCode() => RotateCodeFor(Multiplayer.GetRemoteSenderId());
    private void RotateCodeFor(int sender)
    {
        if (!ServesRooms || InMatch || _owner != sender) return;
        ChangeCode();
        BroadcastRoom();
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer,TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestRoom(string request)
    {
        int sender = Multiplayer.GetRemoteSenderId();
        if (!ServesRooms || !_pendingPeers.Remove(sender)) return;
        if (request.Length > 4096 || InMatch) { Reject(sender,"На этом сервере уже идёт матч."); return; }
        string prefix = GameManager.VersionLabel + "|";
        if (!request.StartsWith(prefix,StringComparison.Ordinal))
        {
            Reject(sender,L.Message("Версии игры различаются. Для этой комнаты нужна версия {0}.",GameManager.VersionLabel));
            return;
        }
        request = request[prefix.Length..];
        int seat;
        if (request.StartsWith('{'))
        {
            if (LocalRoom || _owner != 0) { Reject(sender,"На этом сервере уже открыта комната."); return; }
            CreateRoom? create;
            try { create = JsonSerializer.Deserialize<CreateRoom>(request); }
            catch (JsonException) { create = null; }
            if (create?.Rules == null || !create.Rules.ValidLobby(true) || create.Position < 0 ||
                create.Position >= create.Rules.PositionCount || create.Rules.Positions![create.Position].Bot)
            { Reject(sender,"Проверьте состав участников и команд."); return; }
            var rules = create.Rules;
            seat = create.Position;
            _rules = rules;
            Occupants = new int[rules.PositionCount];
            _owner = sender;
            ChangeCode();
        }
        else
        {
            if (_owner == 0 || !string.Equals(request,RoomCode,StringComparison.Ordinal))
            { Reject(sender,"Комната с таким кодом не найдена."); return; }
            seat = Enumerable.Range(0,Occupants.Length).FirstOrDefault(i => Occupants[i] == 0 && !_rules.Positions![i].Bot,-1);
        }
        if (seat < 0) { Reject(sender,"Свободных мест для игроков нет."); return; }
        Occupants[seat] = sender;
        _seats[sender] = (Team)seat;
        BroadcastRoom();
    }

    private void Reject(int peer,string message)
    {
        RpcId(peer,MethodName.RoomError,message);
        _pendingPeers[peer] = 0;
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RoomError(string message)
    {
        if (!OnlineLobby) return;
        Close();
        OnlineLobby = true;
        Status = L.ReadMessage(message);
    }

    private void BroadcastRoom()
    {
        string payload = JsonSerializer.Serialize(_rules);
        if (LocalRoom) LobbyRevision++;
        foreach (int peer in _seats.Keys.Where(p => p != 1))
            RpcId(peer,MethodName.RoomState,payload,RoomCode,_owner,Occupants);
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RoomState(string rules,string code,int owner,int[] playerIds)
    {
        if (!OnlineLobby) return;
        _rules = JsonSerializer.Deserialize<MatchRules>(rules)!;
        RoomCode = code; _owner = owner; Occupants = playerIds;
        Connecting = false;
        LobbyRevision++;
        Status = L.T("Комната открыта");
    }

    public void SelectSeat(int position)
    {
        if (LocalRoom) ChooseSeatFor(SelfPeer,position);
        else RpcId(1,MethodName.ChooseSeat,position);
    }
    [Rpc(MultiplayerApi.RpcMode.AnyPeer,TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ChooseSeat(int position) => ChooseSeatFor(Multiplayer.GetRemoteSenderId(),position);
    private void ChooseSeatFor(int sender,int position)
    {
        if (!ServesRooms || InMatch || !_seats.TryGetValue(sender,out var old) ||
            position < 0 || position >= Occupants.Length || Occupants[position] != 0) return;
        var positions = _rules.Positions!.ToArray();
        if (positions[position].Bot)
        {
            if (sender != _owner) return;
            positions[(int)old] = positions[(int)old] with { Difficulty = positions[position].Difficulty };
            positions[position] = positions[position] with { Difficulty = -1 };
            _rules = _rules with { Positions = positions };
        }
        Occupants[(int)old] = 0; Occupants[position] = sender; _seats[sender] = (Team)position;
        BroadcastRoom();
    }

    public void EditRoom(MatchSlot[] positions,int removed = -1)
    {
        if (LocalRoom) EditRoomFor(SelfPeer,positions,removed);
        else RpcId(1,MethodName.UpdateRoom,JsonSerializer.Serialize(positions),removed);
    }
    [Rpc(MultiplayerApi.RpcMode.AnyPeer,TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void UpdateRoom(string payload,int removed)
    {
        if (!ServesRooms || InMatch || Multiplayer.GetRemoteSenderId() != _owner || payload.Length > 4096) return;
        MatchSlot[]? positions;
        try { positions = JsonSerializer.Deserialize<MatchSlot[]>(payload); }
        catch (JsonException) { return; }
        if (positions != null) EditRoomFor(Multiplayer.GetRemoteSenderId(),positions,removed);
    }

    private void EditRoomFor(int sender,MatchSlot[] positions,int removed)
    {
        if (!ServesRooms || InMatch || sender != _owner) return;
        var updated = _rules with { Positions = positions };
        if (!updated.ValidLobby(true)) return;
        var occupants = Occupants.ToList();
        if (removed >= 0)
        {
            if (removed >= occupants.Count || occupants[removed] != 0 || positions.Length != occupants.Count - 1) return;
            occupants.RemoveAt(removed);
        }
        else if (positions.Length == occupants.Count + 1) occupants.Add(0);
        else if (positions.Length != occupants.Count) return;
        if (occupants.Where((peer,i) => peer != 0 && positions[i].Bot).Any()) return;
        _rules = updated; Occupants = occupants.ToArray();
        for (int i = 0; i < Occupants.Length; i++)
            if (Occupants[i] != 0) _seats[Occupants[i]] = (Team)i;
        BroadcastRoom();
    }

    public void EditLobbyMap(int map,MatchMode mode,bool fog)
    {
        if (LocalRoom) UpdateLobbyMapFor(SelfPeer,map,mode,fog);
        else RpcId(1,MethodName.UpdateLobbyMap,map,(int)mode,fog);
    }
    [Rpc(MultiplayerApi.RpcMode.AnyPeer,TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void UpdateLobbyMap(int map,int mode,bool fog) => UpdateLobbyMapFor(Multiplayer.GetRemoteSenderId(),map,(MatchMode)mode,fog);
    private void UpdateLobbyMapFor(int sender,int map,MatchMode mode,bool fog)
    {
        if (!ServesRooms || InMatch || sender != _owner) return;
        var updated = _rules with { Map = map, Mode = mode, Fog = fog };
        if (!updated.ValidLobby(true)) return;
        _rules = updated;
        BroadcastRoom();
    }

    public bool CanLaunchOnline => OwnsRoom && LobbyReady &&
        LobbyRules.Positions!.Where((p,i) => !p.Bot && Occupants[i] == 0).Any() == false;
    public void RequestLaunch()
    {
        if (LocalRoom) LaunchRoomFor(SelfPeer);
        else RpcId(1,MethodName.LaunchRoom);
    }
    [Rpc(MultiplayerApi.RpcMode.AnyPeer,TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void LaunchRoom() => LaunchRoomFor(Multiplayer.GetRemoteSenderId());
    private void LaunchRoomFor(int sender)
    {
        if (!ServesRooms || InMatch || sender != _owner || !LobbyReady ||
            _rules.Positions!.Where((p,i) => !p.Bot && Occupants[i] == 0).Any()) return;
        string data = JsonSerializer.Serialize(_rules);
        foreach (var (peer,side) in _seats.Where(p => p.Key != 1)) BeginFor(peer,data,side);
        LocalTeam = _seats[_owner];
        InMatch = true;
        _game.CallDeferred(GameManager.MethodName.StartNetworkMatch,data);
    }

    private void ResetDedicatedRoom()
    {
        if (_seats.Count != 0 || _reserved.Count != 0) return;
        ClearReconnect();
        _owner = 0; RoomCode = ""; Occupants = Array.Empty<int>(); _commandWindows.Clear();
        if (InMatch)
        {
            InMatch = false;
            LocalTeam = Team.Player;
            _game.ResetDedicated();
        }
    }
    public void Shutdown()
    {
        if (_peer != null) Close();
    }
    public void Join(string address)
    {
        Close();
        if (!TryEndpoint(address,out var host,out int port)) { Status = L.T("Укажите адрес хозяина и допустимый порт."); return; }
        _serverAddress = host; _serverPort = port;
        var peer = new ENetMultiplayerPeer();
        var result = peer.CreateClient(host,port);
        if (result != Error.Ok) { peer.Dispose(); Status = L.F("Не удалось подключиться: {0}",result); return; }
        _peer = peer; Multiplayer.MultiplayerPeer = peer; Status = L.T("Подключение…");
        Connecting = true; _connectStarted = Time.GetTicksMsec();
    }
    public bool CanStart => IsHosting && !InMatch && Connected == RequiredPlayers;
    public void Launch()
    {
        if (!CanStart) return;
        _seats[1] = Team.Player;
        var peers = _joinOrder.Where(p => Multiplayer.GetPeers().Contains(p)).ToArray();
        if (peers.Length != RequiredPlayers - 1) return;
        for (int i = 0; i < peers.Length; i++)
        {
            var team = _rules.Seats == MatchSeats.Coop || (_rules.Seats == MatchSeats.Teams && i == 0) ? Team.Player : Team.Enemy;
            _seats[peers[i]] = team;
            BeginFor(peers[i],JsonSerializer.Serialize(_rules),team);
        }
        InMatch = true;
        _game.StartMatch(_rules);
    }
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Begin(string payload,int team,string resumeKey)
    {
        if (InMatch || resumeKey.Length != 64) return;
        _resumeKey = resumeKey;
        _lastSnapshot = Time.GetTicksMsec();
        _rules = JsonSerializer.Deserialize<MatchRules>(payload)!;
        LocalTeam = (Team)team; InMatch = true;
        Connecting = false;
        _game.CallDeferred(GameManager.MethodName.StartNetworkMatch,payload);
    }
    public void Close()
    {
        if (Dedicated) return;
        ClearReconnect();
        InMatch = false; _readyForState = false; LocalTeam = Team.Player; _seats.Clear(); _commandWindows.Clear(); _joinOrder.Clear();
        OnlineLobby = false; RoomCode = ""; Occupants = Array.Empty<int>(); _owner = 0; _onlineRequest = null; LobbyRevision++;
        LocalRoom = false; LocalRoomPort = 0; LanEndpoint = ""; InternetEndpoint = ""; Reachability = "";
        _pendingPeers.Clear();
        _portMapping?.Close(); _portMapping = null;
        Connecting = false;
        ReleasePeer();
        Status = "";
    }

    public void Order(IEnumerable<ShipController> ships,OrderKind order,Vector2 at,bool append = false)
        => Send("order",(int)order,at,ships.Select(s => s.Serial).ToArray(),append);
    public void Patrol(IEnumerable<ShipController> ships,IReadOnlyList<Vector2> points)
        => Send("patrol",0,points[0],ships.Select(s => s.Serial).ToArray(),
            data:JsonSerializer.Serialize(points.Skip(1).SelectMany(p => new[] { p.X,p.Y }).ToArray()));
    public void Formation(IEnumerable<ShipController> ships,Vector2 at,float facing)
        => Send("formation",Mathf.RoundToInt(facing * 10000),at,ships.Select(s => s.Serial).ToArray());
    public void Build(ShipController ship,InstallationKind kind,Vector2 at,bool append = false)
        => Send("build",(int)kind,at,new[] { ship.Serial },append);
    public void BuildRow(IEnumerable<ShipController> ships,InstallationKind kind,Vector2 start,Vector2 end,bool append)
        => Send("build",(int)kind,start,ships.Select(s => s.Serial).ToArray(),append,
            JsonSerializer.Serialize(new[] { end.X,end.Y }));
    public void Reclaim(IEnumerable<ShipController> ships,int wreck,bool append = false)
        => Send("reclaim",wreck,Vector2.Zero,ships.Where(s => s.CanBuild).Select(s => s.Serial).ToArray(),append);
    public void ClearArea(IEnumerable<ShipController> ships,Vector2 center,float radius,bool append)
        => Send("clear-area",Mathf.CeilToInt(radius),center,ships.Where(s => s.CanBuild).Select(s => s.Serial).ToArray(),append);
    public void SetRepair(IEnumerable<Installation> stations,bool enabled)
        => Send("dock-toggle",enabled ? 1 : 0,Vector2.Zero,stations.Select(s => s.Serial).ToArray());
    public void PrioritizeRepair(Installation station,ShipController ship)
        => Send("repair-target",station.Serial,Vector2.Zero,new[] { ship.Serial });
    public void PrioritizeRepair(Installation station,Installation target)
        => Send("dock-building",station.Serial,Vector2.Zero,new[] { target.Serial });
    public void Headquarters(BaseStation home)
        => Send("headquarters",home.Tier,Vector2.Zero,Array.Empty<int>(),home.Remaining>0);
    public void TurretOrder(IEnumerable<Installation> stations,ICombatTarget? target,bool append,bool includeHome=false)
    {
        var (type,id)=target switch
        {
            ShipController ship => ("ship",ship.Serial),
            Installation building => ("building",building.Serial),
            BaseStation home => ("base",(int)home.Team),
            _ => ("auto",0)
        };
        Send(includeHome ? "hq-fire" : "turret",id,Vector2.Zero,stations.Where(s=>s.HasGun).Select(s=>s.Serial).ToArray(),append,type);
    }
    public void RepairShip(IEnumerable<ShipController> builders,ShipController target,bool append)
        => Send("repair-ship",target.Serial,Vector2.Zero,builders.Where(s=>s.CanBuild).Select(s=>s.Serial).ToArray(),append);
    public void AssistProduction(IEnumerable<ShipController> builders,Installation target,bool append)
        => Send("assist-yard",target.Serial,Vector2.Zero,builders.Where(s=>s.CanBuild).Select(s=>s.Serial).ToArray(),append);
    public void RepairBuilding(IEnumerable<ShipController> builders,Installation target,bool append)
        => Send("repair-building",target.Serial,Vector2.Zero,builders.Where(s => s.CanBuild).Select(s => s.Serial).ToArray(),append);
    public void CancelUpgrade(Installation[] stations,InstallationUpgrade expected)
        => Send("cancel-upgrades",(int)expected,Vector2.Zero,stations.Select(s => s.Serial).ToArray());
    public void Assist(IEnumerable<ShipController> ships,int siteId,bool append)
        => Send("assist",siteId,Vector2.Zero,ships.Select(s => s.Serial).ToArray(),append);
    public void AssistBuilder(IEnumerable<ShipController> ships,int leaderId,bool append)
        => Send("assist-builder",leaderId,Vector2.Zero,ships.Where(s => s.CanBuild).Select(s => s.Serial).ToArray(),append);
    public void Upgrade(Installation[] stations,InstallationUpgrade upgrade)
        => Send("upgrade-structures",(int)upgrade,Vector2.Zero,stations.Select(s => s.Serial).ToArray());
    public void Rollback(Installation[] stations,InstallationUpgrade expected)
        => Send("rollback-structures",(int)expected,Vector2.Zero,stations.Select(s => s.Serial).ToArray());
    public void Dismantle(IEnumerable<ShipController> ships,Installation station,bool append)
        => Send("dismantle",station.Serial,Vector2.Zero,ships.Select(s => s.Serial).ToArray(),append);
    public void DismantleSite(IEnumerable<ShipController> ships,int siteId,bool append)
        => Send("dismantle-site",siteId,Vector2.Zero,ships.Select(s => s.Serial).ToArray(),append);
    public void Produce(Shipyard yard,Blueprint design,int count)
        => Send("produce",yard.YardNumber,Vector2.Zero,new[] { count },data:JsonSerializer.Serialize(design));
    public void RepeatProduction(IEnumerable<Shipyard> yards,Blueprint? design)
        => Send("repeat-production",0,Vector2.Zero,yards.Select(y => y.YardNumber).ToArray(),
            data:design == null ? "" : JsonSerializer.Serialize(design));
    public void CancelProduction(Shipyard yard,int orderId)
        => Send("cancel",yard.YardNumber,Vector2.Zero,new[] { orderId });
    public void Rally(Shipyard yard,Vector2 at)
        => Send("rally",yard.YardNumber,at,Array.Empty<int>());
    private void Send(string action,int value,Vector2 at,int[] ids,bool append = false,string data = "")
    {
        if (Reconnecting) return;
        if (IsClient) RpcId(1,MethodName.Command,action,value,at,ids,append,data);
        else Apply(_game.LocalTeam,action,value,at,ids,append,data);
    }
    [Rpc(MultiplayerApi.RpcMode.AnyPeer,TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Command(string action,int value,Vector2 at,int[] ids,bool append,string data)
    {
        int sender = Multiplayer.GetRemoteSenderId();
        if (!IsHosting || !InMatch || !_seats.TryGetValue(sender,out var team)) return;
        if (action == StreamRequest)
        {
            _chunkPeers.Add(sender);
            if (_readyForState) SendTempo(sender);
            return;
        }
        ulong now = Time.GetTicksMsec();
        if (!_commandWindows.TryGetValue(sender,out var window) || now - window.Start >= 1000) window = (now,0);
        if (window.Count >= 30) return;
        _commandWindows[sender] = (window.Start,window.Count + 1);
        if (action == "tempo") { HandleTempo(sender,value,append); return; }
        if (action == "tempo-vote") { HandleVote(sender,value,append); return; }
        Apply(team,action,value,at,ids,append,data);
    }
    public void Notice(Team team,string message,SoundCue? sound = null)
    {
        if (team == _game.LocalTeam && !Dedicated) NotifyClient(message,(int?)sound ?? -1);
        if (IsHosting)
            foreach (var seat in _seats.Where(p => p.Key != 1 && p.Value == team && Multiplayer.GetPeers().Contains(p.Key)))
                RpcId(seat.Key,MethodName.NotifyClient,message,(int?)sound ?? -1);
    }
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void NotifyClient(string message,int sound)
    {
        _game.Hud.Notify(L.ReadMessage(message));
        if (sound >= 0) _game.Audio.Play((SoundCue)sound);
    }
    public void Alert(Team team,TacticalEvent kind,Vector2 at,string message)
    {
        if (team == Team.Neutral || IsClient || _game.Finished) return;
        if (!StoreAlert(team,kind,at,message)) return;
        if (IsHosting && InMatch)
            foreach (var seat in _seats.Where(p => p.Key != 1 && p.Value == team && Multiplayer.GetPeers().Contains(p.Key)))
                RpcId(seat.Key,MethodName.AlertClient,(int)kind,at,message);
    }

    private bool StoreAlert(Team team,TacticalEvent kind,Vector2 at,string message)
    {
        message = L.ReadMessage(message);
        var alerts = _alerts[(int)team];
        alerts.RemoveAll(a => a.Expires <= _game.Elapsed);
        var contact = alerts.FirstOrDefault(a => a.Kind == kind &&
            (kind == TacticalEvent.Battle ? a.Position.DistanceTo(at) < 510 : a.Message == message && a.Position.DistanceTo(at) < 5));
        if (contact != null)
        {
            if (contact.Expires - _game.Elapsed > 10) return false;
            contact.Expires = _game.Elapsed + 14;
            contact.Position = at;
            return true;
        }
        if (alerts.Count >= 30) alerts.RemoveAt(0);
        if (team == _game.LocalTeam && kind == TacticalEvent.MineAttack) _game.Audio.Play(SoundCue.Alert);
        alerts.Add(new TacticalContact { Kind = kind,Position = at,Message = message,Expires = _game.Elapsed + 14 });
        return true;
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void AlertClient(int kind,Vector2 at,string message)
    {
        if (_readyForState && IsClient) StoreAlert(LocalTeam,(TacticalEvent)kind,at,message);
    }
    public void Burst(Vector2 at,Color color,float size)
    {
        if (!IsHosting || !InMatch) return;
        foreach (var seat in _seats)
            if (seat.Key != 1 && Multiplayer.GetPeers().Contains(seat.Key) && _game.World.CanSee(seat.Value,at))
                RpcId(seat.Key,MethodName.ShowBurst,at,color,size);
    }
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void ShowBurst(Vector2 at,Color color,float size)
    {
        if (_readyForState && IsClient) _game.Combat.ShowBurst(at,color,size);
    }
    internal void Shot(Vector2 from,Vector2 to,Team team,ModuleKind kind,ImpactType impact)
    {
        if (!IsHosting || !InMatch) return;
        foreach (var seat in _seats.Where(p => p.Key != 1 && Multiplayer.GetPeers().Contains(p.Key)))
            if (_game.World.CanSee(seat.Value,to) && _game.World.CanSee(seat.Value,from))
                RpcId(seat.Key,MethodName.ShowShot,from,to,(int)team,(int)kind,(int)impact);
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void ShowShot(Vector2 from,Vector2 to,int team,int kind,int impact)
    {
        if (_readyForState && IsClient) _game.Combat.ShowBeam(from,to,(Team)team,(ModuleKind)kind,(ImpactType)impact);
    }
    private void Apply(Team team,string action,int value,Vector2 at,int[] ids,bool append,string data)
    {
        if (_game.MainMenuOpen || _game.Finished || !float.IsFinite(at.X) || !float.IsFinite(at.Y) || ids.Length > 512 || data.Length > 12000) return;
        var world = _game.World;
        at = world.ClampPosition(at,0);
        if (action == "repeat-production")
        {
            Blueprint? repeat = null;
            if (data.Length > 0)
            {
                try { repeat = JsonSerializer.Deserialize<Blueprint>(data); }
                catch (JsonException) { return; }
                if (repeat == null || (_game.Rules.Strategic ? repeat.ValidateStrategic() : repeat.Validate()) != "") return;
            }
            foreach (var factory in world.YardsFor(team).Where(y => ids.Contains(y.YardNumber))) factory.SetRepeat(repeat);
            return;
        }
        if (action is "produce" or "cancel" or "rally")
        {
            var yard = world.ProductionFor(team).FirstOrDefault(y => y.YardNumber == value);
            if (yard == null) return;
            if (action == "rally") { yard.RallyPoint = at; yard.QueueRedraw(); return; }
            if (ids.Length != 1) return;
            if (action == "cancel") { yard.CancelOrder(ids[0]); return; }
            try
            {
                var design = JsonSerializer.Deserialize<Blueprint>(data);
                if (design == null || (_game.Rules.Strategic ? design.ValidateStrategic() : design.Validate()) != "") return;
                yard.Enqueue(design,Math.Clamp(ids[0],1,Shipyard.BatchLimit));
                if (yard.LastError.Length > 0) Notice(team,yard.LastError);
            }
            catch (JsonException) { }
            return;
        }
        if (action == "dock-toggle")
        {
            foreach (var station in _game.Strategy.Installations)
                if (station.Alive && station.Team == team && ids.Contains(station.Serial))
                    station.Dock?.SetRepair(value == 1);
            return;
        }
        if (action == "dock-building" && ids.Length == 1)
        {
            var dock = _game.Strategy.Installations.Find(s => s.Serial == value && s.Team == team && s.Alive)?.Dock;
            var targetBuilding = _game.Strategy.Installations.Find(s => s.Serial == ids[0] && s.Team == team && s.Alive);
            if (dock != null && targetBuilding != null) Notice(team,dock.Prioritize(targetBuilding));
            return;
        }
        if (action == "repair-target")
        {
            var station = _game.Strategy.Installations.Find(s => s.Serial == value && s.Team == team);
            if (station?.Dock == null || ids.Length != 1) return;
            var targetShip = world.Ships.Find(s => s.Team == team && s.Serial == ids[0] && s.Alive);
            if (targetShip == null) return;
            if (!targetShip.NeedsAmmo && !station.Dock.RepairEnabled) { Notice(team,"Ремонт выключен"); return; }
            if (!targetShip.NeedsAmmo && !targetShip.NeedsRepair) { Notice(team,"Корабль исправен."); return; }
            station.Dock.Prioritize(targetShip);
            if (!targetShip.NeedsRepair || !station.Dock.RepairEnabled) { Notice(team,"Пополнение боезапаса"); return; }
            Notice(team,L.Message("Приоритет ремонта · {0} #{1:00}",targetShip.Design,targetShip.Serial));
            return;
        }
        if (action=="headquarters")
        {
            var home=world.Bases[(int)team];
            if (home.Tier==value && (home.Remaining>0)==append) home.RequestTierChange();
            return;
        }
        if (action is "turret" or "hq-fire")
        {
            ICombatTarget? focus=data switch
            {
                "ship" => world.Ships.Find(s=>s.Serial==value),
                "building" => _game.Strategy.Installations.Find(s=>s.Serial==value),
                "base" => world.Bases.FirstOrDefault(b=>(int)b.Team==value),
                _ => null
            };
            if (data!="auto" && focus==null) return;
            int accepted=action=="hq-fire" && world.Bases[(int)team].AssignTarget(focus,append) ? 1 : 0;
            foreach(var gun in _game.Strategy.Installations)
                if(gun.Team==team && ids.Contains(gun.Serial) && gun.AssignTarget(focus,append)) accepted++;
            if (accepted==0) Notice(team,"Цель недоступна или очередь заполнена.");
            else if (focus==null) Notice(team,"Орудия ведут огонь автоматически.");
            return;
        }
        if (action is "upgrade-structures" or "rollback-structures" or "cancel-upgrades")
        {
            if (ids.Length == 0) return;
            var selected = ids.ToHashSet();
            var targets = _game.Strategy.Installations.Where(s => s.Team == team && s.Alive && selected.Contains(s.Serial)).ToArray();
            var stage = (InstallationUpgrade)value;
            if (targets.Length != ids.Length || targets.Any(s => s.Kind != targets[0].Kind))
            {
                Notice(team,"Состав группы изменился. Проверьте выделение.");
                return;
            }
            if (action == "upgrade-structures")
            {
                string error = _game.Strategy.Improve(targets,stage);
                if (error != "") Notice(team,error);
            }
            else if (action == "cancel-upgrades" && targets.All(s => s.Pending?.Id == stage))
            {
                foreach (var building in targets) building.CancelUpgrade(stage);
            }
            else if (action == "rollback-structures" && targets.All(s => s.Pending == null && s.Upgrade == stage && s.UpgradeInfo != null))
            {
                foreach (var building in targets) building.Rollback();
            }
            else Notice(team,"Уровень построек изменился. Проверьте выделение.");
            return;
        }
        var ships = world.Ships.Where(s => s.Team == team && s.Alive && ids.Contains(s.Serial)).ToArray();
        if (ships.Length == 0) return;
        if (action=="repair-ship")
        {
            var patient=world.Ships.Find(s=>s.Serial==value && s.Team==team && s.Alive);
            if (patient==null || !_game.Rules.Strategic) return;
            string error=_game.Strategy.RepairShip(ships,patient,append);
            Notice(team,error.Length>0 ? error : L.Message("Ремонт #{0:00}",patient.Serial));
            return;
        }
        if (action=="assist-yard")
        {
            var yard=_game.Strategy.Installations.Find(s=>s.Serial==value && s.Team==team && s.Alive);
            if (yard==null) return;
            string error=_game.Strategy.AssistProduction(ships,yard,append);
            Notice(team,error.Length>0 ? error : "Помощь верфи");
            return;
        }
        if (action == "repair-building")
        {
            var building = _game.Strategy.Installations.Find(s => s.Serial == value && s.Team == team && s.Alive);
            if (building == null) return;
            string error = _game.Strategy.Repair(ships,building,append);
            Notice(team,error.Length > 0 ? error : L.Message("Ремонт · {0}",building.TitleKey));
            return;
        }
        if (action == "clear-area")
        {
            if (value <= 0) return;
            int count = _game.Strategy.ClearArea(team,ships,at,value,append);
            Notice(team,count > 0 ? L.Message("Обломков для разбора · {0}",count) : "В области нет видимых обломков.");
            return;
        }
        if (action == "assist-builder" && _game.Rules.Strategic)
        {
            string error = _game.Strategy.AssistBuilder(team,ships,value,append);
            Notice(team,error.Length > 0 ? error : L.Message("Помощь сборщику #{0}",value));
            return;
        }
        if (action == "assist")
        {
            string error = _game.Strategy.Assist(team,ships,value,append);
            Notice(team,error.Length > 0 ? error : append ? "Стройка добавлена в очередь." : "Сборщики назначены на стройку.");
            return;
        }
        if (action == "dismantle-site")
        {
            Notice(team,_game.Strategy.DismantleSite(team,ships,value,append));
            return;
        }
        if (action == "dismantle")
        {
            var station = _game.Strategy.Installations.Find(s => s.Serial == value && s.Team == team && s.Alive);
            if (station != null && _game.Strategy.Dismantle(ships,station,append)) Notice(team,"Разбор добавлен в очередь.");
            return;
        }
        if (action == "patrol")
        {
            float[]? coords;
            try { coords = JsonSerializer.Deserialize<float[]>(data); }
            catch (JsonException) { return; }
            if (coords == null || coords.Length < 2 || coords.Length % 2 != 0 ||
                coords.Length > 2*(FleetOrders.MaxPatrolPoints-1) || !coords.All(float.IsFinite)) return;
            var route = new Vector2[1+coords.Length/2];
            route[0] = world.ClampPosition(at,0);
            for (int i=1;i<route.Length;i++)
                route[i] = world.ClampPosition(new Vector2(coords[2*i-2],coords[2*i-1]),0);
            foreach (var ship in ships) _game.Strategy.Cancel(ship);
            FleetOrders.Issue(ships,OrderKind.Patrol,route[0],patrol:route);
            return;
        }
        if (action == "formation")
        {
            if (value is < -31416 or > 31416) return;
            float facing = value / 10000f;
            foreach (var slot in FleetOrders.Line(ships,at,facing))
            {
                _game.Strategy.Cancel(slot.Ship);
                slot.Ship.MoveInFormation(slot.Position,facing);
            }
            return;
        }
        var builder = ships.FirstOrDefault(s => s.CanBuild);
        if (action == "build" && builder != null && Enum.IsDefined((InstallationKind)value))
        {
            var construction = (InstallationKind)value;
            var end = at;
            if (data.Length > 0)
            {
                float[]? position;
                try { position = JsonSerializer.Deserialize<float[]>(data); }
                catch (JsonException) { return; }
                if (position is not { Length: 2 } || !position.All(float.IsFinite)) return;
                end = world.ClampPosition(new Vector2(position[0],position[1]),0);
            }
            string error = _game.Strategy.BuildGroup(ships,construction,StrategicEconomy.Row(at,end).ToArray(),append);
            Notice(team,error.Length == 0 ? "План строительства принят." : error);
        }
        if (action == "reclaim" && builder != null)
        {
            var wreck = _game.Strategy.Wrecks.Find(w => w.Id == value && world.CanSee(team,w.Position));
            if (wreck != null)
                foreach (var collector in ships) _game.Strategy.Salvage(collector,wreck,append);
        }
        if (action != "order" || !Enum.IsDefined((OrderKind)value)) return;
        var kind = (OrderKind)value;
        if (!append) foreach (var ship in ships) _game.Strategy.Cancel(ship);
        var repair = world.RepairDocks.Where(d => d.Team == team).OrderBy(d => d.Position.DistanceSquaredTo(at)).FirstOrDefault();
        if (kind == OrderKind.Repair || (repair != null && repair.Position.DistanceTo(at) < 85 && kind == OrderKind.Move))
        {
            if (repair == null) { Notice(team,"Постройте ремонтную станцию."); return; }
            FleetOrders.Issue(ships,OrderKind.Repair,repair.Staging,null,append);
            foreach (var ship in ships) ship.RepairStation = repair;
            return;
        }
        var target = kind is OrderKind.Move or OrderKind.AttackMove or OrderKind.Attack ? world.TargetAt(team,at) : null;
        if (kind == OrderKind.Attack && target == null) return;
        FleetOrders.Issue(ships,target != null ? OrderKind.Attack : kind,target?.GlobalPosition ?? at,target,append,
            playerAttack:target != null || kind == OrderKind.AttackMove);
        if (target != null && !append)
        {
            int empty = ships.Count(s => s.OutOfAmmo && s.EngagementRange <= 0);
            if (empty > 0) Notice(team,L.Message("Без боезапаса · {0}. Идут к цели. Пополнение у базы, верфи или ремонтной станции.",empty));
        }
    }

    public override void _Process(double delta)
    {
        if (InMatch && _readyForState && GodotObject.IsInstanceValid(_game) && !_game.Finished) MeasureLink();
        if (InMatch && IsClient)
        {
            UpdateConnection();
            return;
        }
        if (_reserved.Count > 0) ExpireSeats();
        if (Connecting && Time.GetTicksMsec() - _connectStarted > 10000)
        {
            ConnectionError(L.T("Сервер не ответил."));
        }
        if (_portMapping?.Result is { IsCompletedSuccessfully: true } result)
        {
            var (endpoint,status) = result.Result;
            if (Reachability != status)
            {
                InternetEndpoint = endpoint; Reachability = status;
                LobbyRevision++;
            }
        }
        if (_pendingPeers.Count != 0)
            foreach (var (peer,at) in _pendingPeers.Where(p => Time.GetTicksMsec() - p.Value > 10000).ToArray())
            {
                _pendingPeers.Remove(peer);
                _peer?.DisconnectPeer(peer);
            }
        if (!InMatch || !IsHosting || !_readyForState || !GodotObject.IsInstanceValid(_game) || _game.MainMenuOpen) return;
        if (_game.Finished)
        {
            if (!_sentResult)
            {
                _sentResult = true;
                foreach (int peer in _seats.Keys.Where(p => p != 1))
                    SendResult(peer);
            }
            return;
        }
        CheckTempoVote();
        _clock -= GameManager.RealDelta(delta);
        if (_clock > 0) return;
        _clock = .18f;
        _sequence++;
        var connected = Multiplayer.GetPeers();
        foreach (var seat in _seats)
            if (seat.Key != 1 && connected.Contains(seat.Key))
                SendSnapshot(seat.Key,MatchSnapshot.Read(_game,seat.Value));
    }
    // Send history only after victory, in order, even when returning to a finished match.
    private void SendResult(int peer)
    {
        _resultData ??= JsonSerializer.SerializeToUtf8Bytes(_game.Report).Compress(FileAccess.CompressionMode.Deflate);
        const int size = 1024;
        for (int i = 0; i < _resultData.Length; i += size)
        {
            int end = Math.Min(i+size,_resultData.Length);
            RpcId(peer,MethodName.Finish,end == _resultData.Length ? (int)_game.Winner : -1,_resultData[i..end]);
        }
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Finish(int winner,byte[] part)
    {
        if (!IsClient || !_readyForState || !GodotObject.IsInstanceValid(_game) || _game.Finished ||
            part.Length > 1024 || _resultParts.Count >= 1024*1024) return;
        _resultParts.AddRange(part);
        _lastSnapshot = Time.GetTicksMsec();
        if (winner < 0) return;
        var json = _resultParts.ToArray().DecompressDynamic(2*1024*1024,FileAccess.CompressionMode.Deflate);
        _resultParts.Clear();
        var report = JsonSerializer.Deserialize<MatchReport>(json);
        if (report == null || report.History.Count == 0 || report.Final.Sides.Length != _game.Rules.PositionCount) return;
        _reconnectUntil = 0;
        _game.EndMatch((Team)winner,report);
    }

    // Chunks may arrive in any order. The receiver orders complete snapshots.
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable,TransferChannel = 1)]
    private void State(byte[] payload)
    {
        if (!IsClient || !_readyForState || !GodotObject.IsInstanceValid(_game) || _game.MainMenuOpen || _game.Finished) return;
        if (!ReceiveSnapshot(ref payload)) return;
        var json = payload.DecompressDynamic(16 * 1024 * 1024,FileAccess.CompressionMode.Deflate);
        if (json.Length == 0 || JsonSerializer.Deserialize<MatchSnapshot>(json) is not { } snapshot) return;
        if (snapshot.Time < _game.Elapsed) return;
        snapshot.Write(_game);
        _maxGap = Math.Max(_maxGap,SnapshotAge);
        _lastSnapshot = Time.GetTicksMsec();
        if (Reconnecting)
        {
            GD.Print($"NET restored after {_attempts} attempts");
            _reconnectUntil = 0;
            _game.Hud.Notify(L.T("Связь восстановлена. Флот снова под вашим управлением."));
        }
    }
}
