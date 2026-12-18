namespace ArenaRE;

/// <summary>Stateful Autodesk .FLC frame decoder matching classic Arena FLIC playback.</summary>
public class FlcDecoder(FlcMovie movie)
{
    private const ushort ChunkPalette8Bit = 4;
    private const ushort ChunkSs2 = 7;
    private const ushort ChunkPalette6Bit = 11;
    private const ushort ChunkLc = 12;
    private const ushort ChunkBlack = 13;
    private const ushort ChunkBrun = 15;
    private const ushort ChunkCopy = 16;
    private const ushort ChunkThumbnail = 18;

    private readonly byte[] frameBuffer = new byte[movie.Size.X * movie.Size.Y];
    private readonly byte[] paletteRgb6 = new byte[ArenaPalette.RawByteCount];
    private int currentFrame = -1;
    private bool paletteDirty;
    private int lastFrameSubChunkCount;

    /// <summary>Gets the underlying movie metadata.</summary>
    public FlcMovie Movie => movie;
    /// <summary>Gets the decoded 8-bit indexed pixel buffer for the current frame.</summary>
    public ReadOnlySpan<byte> FrameBuffer => frameBuffer;
    /// <summary>Gets the current 768-byte 6-bit VGA DAC palette.</summary>
    public ReadOnlySpan<byte> PaletteRgb6 => paletteRgb6;
    /// <summary>Gets the index of the most recently decoded frame, or -1 before frame 0.</summary>
    public int CurrentFrame => currentFrame;
    /// <summary>Gets whether the most recently decoded frame updated the palette.</summary>
    public bool PaletteDirty => paletteDirty;
    /// <summary>Gets the sub-chunk count of the most recently decoded frame.</summary>
    public int LastFrameSubChunkCount => lastFrameSubChunkCount;

    /// <summary>Resets playback before frame 0 and clears the frame buffer.</summary>
    public void Reset()
    {
        currentFrame = -1;
        paletteDirty = false;
        lastFrameSubChunkCount = 0;
        frameBuffer.AsSpan().Clear();
    }

    /// <summary>Advances and decodes the next playable frame, excluding any trailing ring frame.</summary>
    public bool DecodeNextFrame() => DecodeNextFrame(false);

    /// <summary>Advances and decodes the next frame, optionally including the trailing loop ring frame.</summary>
    public bool DecodeNextFrame(bool includeRingFrame)
    {
        var next = currentFrame + 1;
        var limit = includeRingFrame ? movie.Frames.Count : Math.Min(movie.FrameCount, movie.Frames.Count);

        if (next >= limit)
            return false;

        DecodeFrameAt(next);
        currentFrame = next;
        return true;
    }

    /// <summary>Decodes frame <paramref name="frameIndex"/> directly onto the current frame buffer.</summary>
    public void DecodeFrameAt(int frameIndex)
    {
        paletteDirty = false;
        var rec = movie.Frames[frameIndex];
        lastFrameSubChunkCount = rec.SubChunkCount;
        var chunkBytes = movie.GetFrameChunkBytes(frameIndex);
        var cursor = 0;

        for (var i = 0; i < rec.SubChunkCount && cursor + 6 <= chunkBytes.Length; i++)
        {
            var subLen = (int)BinaryPrimitives.ReadUInt32LittleEndian(chunkBytes.Slice(cursor, 4));
            var subType = BinaryPrimitives.ReadUInt16LittleEndian(chunkBytes.Slice(cursor + 4, 2));

            if (subLen < 6 || cursor + subLen > chunkBytes.Length)
                throw new InvalidDataException($"Corrupt FLC sub-chunk length {subLen} at frame {frameIndex}.");

            var payload = chunkBytes.Slice(cursor + 6, subLen - 6);
            DecodeSubChunk(subType, payload);
            cursor += subLen;
        }
    }

