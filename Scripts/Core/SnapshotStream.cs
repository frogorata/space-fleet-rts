using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace SpaceFleet;

// Each datagram carries one data part or one XOR repair part. No retransmission
// queue: if a frame is incomplete, a newer complete frame supersedes it.
internal sealed class SnapshotStream
{
    private const int Part = 1024, Group = 4, Header = 16, MaxBytes = 2 * 1024 * 1024;
    private const int Magic = 0x32534653;

    public static IEnumerable<byte[]> Encode(int sequence,byte[] source)
    {
        int count = (source.Length + Part - 1) / Part;
        byte[] Packet(int index,int length)
        {
            var bytes = new byte[Header + length];
            BinaryPrimitives.WriteInt32LittleEndian(bytes,Magic);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4),sequence);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8),source.Length);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12),index);
            return bytes;
        }
        for (int first = 0; first < count; first += Group)
        {
            int end = Math.Min(count,first + Group);
            var parity = end-first > 1 ? Packet(count + first/Group,Part) : null;
            for (int i = first; i < end; i++)
            {
                int length = Math.Min(Part,source.Length - i*Part);
                var packet = Packet(i,length);
                Buffer.BlockCopy(source,i*Part,packet,Header,length);
                if (parity != null)
                    for (int j = Header; j < packet.Length; j++) parity[j] ^= packet[j];
                yield return packet;
            }
            if (parity != null) yield return parity;
        }
    }

    private sealed class Frame(int length,int count)
    {
        public readonly byte[] Data = new byte[length];
        private readonly bool[] _received = new bool[count];
        private readonly byte[]?[] _repair = new byte[(count+Group-1)/Group][];
        private int _ready;

        public bool Add(int index,byte[] packet,out bool repaired)
        {
            repaired = false;
            int group = index < count ? index/Group : index-count;
            if (index >= count)
            {
                if (_repair[group] != null) return false;
                _repair[group] = packet;
            }
            else
            {
                if (_received[index]) return false;
                Buffer.BlockCopy(packet,Header,Data,index*Part,packet.Length-Header);
                _received[index] = true;
                _ready++;
            }
            if (_repair[group] is { } parity)
            {
                int start = group*Group, end = Math.Min(count,start+Group), missing = -1;
                for (int i = start; i < end; i++)
                    if (!_received[i])
                    {
                        if (missing >= 0) return false;
                        missing = i;
                    }
                if (missing >= 0)
                {
                    int offset = missing*Part, size = Math.Min(Part,length-offset);
                    Buffer.BlockCopy(parity,Header,Data,offset,size);
                    for (int i = start; i < end; i++)
                        if (i != missing)
                            for (int j = 0; j < size && i*Part+j < length; j++)
                                Data[offset+j] ^= Data[i*Part+j];
                    _received[missing] = repaired = true;
                    _ready++;
                }
            }
            return _ready == count;
        }
    }

    private readonly Dictionary<int,Frame> _pending = new();
    private int _last, _highest;
    public int Repairs { get; private set; }
    public int Skipped { get; private set; }

    public bool Receive(ref byte[] packet)
    {
        if (packet.Length < 4) return false;
        if (BinaryPrimitives.ReadInt32LittleEndian(packet) != Magic)
            return _highest == 0; // Original host or first update before negotiation.
        if (packet.Length <= Header) return false;
        int sequence = BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(4));
        int length = BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(8));
        int index = BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(12));
        if (length is <= 0 or > MaxBytes || sequence <= _last || sequence <= _highest-8) return false;
        int count = (length+Part-1)/Part;
        if (index < 0 || index >= count+(count+Group-1)/Group ||
            packet.Length != Header + (index < count ? Math.Min(Part,length-index*Part) : Part)) return false;
        if (sequence > _highest)
        {
            _highest = sequence;
            foreach (int id in _pending.Keys)
                if (id <= _highest-8) _pending.Remove(id);
        }
        if (!_pending.TryGetValue(sequence,out var frame))
            _pending.Add(sequence,frame = new Frame(length,count));
        if (frame.Data.Length != length) return false;
        bool complete = frame.Add(index,packet,out bool repaired);
        if (repaired) Repairs++;
        if (!complete) return false;
        if (_last != 0) Skipped += sequence - _last - 1;
        _last = sequence;
        foreach (int id in _pending.Keys)
            if (id <= sequence) _pending.Remove(id);
        packet = frame.Data;
        return true;
    }
}
