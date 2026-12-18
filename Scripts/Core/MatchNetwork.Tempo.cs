using Godot;
using System;
using System.Collections.Generic;

namespace SpaceFleet;

public partial class MatchNetwork
{
    // Votes belong to connections, not teams. Two co-op players can share one fleet.
    private readonly HashSet<int> _approvals = new();
    private int _nextVote;
    private ulong _voteDeadline;
    private bool _votersChanged;
    public int TempoVoteId { get; private set; }
    public int ProposedSpeed { get; private set; }
    public bool ProposedPause { get; private set; }
    public bool ApprovedTempo { get; private set; }
    public int Approvals { get; private set; }
    public int Voters { get; private set; }
    public int VoteSeconds => (int)Math.Ceiling(Math.Max(0,(double)_voteDeadline-Time.GetTicksMsec())/1000);

    public void ProposeTempo(int index,bool pause)
    {
        if (Reconnecting || TempoVoteId != 0 || !InMatch || Dedicated) return;
        if (IsClient) Send("tempo",index,Vector2.Zero,Array.Empty<int>(),pause);
        else HandleTempo(1,index,pause);
    }

    public void VoteTempo(bool agree)
    {
        if (Reconnecting || TempoVoteId == 0 || !InMatch || Dedicated) return;
        if (IsClient) Send("tempo-vote",TempoVoteId,Vector2.Zero,Array.Empty<int>(),agree);
        else HandleVote(1,TempoVoteId,agree);
    }

    private void HandleTempo(int peer,int index,bool pause)
    {
        if (!_readyForState || _game.Finished || TempoVoteId != 0 || !_seats.ContainsKey(peer)) return;
        bool changingPause = pause != _game.ManualPause;
        if (index < 0 || index >= GameManager.Speeds.Length ||
            Math.Abs(_game.SpeedIndex-index) != (changingPause ? 0 : 1)) return;
        TempoVoteId = ++_nextVote;
        ProposedSpeed = index;
        ProposedPause = pause;
        _voteDeadline = Time.GetTicksMsec() + 20000;
        HandleVote(peer,TempoVoteId,true);
    }

    private void HandleVote(int peer,int id,bool agree)
    {
        if (!_readyForState || _game.Finished || id == 0 || id != TempoVoteId || !_seats.ContainsKey(peer)) return;
        if (_votersChanged || VoteSeconds == 0 || !agree)
        {
            CancelTempoVote();
            return;
        }
        if (!_approvals.Add(peer)) return;
        if (_approvals.Count == _seats.Count)
        {
            _game.ApplyTempo(ProposedSpeed,ProposedPause);
            _clock = 0;
            ResetTempoVote();
        }
        BroadcastTempo();
    }

    private void ResetTempoVote()
    {
        _approvals.Clear();
        TempoVoteId = Approvals = Voters = 0;
        ApprovedTempo = _votersChanged = false;
        _voteDeadline = 0;
    }

    private void InvalidateTempoVote() => _votersChanged = TempoVoteId != 0;

    private void CheckTempoVote()
    {
        if (TempoVoteId != 0 && (_votersChanged || VoteSeconds == 0)) CancelTempoVote();
    }

    private void CancelTempoVote()
    {
        ResetTempoVote();
        BroadcastTempo();
        Announce(L.Message("Голосование завершено. Темп игры не изменился."));
    }

    private void BroadcastTempo()
    {
        Approvals = _approvals.Count;
        Voters = _seats.Count;
        ApprovedTempo = _approvals.Contains(1);
        foreach (int peer in _seats.Keys)
            if (peer != 1) SendTempo(peer);
    }

    // Reliable updates also run when a client first requests the world or reconnects.
    private void SendTempo(int peer) =>
        RpcId(peer,MethodName.ReceiveTempo,_game.SpeedIndex,_game.ManualPause,TempoVoteId,
            ProposedSpeed,ProposedPause,VoteSeconds,_approvals.Contains(peer),_approvals.Count,_seats.Count);

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveTempo(int index,bool pause,int vote,int proposed,bool proposedPause,int seconds,bool approved,int count,int total)
    {
        if (!IsClient || !_readyForState || !GodotObject.IsInstanceValid(_game) || _game.Finished ||
            (uint)index >= GameManager.Speeds.Length || (uint)proposed >= GameManager.Speeds.Length) return;
        if (_game.SpeedIndex != index || _game.ManualPause != pause) _game.ApplyTempo(index,pause);
        TempoVoteId = vote;
        ProposedSpeed = proposed;
        ProposedPause = proposedPause;
        _voteDeadline = Time.GetTicksMsec() + (ulong)Math.Clamp(seconds,0,20)*1000;
        ApprovedTempo = approved;
        Approvals = count;
        Voters = total;
    }
}
