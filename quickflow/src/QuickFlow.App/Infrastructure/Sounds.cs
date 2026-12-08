using System.IO;
using System.Media;

namespace QuickFlow.App.Infrastructure;

/// <summary>A short, soft three-tone chime generated in memory (no sound files shipped).</summary>
public static class Sounds
{
    private static byte[]? _alarm;

    public static void PlayAlarm()
    {
        try
        {
            _alarm ??= BuildChime();
            using var ms = new MemoryStream(_alarm);
            using var p = new SoundPlayer(ms);
            p.Play();
        }
        catch
        {
            SystemSounds.Exclamation.Play();
        }
    }

    private static byte[] BuildChime()
    {
        const int rate = 44100;
        double[] tones = [880, 1108.73, 1318.51, 0, 880, 1108.73, 1318.51];
        const double toneSec = 0.16;
        var samples = new List<short>();
        foreach (var f in tones)
        {
            var n = (int)(rate * toneSec);
            for (var i = 0; i < n; i++)
            {
                var env = Math.Min(1, i / (rate * 0.01)) * Math.Exp(-3.0 * i / n);
                samples.Add(f == 0 ? (short)0 : (short)(Math.Sin(2 * Math.PI * f * i / rate) * env * 9000));
            }
        }
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        var dataLen = samples.Count * 2;
        w.Write("RIFF"u8.ToArray()); w.Write(36 + dataLen); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(dataLen);
        foreach (var s in samples) w.Write(s);
        return ms.ToArray();
    }
}
