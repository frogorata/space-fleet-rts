using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace SpaceFleet;

public partial class RoomChecks : Node
{
    private async Task Wait(Func<bool> done)
    {
        ulong deadline = Time.GetTicksMsec() + 18000;
        while (!done())
        {
            if (Time.GetTicksMsec() > deadline) throw new InvalidOperationException("Lobby operation timed out.");
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        }
    }

    private static void Check(bool success,string message)
    {
        if (!success) throw new InvalidOperationException(message);
        GD.Print("PASS ROOM: " + message);
    }

    public async void Run(GameManager game,string[] args)
    {
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            var net = game.Network;
            if (args.Contains("--room-test-quick"))
            {
                if (game.Rules.Mode==MatchMode.Attrition)
                {
                    Check(game.Rules.Fog && game.Rules.PositionCount==2 && game.AI.Enabled,
                        "quick start enters a two-side match against the AI");
                    game.QuitGame();
                    return;
                }
                game.Menus.ShowMain();
                ButtonNamed(game,L.T("Играть")).EmitSignal(Button.SignalName.Pressed);
                ButtonNamed(game,L.T("Новая игра")).EmitSignal(Button.SignalName.Pressed);
                return;
            }
            if (args.Contains("--room-test-sandbox"))
            {
                if (game.Sandbox == null)
                {
                    Check(game.Hud.Admin == null,"ordinary matches do not expose admin controls");
                    game.Menus.ShowPlayModes();
                    ButtonNamed(game,L.T("Песочница")).EmitSignal(Button.SignalName.Pressed);
                    if (args.Contains("--preset-ai"))
                    {
                        var add = (Button)game.Menus.FindChild("AddSeat",true,false);
                        for (int i=1;i<SandboxSession.Teams;i++) add.EmitSignal(Button.SignalName.Pressed);
                        Check(add.Disabled,"sandbox setup caps the lobby at eight teams");
                    }
                    ButtonNamed(game,L.T("Играть")).EmitSignal(Button.SignalName.Pressed);
                }
                else if (args.Contains("--preset-ai"))
                {
                    Check(game.World.Bases.Count(b=>b.Alive)==8 && game.World.Ships.Count==8 &&
                        game.World.Bases.Skip(1).All(b => game.Network.BotDifficulty(b.Team)==1) &&
                        game.World.Bases.Select(b=>b.Position).Distinct().Count()==8,"seven preset bots start with separate HQs and builders");
                    await Wait(()=>game.Strategy.ConstructionPlan(Team.Side8).Any());
                    Check(game.Rules.PositionName(7)=="H1","eighth side is active");
                    GD.Print("PRESET AI CHECKS PASSED");
                    game.QuitGame();
                }
                else
                {
                    await CheckSandbox(game);
                    game.QuitGame();
                }
                return;
            }
            if (args.Contains("--room-test-stream"))
            {
                CheckStream();
                game.QuitGame();
                return;
            }
            if (args.Contains("--room-test-code-ui"))
            {
                await CheckSavedCode(game,args);
                game.QuitGame();
                return;
            }
            if (args.Contains("--room-test-menus"))
            {
                if (game.Rules.Mode == MatchMode.Attrition)
                {
                    var options = (Button)game.Hud.FindChild("BuildMine",true,false);
                    Check(options.ButtonPressed && !options.Disabled,
                        "default skirmish selects an available mine in the builder menu");
                    options.EmitSignal(Button.SignalName.Pressed);
                    Check(game.InputController.Placement == InstallationKind.Mine,"build button activates mine placement");
                    game.Menus.ShowPlayModes();
                    ButtonNamed(game,"Песочница").EmitSignal(Button.SignalName.Pressed);
                    ButtonNamed(game,"Играть").EmitSignal(Button.SignalName.Pressed);
                    return;
                }
                if (game.Rules.Mode == MatchMode.Sandbox)
                {
                    Check(game.World.Bases.Count(b => b.Alive) == 1 && game.Economy.Income(game.LocalTeam)==5 &&
                        game.Rules.Mining && !game.Rules.Fog,"sandbox starts without opponents and with construction resources");
                    game.QuitGame();
                    return;
                }
                game.Settings.Language=L.Language;
                game.Menus.ShowMain();
                ButtonNamed(game,L.T("История матчей")).EmitSignal(Button.SignalName.Pressed);
                ((Button)game.Menus.FindChild("NavSettings",true,false)).EmitSignal(Button.SignalName.Pressed);
                Check(game.Menus.CurrentScreen=="Settings" && game.Menus.FindChild("MainNavigation",true,false)!=null,
                    "history and settings retain the navigation column");
                game.Menus.HandleEscape();
                ButtonNamed(game,L.T("Играть")).EmitSignal(Button.SignalName.Pressed);
                ButtonNamed(game,L.T("Кооператив")).EmitSignal(Button.SignalName.Pressed);
                ButtonNamed(game,L.T("Создать комнату")).EmitSignal(Button.SignalName.Pressed);
                Check(net.LocalRoom && net.LobbyRules.Positions is [{ Group:0,Bot:false },{ Group:0,Bot:false },
                    { Group:1,Bot:true },{ Group:1,Bot:true }],"co-op room starts with two allied humans against two bots");
                game.Menus.HandleEscape();
                game.Menus.HandleEscape();
                Check(ButtonNamed(game,"Сюжетный режим · в разработке").Disabled,"campaign is marked as a future mode");
                ButtonNamed(game,"Мультиплеер").EmitSignal(Button.SignalName.Pressed);
                ButtonNamed(game,"Войти по коду").EmitSignal(Button.SignalName.Pressed);
                var join = (ConfirmationDialog)game.Menus.FindChild("ConnectionDialog",true,false);
                Check(join.GetOkButton().Disabled,"empty code disables entry");
                join.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
                Check(!net.Connecting && !net.LobbyReady && game.Menus.CurrentScreen == "Multiplayer","empty submission stays in multiplayer");
                var codeField = (LineEdit)join.FindChild("RoomCode",true,false);
                codeField.Text = "ABCDEFGH";
                codeField.EmitSignal(LineEdit.SignalName.TextChanged,codeField.Text);
                Check(!join.GetOkButton().Disabled,"valid code enables entry");
                codeField.Text = "[::1]:24731#ABCDEFGH";
                codeField.EmitSignal(LineEdit.SignalName.TextChanged,codeField.Text);
                Check(!join.GetOkButton().Disabled &&
                    MatchNetwork.TryInvitation(codeField.Text,out var ipv6,out var parsedCode) &&
                    ipv6 == "[::1]:24731" && parsedCode == "ABCDEFGH","invitation accepts IPv6 and extracts the code");
                Check(!RoomPortMapping.IsPublicIPv4("100.64.10.2") && !RoomPortMapping.IsPublicIPv4("192.168.10.2"),
                    "private and carrier NAT addresses are not offered as internet invitations");
                game.Menus.HandleEscape();
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                ButtonNamed(game,"Прямое подключение").EmitSignal(Button.SignalName.Pressed);
                var direct = (ConfirmationDialog)game.Menus.FindChild("ConnectionDialog",true,false);
                Check(game.Menus.CurrentScreen == "Multiplayer" && direct.GetOkButton().Disabled,"direct connection is a popup over multiplayer");
                game.Menus.HandleEscape();
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                ButtonNamed(game,"Создать комнату").EmitSignal(Button.SignalName.Pressed);
                Check(net.LocalRoom && net.OwnsRoom && game.Menus.CurrentScreen == "OnlineLobby","create button starts a server and opens the room without an address");
                Check(MatchNetwork.TryInvitation(MatchNetwork.Invitation(net.LanEndpoint,net.RoomCode),out var local,out _) &&
                    MatchNetwork.TryEndpoint(local,out _,out int port) && port == MatchNetwork.Port,"local room prepares a pasteable invitation");
                game.Menus.HandleEscape();
                Check(!net.LocalRoom && !net.LobbyReady,"leaving a locally hosted room closes its server");
                ButtonNamed(game,"Создать через Playit").EmitSignal(Button.SignalName.Pressed);
                var tunnel = (ConfirmationDialog)game.Menus.FindChild("TunnelDialog",true,false);
                var tunnelField = (LineEdit)tunnel.FindChild("TunnelAddress",true,false);
                foreach (string invalid in new[] { "127.0.0.1:24731","192.168.1.109:24731","example.org","example.org:0","https://example.org:5334" })
                    Check(!MatchNetwork.ValidTunnel(invalid),"invalid or local tunnel rejected");
                tunnelField.Text = "server.example.org:30889";
                tunnelField.EmitSignal(LineEdit.SignalName.TextChanged,tunnelField.Text);
                Check(!tunnel.GetOkButton().Disabled,"public tunnel enables host button");
                tunnel.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
                Check(net.LocalRoom && net.InternetEndpoint == tunnelField.Text && net.LanEndpoint == "" &&
                    game.Menus.CurrentScreen == "OnlineLobby","tunnel host provides external port without UPnP");
                Check(ButtonNamed(game,"Только код").Visible,"short code available after initial invitation");
                game.Menus.HandleEscape();
                game.Menus.ShowPlayModes();
                ButtonNamed(game,L.T("Сражение")).EmitSignal(Button.SignalName.Pressed);
                var teamChoice = game.Menus.FindChildren("*","OptionButton",true,false).OfType<OptionButton>()
                    .First(choice => choice.ItemCount > 0 && choice.GetItemText(0) == "Команда A");
                Check(teamChoice.ItemCount == 7 && teamChoice.GetItemText(6) == "Команда G","team selection ends at G");
                var mode = (OptionButton)game.Menus.FindChild("MatchMode",true,false);
                Check(mode.GetItemText(mode.Selected) == "Истощение","skirmish starts in mining mode");
                ButtonNamed(game,"Играть").EmitSignal(Button.SignalName.Pressed);
                return;
            }
            if (args.Contains("--room-test-offline"))
            {
                if (game.Rules.Positions == null)
                {
                    var positions = Enumerable.Range(0,10).Select(i => new MatchSlot(i / 5,i == 7 ? -1 : i % 4)).ToArray();
                    var five = new MatchRules(4,MatchMode.Attrition,true,Seats: MatchSeats.Custom,Positions: positions);
                    Check(five.ValidLobby(false),"5v5 rules validate");
                    game.StartMatch(five);
                    return;
                }
                Check(game.LocalTeam == Team.Side8 && game.Rules.PositionName(7) == "B3","offline player starts at the selected position");
                Check(game.World.Bases.Count == 10 && game.World.Bases.Select(b => b.Position).Distinct().Count() == 10,"ten separate starting bases");
                Check(game.Rules.Allied(Team.Side6,game.LocalTeam) && !game.Rules.Allied(Team.Player,game.LocalTeam),"alliances match lobby teams");
                var combatTarget = game.Combat.FindTarget(game.LocalTeam,game.World.Bases[5].Position,120);
                Check(combatTarget == null,"autofire ignores allied bases");
                Check(game.Network.BotDifficulty(Team.Side4) == 3 && game.Network.BotDifficulty(game.LocalTeam) == -1,"bots retain individual difficulty");
                foreach (var b in game.World.Bases.Take(5).ToArray()) b.ReceiveHit(100000,b.Position,b.Position);
                Check(game.Finished && game.Victory,"5v5 ends when the final opposing base falls");
                game.QuitGame();
                return;
            }
            bool localOwner = args.Contains("--room-test-local-owner");
            bool owner = localOwner || args.Contains("--room-test-owner");
            int map = args.Contains("--bastion") ? 6 : 3;
            const string tunnelArg = "--test-tunnel=";
            string publicEndpoint = args.FirstOrDefault(a => a.StartsWith(tunnelArg))?[tunnelArg.Length..] ?? "";
            if (publicEndpoint.Length > 0)
                Check(localOwner && MatchNetwork.ValidTunnel(publicEndpoint),"explicit test tunnel for the local host");
            if (!net.InMatch)
            {
                if (owner)
                {
                    var positions = localOwner
                        ? new[] { new MatchSlot(0,-1),new MatchSlot(1,2),new MatchSlot(2,1) }
                        : new[] { new MatchSlot(0,-1),new MatchSlot(1,2),new MatchSlot(2,-1) };
                    var rules = new MatchRules(4,MatchMode.Attrition,true,Seats: MatchSeats.Custom,Positions: positions);
                    if (localOwner)
                    {
                        string tunnel = publicEndpoint.Length > 0 ? publicEndpoint :
                            args.Contains("--test-playit") ? "server.example.org:30889" : "";
                        int hostPort = publicEndpoint.Length > 0 ? MatchNetwork.Port : 24732;
                        Check(net.HostLocalRoom(rules,hostPort,mapRouter:false,tunnel:tunnel),"player starts an in-process room server");
                        net.SelectSeat(2);
                        positions = net.LobbyRules.Positions!.ToArray();
                        positions[0] = positions[0] with { Difficulty = -1 };
                        net.EditRoom(positions);
                    }
                    else net.OpenOnline("127.0.0.1:24732",rules,position:2);
                    await Wait(() => net.LobbyReady);
                    Check(net.OwnsRoom && net.Occupants[2] == net.SelfPeer,"creator keeps chosen C1 position");
                    string oldCode = net.RoomCode;
                    net.RegenerateCode();
                    await Wait(() => net.RoomCode != oldCode);
                    Check(net.Occupants[2] == net.SelfPeer,"regenerating keeps the creator and changes the code");
                    string codePath = args.FirstOrDefault(a => a.StartsWith("--room-code-file="))?[17..] ?? "res://TestResults/code-room.txt";
                    using (var file = FileAccess.Open(codePath,FileAccess.ModeFlags.Write) ??
                        throw new InvalidOperationException("Could not write room code to the test file."))
                        file.StoreString(MatchNetwork.Invitation(publicEndpoint.Length > 0 ? net.InternetEndpoint : "127.0.0.1:24732",net.RoomCode) + "/" + oldCode);
                    if (args.Contains("--hold-code-ui"))
                    {
                        int revision = net.LobbyRevision;
                        await Wait(() => net.LobbyRevision >= revision + 4);
                        Check(net.Occupants[0] == 0,"guest joined and left the lobby twice");
                        game.QuitGame();
                        return;
                    }
                    await Wait(() => net.CanLaunchOnline);
                    net.EditLobbyMap(map,MatchMode.Attrition,false);
                    await Wait(() => net.LobbyRules.Map == map && !net.LobbyRules.Fog);
                    net.EditRoom(net.LobbyRules.Positions!.Append(new MatchSlot(1,3)).ToArray());
                    await Wait(() => net.Occupants.Length == 4);
                    string joinedCode = net.RoomCode;
                    net.RegenerateCode();
                    await Wait(() => net.RoomCode != joinedCode);
                    Check(net.Occupants[0] != 0,"regenerating keeps connected guests");
                    net.RequestLaunch();
                }
                else
                {
                    var invite = args.First(a => a.StartsWith("--code="))[7..].Split('/');
                    Check(MatchNetwork.TryInvitation(invite[0],out string endpoint,out string code),"guest parses the copied address and code");
                    net.OpenOnline(endpoint,null,"");
                    Check(!net.Connecting && !net.LobbyReady,"empty code never starts a network connection");
                    net.OpenOnline(endpoint,null,invite[1]);
                    await Wait(() => net.Status == L.T("Комната с таким кодом не найдена."));
                    Check(!net.LobbyReady,"wrong room code rejects a join");
                    net.OpenOnline(endpoint,null,code);
                    await Wait(() => net.LobbyReady);
                    Check(net.Occupants[0] == net.SelfPeer,"friend joins by code and sees its seat");
                }
                return;
            }
            Check(game.Rules.PositionCount == 4 && game.Rules.Positions!.Last().Difficulty == 3,"lobby edits reach both clients");
            Check(game.Rules.Map == map && !game.Rules.Fog,"server uses map and fog chosen inside the lobby");
            Check(game.LocalTeam == (owner ? Team.Side3 : Team.Player),"network clients start at their chosen positions");
            if (localOwner) Check(net.LocalRoom && !net.IsClient,"host plays inside the authoritative match");
            await Wait(() => game.Elapsed > 2);
            if (map == 6)
            {
                var world = game.World;
                GD.Print($"Bastion {game.Level.Id}: {world.Points.Count(p => p.Guarded)} guarded, {game.Strategy.Wrecks.Count} ruins, {world.Installations.Count} structures, bases {string.Join(", ",world.Bases.Select(b => b.Position))}");
                Check(world.Points.All(p => p.Guarded == world.Bases.All(b => b.Position.DistanceTo(p.Position) >= 1400)),
                    "both players see guards outside the spawn zones");
                Check(game.Strategy.Wrecks.Any(w => w.Design == null) && world.Installations.Any(s => s.Team == Team.Neutral),
                    "both players see ruins and neutral structures");
            }
            var ship = game.World.Ships.Single(s => s.Team == game.LocalTeam);
            net.Order(new[] { ship },OrderKind.Move,ship.Position + Vector2.Down * 420);
            await Wait(() => ship.Order == OrderKind.Move);
            Check(ship.Order == OrderKind.Move,"server executes orders from the assigned position");
            if (args.Contains("--check-report"))
            {
                await CheckReport(game,localOwner);
                game.QuitGame();
                return;
            }
            if (args.Contains("--check-long-link"))
            {
                await CheckLongLink(game,localOwner,ship);
                game.QuitGame();
                return;
            }
            if (args.Contains("--check-reconnect"))
                await CheckReconnect(game,localOwner,args.Contains("--check-stall"));
            if (localOwner && args.Contains("--host-test-shots"))
            {
                var target = game.World.Ships.Single(s => s.Team == Team.Player);
                await Wait(() => target.Order == OrderKind.Move);
                var origin = target.Position + Vector2.Up * 500;
                game.Combat.LaunchMissile(origin,target,5,game.LocalTeam);
                var tracer = target.Position + Vector2.Up * 140;
                game.Combat.Fire(tracer,target,target.Position,1,game.LocalTeam,false);
            }
            if (args.Contains("--check-shots"))
            {
                await Wait(() => game.Combat.ReplicaBeamsReceived > 0);
                Check(game.Combat.ReplicaBeamsReceived > 0,"guest receives the short-lived ballistic tracer");
                await Wait(() => game.Combat.FirstReplicaMissilePosition.HasValue);
                var start = game.Combat.FirstReplicaMissilePosition!.Value;
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                Check(game.Combat.FirstReplicaMissilePosition is { } next && start.DistanceTo(next) > .1f,
                    "guest advances missile visuals between authoritative snapshots");
            }
            if (localOwner) await Wait(() => net.Connected == 1);
            game.QuitGame();
        }
        catch (Exception error) { GD.PushError(error.ToString()); game.QuitGame(1); }
    }

    private async Task CheckReport(GameManager game,bool host)
    {
        var net = game.Network;
        var guest = game.World.Ships.Single(s => s.Team == Team.Player);
        if (host)
        {
            var target = game.Strategy.Spawn(InstallationKind.Defense,Team.Player,guest.Position+Vector2.Right*140);
            target.Hp -= 170;
            await Wait(() => game.Strategy.ConstructionPlan(Team.Player).Any(p => p.Repairing && p.Working));
            await Wait(() => !target.NeedsRepair);
            Check(!game.Strategy.Busy(guest),"server finished guest repair");
            // A long timeline must cross multiple reliable packets and keep the last sample.
            for (int i=1;i<=610;i++)
            {
                game.ApplyReplicaTime(game.Elapsed + 6);
                game.Economy.Collect(Team.Player,2);
                game.Report.Record(game);
            }
            game.EndMatch(Team.Player);
        }
        else
        {
            await Wait(() => game.Strategy.Installations.Any(s => s.Team == Team.Player && s.Kind == InstallationKind.Defense));
            Check(guest.BlueprintName == L.T("Сборщик"),"guest sees stock ship in local language");
            var target = game.Strategy.Installations.First(s => s.Team == Team.Player && s.Kind == InstallationKind.Defense);
            game.InputController.Select(new[] {guest});
            game.InputController.Command(target.Position,false);
            await Wait(() => game.Strategy.ConstructionPlan(Team.Player).Any(p => p.Repairing && p.Working));
            Check(game.Hud.FindChildren("*","Label",true,false).OfType<Label>()
                .Any(l => l.Text == L.F("Ремонт · {0}",L.T("Турель"))),"guest sees repair notice in local language");
            Check(game.Report.History.Count == 0,"opponent history is unavailable during play");
            await Wait(() => game.Finished);
        }
        var history = game.Report.History;
        Check(game.Victory != host && history.Count is > 240 and <= 480 && history[0].Time == 0 &&
            game.Elapsed == history[^1].Time && game.Elapsed > 3600 && history[^1].Sides.Length == 4,
            "final report includes every seat, opening sample and exact finish");
        var totals = history[^1].Sides[0];
        Check(totals.Buildings == StrategicEconomy.Price(InstallationKind.Defense) && totals.Fleet > 0 &&
            totals.Earned > 1220 && totals.Value == totals.Fleet + totals.Reserve + totals.Buildings,"matching final assets and earnings");
        for (int i=0;i<5;i++)
            ((Button)game.Hud.FindChild($"ResultMetric{i}",true,false)).EmitSignal(Button.SignalName.Pressed);
        Check(game.Hud.FindChild("MatchChart",true,false) is ResultChart,"all five graph controls open");
        if (host) await Wait(() => net.Connected == 1);
    }

    private static void CheckStream()
    {
        var rng = new Random(23);
        foreach (int length in new[] { 1,1024,1025,2048,3101,4096,4097,8218,38510 })
        {
            var data = new byte[length];
            rng.NextBytes(data);
            var packets = SnapshotStream.Encode(1,data).ToArray();
            for (int lost = -1; lost < packets.Length; lost++)
            {
                var stream = new SnapshotStream();
                int applied = 0;
                foreach (var packet in packets.Where((_,i) => i != lost).Reverse().SelectMany(p => new[] { p,p }))
                {
                    var input = packet;
                    if (!stream.Receive(ref input)) continue;
                    if (!input.SequenceEqual(data)) throw new InvalidOperationException("Bad reconstructed payload");
                    applied++;
                }
                int parts = (length+1023)/1024;
                bool unprotected = parts % 4 == 1 && lost == packets.Length-1;
                if (applied != (unprotected ? 0 : 1)) throw new InvalidOperationException($"Delivery {length}/{lost}");
            }
        }
        Check(true,"out-of-order, duplicate and missing parts across frame sizes");
        var receiver = new SnapshotStream();
        var old = SnapshotStream.Encode(4,new byte[3000]).ToArray();
        var newer = SnapshotStream.Encode(5,new byte[100]).Single();
        Check(!receiver.Receive(ref old[0]) && receiver.Receive(ref newer) &&
            !receiver.Receive(ref old[1]) && !receiver.Receive(ref old[2]),"late data never rewinds the world");
    }

    private async Task CheckLongLink(GameManager game,bool host,ShipController ship)
    {
        var net = game.Network;
        if (host)
        {
            await Wait(() => game.World.Ships.Any(s => s.Team == Team.Player && s.Order == OrderKind.Move));
            await Wait(() => game.Elapsed >= 12);
            var designs = FleetCatalogue.Defaults();
            for (int i = 0; i < 48; i++)
            {
                var pos = new Vector2(5100 + (i % 8) * 210,3000 + (i / 8) * 220);
                var unit = game.World.SpawnShip(Team.Player,designs[6+i%4],pos);
                unit.GiveOrder(OrderKind.Move,pos + Vector2.Right * 4000);
            }
        }
        ulong deadline = Time.GetTicksMsec() + 70000, last = Time.GetTicksMsec(), largestGap = 0;
        int frames = 0;
        while (game.Elapsed < 51)
        {
            float previous = game.Elapsed;
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            ulong now = Time.GetTicksMsec();
            if (now > deadline || net.Reconnecting || (host && net.Connected < 2))
                throw new InvalidOperationException($"Link interrupted at {game.Elapsed:0.0}s, last update {now-last} ms ago.");
            if (previous == game.Elapsed) continue;
            frames++;
            largestGap = Math.Max(largestGap,now-last);
            last = now;
        }
        if (!host)
        {
            Check(game.World.Ships.Count(s => s.Team == Team.Player) >= 49 && frames > 100 && largestGap < 3000,
                $"fleet stayed in sync for 51s, {frames} snapshots, longest gap {largestGap} ms");
            net.Order(new[] { ship },OrderKind.Hold,ship.Position);
        }
        await Wait(() => game.World.Ships.Any(s => s.Team == Team.Player && s.Order == OrderKind.Hold));
        Check(net.InMatch && !net.Reconnecting,"late guest order confirmed");
        if (host) await Wait(() => net.Connected == 1);
    }

    private async Task CheckSavedCode(GameManager game,string[] args)
    {
        string invitation = args.Single(a => a.StartsWith("--code="))[7..];
        Check(MatchNetwork.TryInvitation(invitation,out var endpoint,out var code),"UI test received valid invitation");
        game.Settings.OnlineServer = "";
        game.Menus.ShowMultiplayer();
        foreach (bool first in new[] { true,false })
        {
            ButtonNamed(game,"Войти по коду").EmitSignal(Button.SignalName.Pressed);
            var popup = (ConfirmationDialog)game.Menus.FindChild("ConnectionDialog",true,false);
            var address = (LineEdit)popup.FindChild("ServerAddress",true,false);
            var field = (LineEdit)popup.FindChild("RoomCode",true,false);
            if (first && !MatchNetwork.ValidTunnel(endpoint)) address.Text = endpoint;
            if (!first) Check(address.Text == endpoint,"second login restores server from disk");
            field.Text = first ? invitation : code;
            field.EmitSignal(LineEdit.SignalName.TextChanged,field.Text);
            popup.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
            await Wait(() => game.Menus.CurrentScreen == "OnlineLobby");
            Check(game.Network.LobbyReady && game.Network.RoomCode == code,first ? "full invitation opens lobby" : "short code alone reopens lobby");
            game.Menus.HandleEscape();
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            game.Settings.OnlineServer = "";
            game.Settings.LoadSettings();
        }
    }

    private async Task CheckReconnect(GameManager game,bool host,bool stall)
    {
        var net = game.Network;
        var ship = game.World.Ships.Single(s => s.Team == Team.Player);
        await Wait(() => ship.Order == OrderKind.Move);
        // Acknowledge the first replicated move before the host drops the connection.
        if (!host) net.Order(new[] { ship },OrderKind.Patrol,ship.Position + Vector2.Right * 260);
        else await Wait(() => ship.Order == OrderKind.Patrol);
        foreach (var order in new[] { OrderKind.Hold,OrderKind.Idle })
        {
            int previous = host ? net.Occupants[0] : net.SelfPeer;
            float before = game.Elapsed;
            if (host)
            {
                if (stall && order == OrderKind.Idle)
                {
                    // Stop sending snapshots while the ENet connection is still alive.
                    net.SetProcess(false);
                    try { await Wait(() => net.Occupants[0] == 0); }
                    finally { net.SetProcess(true); }
                }
                else
                {
                    Multiplayer.MultiplayerPeer.DisconnectPeer(previous);
                    await Wait(() => net.Occupants[0] == 0);
                }
                Check(net.InMatch && ship.Alive,"disconnected fleet remains on the server");
                await Wait(() => net.Occupants[0] != 0 && net.Occupants[0] != previous);
                Check(net.Occupants[2] == net.SelfPeer,"guest gets its original seat without replacing the host");
            }
            else
            {
                await Wait(() => net.Reconnecting);
                await Wait(() => game.Menus.FindChild("Reconnect",true,false) is Control { Visible:true });
                Check(net.SecondsLeft > 0 && net.IsClient,"reconnecting guest remains a client and sees a countdown");
                await Wait(() => !net.Reconnecting);
                Check(net.SelfPeer != previous && net.LocalTeam == Team.Player && game.Elapsed > before &&
                    game.World.Ships.Contains(ship),"new peer receives fresh state for the original fleet");
                net.Order(new[] { ship },order,ship.Position);
            }
            await Wait(() => ship.Order == order);
            Check(ship.Order == order,"post-reconnect order reached the original ship");
            if (host && order == OrderKind.Hold) await Wait(() => game.Elapsed > before + 1.8f);
        }
        if (host)
        {
            await Wait(() => ship.Order == OrderKind.Patrol);
            Multiplayer.MultiplayerPeer.DisconnectPeer(net.Occupants[0]);
            await Wait(() => net.Occupants[0] == 0);
            game.EndMatch(Team.Player);
            await Wait(() => net.Occupants[0] != 0);
        }
        else
        {
            net.Order(new[] { ship },OrderKind.Patrol,ship.Position + Vector2.Right * 260);
            await Wait(() => net.Reconnecting);
            await Wait(() => game.Finished);
            Check(game.Victory && !net.Reconnecting,"guest receives the result if the match ends during reconnect");
            Check(game.Report.History.Count > 1 && game.Report.Final.Sides.Length == 4,"reconnected guest receives full report");
        }
    }

    private async Task CheckSandbox(GameManager game)
    {
        var editor = game.Sandbox!;
        var panel = game.Hud.Admin!;
        var world = game.World;
        var input = game.InputController;
        var economy = game.Economy;
        void Press(string name) => ((Button)panel.FindChild("Sandbox"+name,true,false)).EmitSignal(Button.SignalName.Pressed);
        void Click(Vector2 point,MouseButton button = MouseButton.Left,bool shift = false,Vector2 drag = default)
        {
            using var down = new InputEventMouseButton { Position = world.GetCanvasTransform()*point,
                ButtonIndex = button,Pressed = true,ShiftPressed = shift };
            input._UnhandledInput(down);
            if (!input.Dragging && editor.ShipOrigin==null) return;
            down.Pressed = false;
            down.Position += drag;
            input._Input(down);
        }
        Check(world.Bases.Count(b => b.Alive)==1 && world.Ships.Count==1 && game.Rules.Mining && !game.Rules.Fog &&
            economy.Resources(Team.Player) is >=640 and <660 && economy.Income(Team.Player)==5 && economy.Income(Team.Enemy)==0,
            "sandbox starts with just one side and standard resources");
        game.TogglePause();
        using var toggle = new InputEventKey { Keycode=Key.F2,Pressed=true };
        input._Input(toggle);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        Check(((Button)panel.FindChild("SandboxSpawn",true,false)).IsVisibleInTree(),"F2 opens the admin panel while paused");
        async Task Capture(string name)
        {
            if (DisplayServer.GetName()=="headless") return;
            for (int i=0;i<5;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var frame = GetViewport().GetTexture().GetImage();
            frame.SavePng($"res://TestResults/0910-{name}-{L.Language}.png");
        }
        await Capture("sandbox");
        var enemy = game.Level.BasePosition(Team.Enemy);
        Press("Side1");
        ((OptionButton)panel.FindChild("SandboxDesign",true,false)).Select(1);
        Press("Spawn");
        Click(enemy,shift:true);
        Click(enemy+Vector2.Down*190);
        var ship = world.Ships.First(s => s.Team==Team.Enemy);
        Check(world.Ships.Count==3 && editor.Active==null && game.Network.BotDifficulty(Team.Enemy)<0 &&
            economy.Resources(Team.Enemy)==640 && game.LocalTeam==Team.Player,"free repeated enemy spawn without AI or changing sides");
        Click(ship.Position);
        Click(enemy+Vector2.Left*280,MouseButton.Right);
        Check(game.LocalTeam==Team.Enemy && input.Selected.Single()==ship && ship.Order==OrderKind.Move,
            "clicking an enemy ship transfers control and delivers an order");
        Press("Grant");
        Check(economy.Resources(Team.Enemy)==1640 && economy.Resources(Team.Player)<660,"separate resource grants");
        Press("Erase");
        Click(ship.Position);
        Check(!ship.Alive && !world.Ships.Contains(ship) && !game.Strategy.Wrecks.Any(w=>w.Position==enemy),"eraser removes without salvage");
        Press("Side0");
        Press("Control");
        Check(game.LocalTeam==Team.Player && input.Selected.Count==0,"switching sides clears stale selection");
        Press("Side1");
        Press("Bot");
        Click(enemy);
        Check(world.Bases[1].Alive && game.Network.BotDifficulty(Team.Enemy)==1 && world.Ships.Any(s=>s.Team==Team.Enemy && s.CanBuild),
            "create AI places HQ and builder");
        game.AI._PhysicsProcess(2);
        Check(game.Strategy.ConstructionPlan(Team.Enemy).Any(p=>p.Kind==InstallationKind.Mine),"sandbox AI starts mining");
        Click(world.Ships.First(s=>s.Team==Team.Enemy && s.CanBuild).Position);
        Check(game.LocalTeam==Team.Enemy && game.Network.BotDifficulty(Team.Enemy)==1,"manual takeover keeps AI enabled");
        Press("Side2");
        var deposit = world.Points.First(p=>!game.Strategy.PlannedAt(p.Position) &&
            game.Strategy.ValidateSite(InstallationKind.Mine,p.Position)=="").Position;
        editor.Begin(new SandboxSession.Tool(SandboxSession.Action.Building,Team.Side3,Kind:InstallationKind.Mine,Upgrade:InstallationUpgrade.MineFortress));
        Click(deposit+Vector2.Right*10);
        Check(game.Strategy.Installations.Any(s=>s.Team==Team.Side3 && s.Position==deposit && s.HasGun && s.Hp==1800),
            "direct T3 placement snaps to ore and applies stats");
        Press("Place");
        Click(enemy);
        Check(editor.Active!=null && !world.Bases[2].Alive,"blocked placement does not replace another side's HQ");
        Click(enemy,MouseButton.Right);
        Check(editor.Active==null,"right click cancels placement");
        var site = Enumerable.Range(1,12).Select(i=>world.MapSize/2+Vector2.Right.Rotated(i*.5f)*450)
            .First(p=>game.Strategy.ValidateSite(InstallationKind.Yard1,p)=="" && !game.Strategy.PlannedAt(p));
        var catalogue = (OptionButton)panel.FindChild("SandboxBuilding",true,false);
        catalogue.Select(Enumerable.Range(0,catalogue.ItemCount).First(i=>catalogue.GetItemText(i)==L.T("Верфь T3")));
        Press("Place");
        Click(site);
        Check(world.YardsFor(Team.Side3).Single().Tier==3,"panel creates a working T3 yard");
        Click(site);
        Check(input.SelectedYards.Single().Tier==3 && game.LocalTeam==Team.Side3,"clicking a foreign yard selects it for production");
        Press("Erase");
        Click(site);
        Check(!world.Yards.Any() && input.SelectedYards.Count==0,"eraser clears the selected production yard");
        ((OptionButton)panel.FindChild("SandboxCount",true,false)).Select(2);
        Press("Spawn");
        Click(site,drag:Vector2.Up*80);
        Check(world.Ships.Where(s=>s.Team==Team.Side3).All(s=>Mathf.IsEqualApprox(s.Rotation,-Mathf.Pi/2)),
            "a drag sets the heading for every spawned ship");
        Check(world.Ships.Count(s=>s.Team==Team.Side3)==5,"one click spawns the requested fleet size");
        Press("Bot");
        Click(site);
        Check(world.Bases[2].Alive && game.Network.BotDifficulty(Team.Side3)>=0,"AI can take over an existing fleet");
        world.Bases[2].ReceiveHit(100000,enemy,site);
        Check(!game.Finished && !world.Bases[2].Alive && game.Network.BotDifficulty(Team.Side3)>=0 &&
            game.Strategy.MineRuins(deposit)?.Structure is { Abandoned:true,Upgrade:InstallationUpgrade.MineFortress } &&
            !game.Strategy.Installations.Any(s=>s.Team==Team.Side3) && economy.Income(Team.Side3)==0,
            "HQ loss leaves an abandoned mine, no income and the AI setting intact");
        Press("Stats");
        Check(game.ModalOpen && game.Hud.FindChild("MatchChart",true,false)!=null && game.Report.Final.Sides.Length==8,
            "live sandbox statistics cover all eight sides");
        await Capture("stats");
        game.Hud.CloseModal();
        Check(game.ManualPause && !game.Finished,"closing stats preserves the existing pause");
        var old = game.Strategy.Wrecks.ToArray();
        double before = economy.Resources(Team.Enemy);
        Press("Kill");
        Check(world.Ships.Count>0,"destruction requires confirmation");
        Press("Kill");
        Check(!world.Bases.Any(b=>b.Alive) && world.Ships.Count==0 && old.All(game.Strategy.Wrecks.Contains) &&
            game.Strategy.Wrecks.Count>old.Length && economy.Resources(Team.Enemy)==before && !game.Finished,
            "mass destruction preserves existing wrecks and funds and creates new wrecks");
        Press("Clear");
        Check(game.Strategy.Wrecks.Count>0,"first clear click only requests confirmation");
        Press("Clear");
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        Check(!world.Bases.Any(b=>b.Alive) && world.Ships.Count==0 && game.Strategy.Installations.Count==0 &&
            game.Strategy.Wrecks.Count==0 && !game.Strategy.ConstructionPlan(Team.Enemy).Any() &&
            economy.Resources(Team.Enemy)==640 && !game.Finished,"clear removes bases, ships, orders, wrecks and resets funds");
        var spot=game.Level.BasePosition(Team.Player);
        game.Camera.Focus(spot);
        game.Camera.Position=spot;
        Press("Range");
        Click(spot);
        var dummy=editor.Target!;
        var meter=dummy.Meter!;
        Check(dummy.Team==Team.Neutral && world.TargetAt(game.LocalTeam,spot)==dummy &&
            game.Combat.FindTarget(Team.Enemy,spot,100)==dummy,"all teams can target the training station");
        Click(spot);
        Check(game.LocalTeam==Team.Side3,"clicking the target never switches to a neutral side");
        var shooter=spot+Vector2.Left*210;
        game.Combat.Fire(shooter,dummy,spot,65,Team.Enemy,ModuleKind.TwinBlaster);
        game.Combat.Fire(shooter,dummy,spot,35,Team.Player,ModuleKind.Cannon);
        Check(meter.Hits==2 && meter.Total==100 && meter.Dps(game.Elapsed)==20 && dummy.Hp==dummy.MaxHp,
            "two blaster sprites count as one hit, both teams contribute actual damage");
        game.Combat.LaunchMissile(shooter,dummy,45,Team.Enemy);
        Check(meter.Hits==2,"missile launch is not damage");
        game.TogglePause();
        await Wait(()=>meter.Hits==3);
        game.TogglePause();
        Check(meter.Total==145 && meter.Dps(game.Elapsed)==29,"missile damage counted on impact");
        await Capture("target");
        Check(meter.Dps(game.Elapsed)==29 && meter.Dps(game.Elapsed+5)==0 && meter.Total==145,
            "pause freezes DPS, expired damage stays in the cumulative total");
        Press("ResetDps");
        Check(meter.Hits==0 && meter.Total==0 && editor.Target==dummy,"reset keeps the target in place");
        var gunship=world.SpawnShip(game.LocalTeam,FleetCatalogue.Defaults()[1],shooter);
        input.Select(new[]{gunship});
        Click(spot,MouseButton.Right);
        Check(gunship.AttackTarget==dummy,"right-click assigns the dummy as a manual target");
        game.TogglePause();
        await Wait(()=>meter.Hits>0);
        game.TogglePause();
        Check(meter.Total>0 && gunship.Weapons.Any(w=>w.LastFired>=0),"a real ship salvo registers damage and triggers recoil");
        Press("Erase");
        Click(gunship.Position);
        Check(!gunship.Alive && editor.Target==dummy,"erasing the shooter preserves its readings");
        Press("Range");
        Click(enemy);
        Check(!dummy.Alive && editor.Target?.Position.DistanceTo(enemy)<.01f && game.Strategy.Installations.Count==1,
            "move replaces the target at the clicked location");
        Press("EndRange");
        Check(editor.Target==null && game.Strategy.Installations.Count==0 && game.Strategy.Wrecks.Count==0,"closing weapon test leaves no wrecks");
        Press("Range");
        Click(spot);
        Press("Erase");
        Click(spot);
        Check(editor.Target==null,"eraser also closes the weapon test");
        Press("Side0");
        catalogue.Select(0);
        Press("Place");
        Click(spot);
        Check(world.Bases[0].Alive && world.Bases[0].Production!.Enqueue(FleetCatalogue.Builder()) &&
            economy.Resources(Team.Player)<640,"a restored HQ can start ordinary paid production");
        Press("Side3");
        Press("Bot");
        Click(enemy);
        game.TogglePause();
        await Wait(() => game.Strategy.ConstructionPlan(Team.Side4).Any(p=>p.Kind == InstallationKind.Mine));
        Check(game.LocalTeam==Team.Side3 && world.Bases[3].Alive && game.Network.BotDifficulty(Team.Side4)==1,
            "fourth team runs independently after a reset");
        GD.Print("SANDBOX CHECKS PASSED");
    }

    private static Button ButtonNamed(GameManager game,string title) =>
        game.Menus.FindChildren("*","Button",true,false).OfType<Button>().Single(b => b.Text == title);
}
