using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace SpaceFleet;

public partial class MatchNetwork
{
    // Keep the existing RPC list. Older guests continue receiving plain Deflate.
    private const string StreamRequest = "snapshot-parts-v2";
    private readonly HashSet<int> _chunkPeers = new();
    private SnapshotStream _stream = new();
    private int _sequence, _frames, _bytes, _parts, _peak;
    private ulong _nextSample, _nextReport, _maxGap, _lastPart;
    public int PingMs { get; private set; }
    public ulong SnapshotAge => IsClient ? Time.GetTicksMsec() - _lastSnapshot : 0;

    private void ResetStream()
    {
        _stream = new();
        _sequence = _frames = _bytes = _parts = _peak = PingMs = 0;
        _maxGap = _nextSample = _lastPart = 0;
        _nextReport = Time.GetTicksMsec() + 5000;
        _chunkPeers.Clear();
        _clock = 0;
    }

    private void RequestStream() =>
        RpcId(1,MethodName.Command,StreamRequest,0,Vector2.Zero,Array.Empty<int>(),false,"");

    private void SendSnapshot(int peer,MatchSnapshot snapshot)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(snapshot).Compress(FileAccess.CompressionMode.Deflate);
        _frames++;
        if (_chunkPeers.Contains(peer))
        {
            foreach (var part in SnapshotStream.Encode(_sequence,data))
                SendPacket(peer,part);
        }
        else SendPacket(peer,data);
    }

    private void SendPacket(int peer,byte[] packet)
    {
        _peak = Math.Max(_peak,packet.Length);
        _bytes += packet.Length;
        _parts++;
        RpcId(peer,MethodName.State,packet);
    }

    private bool ReceiveSnapshot(ref byte[] data)
    {
        _parts++;
        _bytes += data.Length;
        _peak = Math.Max(_peak,data.Length);
        _lastPart = Time.GetTicksMsec();
        if (!_stream.Receive(ref data)) return false;
        _frames++;
        return true;
    }

    private void MeasureLink()
    {
        ulong now = Time.GetTicksMsec();
        if (_peer == null || now < _nextSample) return;
        _nextSample = now + 500;
        PingMs = 0;
        foreach (var id in Multiplayer.GetPeers())
        {
            if (!IsClient && !_seats.ContainsKey(id)) continue;
            var link = _peer.GetPeer(id);
            if (link != null)
                PingMs = Math.Max(PingMs,(int)link.GetStatistic(ENetPacketPeer.PeerStatistic.RoundTripTime));
        }
        if (now < _nextReport) return;
        _nextReport = now + 5000;
        string role = IsClient ? $"guest gapMax={_maxGap}ms age={SnapshotAge}ms skippedTotal={_stream.Skipped} repairedTotal={_stream.Repairs}"
            : $"host upgraded={_chunkPeers.Count}";
        GD.Print($"NET t={_game.Elapsed:0.0} {role} rtt={PingMs}ms frames={_frames} packets={_parts} bytes={_bytes} peak={_peak}");
        _frames = _parts = _bytes = _peak = 0;
        _maxGap = 0;
    }
}
