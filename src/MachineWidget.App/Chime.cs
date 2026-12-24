using System.IO;
using System.Media;

namespace MachineWidget.App;

/// <summary>Two short rising notes, made once in memory.</summary>
internal static class Chime
{
    private const int Rate = 44100;
    private const double Gap = 0.13, Length = 0.32, Volume = 0.05, Silence = 0.0001, Fade = 0.3;

    private static readonly Lazy<SoundPlayer> Player = new(() => new SoundPlayer(Compose()));

    public static void Play() => Player.Value.Play();

    private static MemoryStream Compose()
    {
        var samples = (int)(Rate * (Gap + Length));
        var stream = new MemoryStream();
        using (var wave = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            wave.Write("RIFF"u8);
            wave.Write(36 + samples * 2);
            wave.Write("WAVEfmt "u8);
            wave.Write(16);
            wave.Write((short)1);
            wave.Write((short)1);
            wave.Write(Rate);
            wave.Write(Rate * 2);
            wave.Write((short)2);
            wave.Write((short)16);
            wave.Write("data"u8);
            wave.Write(samples * 2);
            for (var i = 0; i < samples; i++)
            {
                var time = (double)i / Rate;
                wave.Write((short)((Note(660, time) + Note(880, time - Gap)) * short.MaxValue));
            }
        }

        stream.Position = 0;
        return stream;
    }

    private static double Note(double pitch, double time) => time is < 0 or > Length
        ? 0
        : Volume * Math.Pow(Silence / Volume, Math.Min(1, time / Fade)) * Math.Sin(2 * Math.PI * pitch * time);
}
