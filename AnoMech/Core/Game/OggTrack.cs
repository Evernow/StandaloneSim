using System;
using System.IO;
using NVorbis;
using NVorbis.Contracts;
using NVorbis.Ogg;
using IPacketProvider = NVorbis.Contracts.IPacketProvider;

namespace AnoMech.Core.Game;

// An Ogg Vorbis track that can be read from any frame, which NVorbis 0.10.5's own VorbisReader can't:
// just past some pages its seek picks a packet that ends before the frame asked for, and the next Read
// never returns. In a few places, mostly a track's last page, the seek throws instead.
internal sealed class OggTrack
{
    private const float StepBackSeconds = 0.1f;

    private readonly StreamDecoder decoder;
    private readonly Packets packets;
    private readonly float[] skipped;

    public OggTrack(Stream ogg)
    {
        Packets? first = null;
        var container = new ContainerReader(ogg, true) { NewStreamCallback = stream => { first ??= new Packets(stream); return true; } };
        if (!container.TryInit() || first == null) throw new InvalidDataException("no Ogg stream in it");
        packets = first;
        decoder = new StreamDecoder(packets);
        TotalFrames = decoder.TotalSamples; // finds every page, which a seek needs
        skipped = new float[(int)(StepBackSeconds * SampleRate) * Channels];
    }

    public int Channels => decoder.Channels;
    public int SampleRate => decoder.SampleRate;
    public long TotalFrames { get; }
    public long Position => decoder.SamplePosition;
    public string? Tag(string name) => decoder.Tags.GetTagSingle(name, false);

    public int Read(float[] buffer, int offset, int count) => decoder.Read(buffer, offset, count);

    public void Seek(long frame)
    {
        var from = frame;
        while (!Lands(from)) from = Math.Max(0L, from - skipped.Length / Channels);
        while (from < frame)
        {
            var got = Read(skipped, 0, (int)Math.Min(skipped.Length, (frame - from) * Channels));
            if (got == 0) return;
            from += got / Channels;
        }
    }

    private bool Lands(long frame)
    {
        try { decoder.SeekTo(frame); }
        catch (Exception) when (frame > 0) { return false; }
        return !packets.FellShort;
    }

    private sealed class Packets(IPacketProvider stream) : IPacketProvider
    {
        public bool FellShort { get; private set; }

        public bool CanSeek => stream.CanSeek;
        public int StreamSerial => stream.StreamSerial;
        public IPacket GetNextPacket() => stream.GetNextPacket();
        public IPacket PeekNextPacket() => stream.PeekNextPacket();
        public long GetGranuleCount() => stream.GetGranuleCount();

        // The decoder reads the pre-roll, then drops what the next packet has before the frame.
        public long SeekTo(long frame, int preRoll, GetPacketGranuleCount framesIn)
        {
            var start = stream.SeekTo(frame, preRoll, framesIn);
            if (frame == 0)
            {
                FellShort = false;
                return start;
            }
            for (var i = 0; i < preRoll; i++) stream.GetNextPacket();
            FellShort = stream.PeekNextPacket() is not { } packet || frame - start > framesIn(packet);
            return stream.SeekTo(frame, preRoll, framesIn);
        }
    }
}