    private void DecodeSubChunk(ushort subType, ReadOnlySpan<byte> payload)
    {
        switch (subType)
        {
            case ChunkPalette8Bit:
                DecodePalette(payload, true);
                break;

            case ChunkPalette6Bit:
                DecodePalette(payload, false);
                break;

            case ChunkSs2:
                FlcSs2Decoder.Decode(payload, frameBuffer, movie.Size.X);
                break;

            case ChunkLc:
                DecodeLc(payload);
                break;

            case ChunkBlack:
                frameBuffer.AsSpan().Clear();
                break;

            case ChunkBrun:
                DecodeBrun(payload);
                break;

            case ChunkCopy:
                payload[..Math.Min(payload.Length, frameBuffer.Length)].CopyTo(frameBuffer);
                break;

            case ChunkThumbnail:
                break;

            default:
                throw new InvalidDataException($"Unsupported FLC sub-chunk type {subType}.");
        }
    }

    private void DecodePalette(ReadOnlySpan<byte> payload, bool shift8To6)
    {
        if (payload.Length < 2)
            return;

        paletteDirty = true;
        var packetCount = BinaryPrimitives.ReadUInt16LittleEndian(payload[..2]);
        var src = 2;
        var colorIndex = 0;

        for (var pkt = 0; pkt < packetCount && src + 2 <= payload.Length; pkt++)
        {
            colorIndex += payload[src++];
            int count = payload[src++];

            if (count == 0)
                count = 256;

            for (var c = 0; c < count && src + 3 <= payload.Length; c++)
            {
                var r = payload[src++];
                var g = payload[src++];
                var b = payload[src++];

                if (colorIndex < ArenaPalette.ColorCount)
                {
                    var dst = colorIndex * 3;
                    paletteRgb6[dst] = shift8To6 ? (byte)(r >> 2) : (byte)(r & 0x3F);
                    paletteRgb6[dst + 1] = shift8To6 ? (byte)(g >> 2) : (byte)(g & 0x3F);
                    paletteRgb6[dst + 2] = shift8To6 ? (byte)(b >> 2) : (byte)(b & 0x3F);
                }

                colorIndex++;
            }
        }
    }

    private void DecodeBrun(ReadOnlySpan<byte> payload)
    {
        var width = movie.Size.X;
        var height = movie.Size.Y;
        var src = 0;

        for (var row = 0; row < height && src < payload.Length; row++)
        {
            src++;
            var rowBase = row * width;
            var col = 0;

            while (col < width && src < payload.Length)
            {
                var pkt = (sbyte)payload[src++];

                if (pkt >= 0)
                {
                    if (src >= payload.Length)
                        break;

                    var pixel = payload[src++];
                    var len = Math.Min(pkt, width - col);
                    frameBuffer.AsSpan(rowBase + col, len).Fill(pixel);
                    col += len;
                }
                else
                {
                    var count = -pkt;
                    var avail = Math.Min(count, Math.Min(payload.Length - src, width - col));
                    payload.Slice(src, avail).CopyTo(frameBuffer.AsSpan(rowBase + col, avail));
                    src += count;
                    col += avail;
                }
            }
        }
    }

    private void DecodeLc(ReadOnlySpan<byte> payload)
    {
        if (payload.Length < 4)
            return;

        var width = movie.Size.X;
        var skipLines = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(0, 2));
        var lineCount = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(2, 2));
        var src = 4;

        for (var line = 0; line < lineCount && src < payload.Length; line++)
        {
            var rowBase = (skipLines + line) * width;
            int packets = payload[src++];
            var col = 0;

            for (var p = 0; p < packets && src + 2 <= payload.Length; p++)
            {
                col += payload[src++];
                var count = (sbyte)payload[src++];
                var remainDst = Math.Max(0, frameBuffer.Length - (rowBase + col));

                if (count < 0)
                {
                    if (src >= payload.Length)
                        break;

                    var runLen = -count;
                    var pixel = payload[src++];
                    var clamped = Math.Min(runLen, remainDst);

                    if (clamped > 0)
                        frameBuffer.AsSpan(rowBase + col, clamped).Fill(pixel);

                    col += runLen;
                }
                else
                {
                    var avail = Math.Min(count, Math.Min(payload.Length - src, remainDst));

                    if (avail > 0)
                        payload.Slice(src, avail).CopyTo(frameBuffer.AsSpan(rowBase + col, avail));

                    src += count;
                    col += count;
                }
            }
        }
    }
}
