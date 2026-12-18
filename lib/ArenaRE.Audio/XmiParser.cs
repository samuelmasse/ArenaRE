namespace ArenaRE;

/// <summary>Parser for Miles Sound System Extended MIDI (.XMI) IFF containers.</summary>
public static class XmiParser
{
    /// <summary>Attempts to parse the first playable EVNT track inside an .XMI file.</summary>
    public static bool TryParse(ReadOnlySpan<byte> data, [NotNullWhen(true)] out XmiSequence? sequence)
    {
        sequence = null;

        if (!TryFindEvntChunk(data, out var evntData))
            return false;

        var list = DecodeEvntStream(evntData, out var maxTick);

        if (list.Count == 0)
            return false;

        SortEventsChronologically(list);
        sequence = new(list, Math.Max(120, maxTick));
        return true;
    }

    private static void SortEventsChronologically(List<XmiMidiEvent> list)
    {
        var indexed = new List<(XmiMidiEvent Event, int Order)>(list.Count);

        for (var i = 0; i < list.Count; i++)
            indexed.Add((list[i], i));

        indexed.Sort(static (a, b) =>
        {
            var tickCmp = a.Event.Tick.CompareTo(b.Event.Tick);

            if (tickCmp != 0)
                return tickCmp;

            var prioCmp = EventPriority(a.Event).CompareTo(EventPriority(b.Event));
            return prioCmp != 0 ? prioCmp : a.Order.CompareTo(b.Order);
        });

        for (var i = 0; i < indexed.Count; i++)
            list[i] = indexed[i].Event;
    }

    private static int EventPriority(XmiMidiEvent ev)
    {
        var cmd = ev.Status & 0xF0;

        if (cmd == 0x80 || (cmd == 0x90 && ev.Data2 == 0))
            return 0;

        return cmd == 0x90 ? 2 : 1;
    }

    private static bool TryFindEvntChunk(ReadOnlySpan<byte> data, out ReadOnlySpan<byte> evnt)
    {
        evnt = default;

        for (var i = 0; i + 8 <= data.Length; i++)
        {
            if (data[i] != (byte)'E' || data[i + 1] != (byte)'V' || data[i + 2] != (byte)'N' || data[i + 3] != (byte)'T')
                continue;

            var len = BinaryPrimitives.ReadInt32BigEndian(data.Slice(i + 4, 4));

            if (len > 0 && i + 8 + len <= data.Length)
            {
                evnt = data.Slice(i + 8, len);
                return true;
            }
        }

        return false;
    }

    private static List<XmiMidiEvent> DecodeEvntStream(ReadOnlySpan<byte> evnt, out int maxTick)
    {
        var events = new List<XmiMidiEvent>(256);
        var cursor = 0;
        var tick = 0;
        maxTick = 0;

        while (cursor < evnt.Length)
        {
            var b = evnt[cursor];

            if (b < 0x80)
            {
                tick += b;
                cursor++;

                if (tick > maxTick)
                    maxTick = tick;

                continue;
            }

            cursor++;

            if (!DecodeMidiMessage(evnt, b, tick, ref cursor, ref maxTick, events))
                break;
        }

        return events;
    }

    private static bool DecodeMidiMessage(
        ReadOnlySpan<byte> evnt,
        byte status,
        int tick,
        ref int cursor,
        ref int maxTick,
        List<XmiMidiEvent> events)
    {
        if (status == 0xFF)
        {
            if (cursor >= evnt.Length)
                return false;

            var metaType = evnt[cursor++];
            var metaLen = ReadVlq(evnt, ref cursor);
            cursor = Math.Min(evnt.Length, cursor + metaLen);
            return metaType != 0x2F;
        }

        if (status is 0xF0 or 0xF7)
        {
            cursor = Math.Min(evnt.Length, cursor + ReadVlq(evnt, ref cursor));
            return true;
        }

        var cmd = status & 0xF0;

        if (cmd is 0xC0 or 0xD0)
        {
            if (cursor < evnt.Length)
                events.Add(new(tick, status, evnt[cursor++], 0));

            return true;
        }

        if (cursor + 2 > evnt.Length)
            return false;

        var d1 = evnt[cursor++];
        var d2 = evnt[cursor++];
        events.Add(new(tick, status, d1, d2));

        if (cmd == 0x90)
        {
            var dur = ReadVlq(evnt, ref cursor);

            if (d2 > 0)
            {
                var offTick = tick + Math.Max(1, dur);
                events.Add(new(offTick, (byte)(0x80 | (status & 0x0F)), d1, 0));

                if (offTick > maxTick)
                    maxTick = offTick;
            }
        }

        return true;
    }

    private static int ReadVlq(ReadOnlySpan<byte> data, ref int cursor)
    {
        var value = 0;

        for (var i = 0; i < 4 && cursor < data.Length; i++)
        {
            var b = data[cursor++];
            value = (value << 7) | (b & 0x7F);

            if ((b & 0x80) == 0)
                break;
        }

        return value;
    }
}
