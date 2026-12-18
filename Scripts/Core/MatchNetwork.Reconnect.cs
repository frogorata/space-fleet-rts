using Godot;
using System;
using System.Collections.Generic;
using RandomNumberGenerator = System.Security.Cryptography.RandomNumberGenerator;

namespace SpaceFleet;

public partial class MatchNetwork
{
    private const ulong GraceMs = 120_000;
    private const ulong SnapshotTimeoutMs = 8_000;
    // A seat is identified by its own random credential, even when two peers share a team.
    private readonly Dictionary<int,string> _playerKeys = new();
    private readonly Dictionary<string,(Team Side,ulong Until,bool Owner)> _reserved = new();
    private string _resumeKey = "";
    private ulong _lastSnapshot, _reconnectUntil, _retryAt, _attemptUntil;
    public bool Reconnecting => _reconnectUntil != 0;
    private int _attempts;
    public int SecondsLeft => (int)Math.Ceiling(Math.Max(0, (double)_reconnectUntil - Time.GetTicksMsec()) / 1000);

    private void BeginFor(int peer,string rules,Team side)
    {
        string key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _playerKeys[peer] = key;
        RpcId(peer,MethodName.Begin,rules,(int)side,key);
    }

    private void ReserveSeat(int peer)
    {
        if (!_seats.Remove(peer,out var side)) return;
        InvalidateTempoVote();
        _chunkPeers.Remove(peer);
        GD.Print($"NET seat={(int)side} disconnected");
        _commandWindows.Remove(peer);
        if (ServesRooms) Occupants[(int)side] = 0;
        if (_playerKeys.Remove(peer,out var key) && !_sentResult)
        {
            _reserved[key] = (side,Time.GetTicksMsec() + GraceMs,_owner == peer);
            // Wait for ENet to finish processing simultaneous disconnects before notifying peers.
            Callable.From(() => Announce(L.Message("{0} потерял связь. Ждём возвращения до 2 минут.",_rules.PositionName((int)side)))).CallDeferred();
        }
        if (Dedicated && _seats.Count == 0 && _reserved.Count == 0)
            CallDeferred(MethodName.ResetDedicatedRoom);
    }

    private void Announce(string text)
    {
        if (!InMatch || !_readyForState || !GodotObject.IsInstanceValid(_game)) return;
        if (!Dedicated) _game.Hud.Notify(L.ReadMessage(text));
        foreach (int peer in _seats.Keys)
            if (peer != 1) RpcId(peer,MethodName.NotifyClient,text,-1);
    }

    private void ExpireSeats()
    {
        ulong now = Time.GetTicksMsec();
        foreach (var pair in _reserved)
            if (now >= pair.Value.Until) _reserved.Remove(pair.Key);
        if (Dedicated && _reserved.Count == 0 && _seats.Count == 0)
            CallDeferred(MethodName.ResetDedicatedRoom);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer,TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ResumeMatch(string key)
    {
        int peer = Multiplayer.GetRemoteSenderId();
        if (!IsHosting || _seats.ContainsKey(peer)) return;
        if (!InMatch || !_pendingPeers.Remove(peer) || key.Length != 64 ||
            !_reserved.TryGetValue(key,out var seat) || Time.GetTicksMsec() >= seat.Until)
        {
            _peer?.DisconnectPeer(peer);
            return;
        }
        _reserved.Remove(key);
        _seats[peer] = seat.Side;
        InvalidateTempoVote();
        _playerKeys[peer] = key;
        if (ServesRooms) Occupants[(int)seat.Side] = peer;
        if (seat.Owner) _owner = peer;
        if (_game.Finished)
        {
            SendResult(peer);
            return;
        }
        Announce(L.Message("{0} вернулся в матч.",_rules.PositionName((int)seat.Side)));
        _clock = 0; // Send the usual full, visibility-filtered snapshot on the next tick.
    }

    private void ConnectionLost(string message)
    {
        if (!IsClient)
        {
            ConnectionError(message);
            return;
        }
        if (GodotObject.IsInstanceValid(_game) && _game.Finished) return;
        ulong now = Time.GetTicksMsec();
        if (!Reconnecting)
        {
            GD.Print($"NET interrupted: {message} rtt={PingMs}ms age={SnapshotAge}ms");
            _reconnectUntil = now + GraceMs;
            _attempts = 0;
            if (_readyForState && GodotObject.IsInstanceValid(_game)) _game.InputController.CancelMode();
        }
        // ENet callbacks run during polling. Replace the peer later, outside that callback.
        _attemptUntil = 0;
        _retryAt = now + (_attempts == 0 ? 500UL : 2000UL);
    }

    private void UpdateConnection()
    {
        if (!_readyForState || !GodotObject.IsInstanceValid(_game) || _game.Finished) return;
        ulong now = Time.GetTicksMsec();
        // Give a degraded but live feed more time. A silent server still times out normally.
        bool receiving = _lastPart != 0 && now - _lastPart < 2000;
        if (!Reconnecting && SnapshotAge >= (receiving ? 2 * SnapshotTimeoutMs : SnapshotTimeoutMs))
            ConnectionLost(L.T("Нет обновлений от сервера."));
        if (!Reconnecting) return;
        if (_attemptUntil > now && now < _reconnectUntil) return;
        if (_peer != null) ReleasePeer();
        if (now >= _reconnectUntil || now < _retryAt) return;
        _attempts++;
        var peer = new ENetMultiplayerPeer();
        if (peer.CreateClient(_serverAddress,_serverPort) != Error.Ok)
        {
            peer.Dispose();
            _retryAt = now + 2000;
            return;
        }
        _peer = peer;
        _attemptUntil = now + 6000;
        Multiplayer.MultiplayerPeer = peer;
    }

    private void ReleasePeer()
    {
        if (_peer == null) return;
        Multiplayer.MultiplayerPeer = null;
        _peer.Close();
        _peer.Dispose();
        _peer = null;
        _resultParts.Clear();
        _stream = new();
    }

    private void ClearReconnect()
    {
        _resumeKey = "";
        _playerKeys.Clear();
        _reserved.Clear();
        _lastSnapshot = _reconnectUntil = _attemptUntil = _retryAt = 0;
        _attempts = 0;
    }
}
