using System.Text;

namespace MSM.TRAY.Concrete;

internal enum AlertSound
{
    Conflict,
    Task,
    Message,
    Activity,
    MemberLeft,
    /// <summary>The app itself: the connection and the sign-in.</summary>
    Status
}

/// <summary>The alert sounds of the website, for Windows. Keep the notes equal to SOUNDS in MSM.WEB/src/lib/sound.ts.</summary>
internal static class AlertSounds
{
    private const int SampleRate = 44100;
    private const double FadeInSeconds = 0.015;

    private sealed record Design(Func<double, double> Wave, double Gain, (double Start, double Frequency, double Length)[] Notes);

    // Louder than on the website, where the browser plays next to other sounds of the page.
    private static Design Get(AlertSound sound) => sound switch
    {
        AlertSound.Conflict => new(Square, 0.12, [(0, 622, 0.12), (0.13, 440, 0.12), (0.26, 622, 0.12), (0.39, 440, 0.2)]),
        AlertSound.Task => new(Triangle, 0.3, [(0, 392, 0.09), (0.13, 392, 0.09), (0.26, 587, 0.4)]),
        AlertSound.Message => new(Math.Sin, 0.2, [(0, 1319, 0.06), (0.1, 1319, 0.08)]),
        AlertSound.Activity => new(Triangle, 0.27, [(0, 294, 0.45)]),
        AlertSound.MemberLeft => new(Math.Sin, 0.2, [(0, 784, 0.14), (0.11, 659, 0.14), (0.22, 523, 0.4)]),
        AlertSound.Status => new(Math.Sin, 0.2, [(0, 659, 0.3), (0.26, 494, 0.12)]), // Only in Windows; the website has no such alert.
        _ => throw new ArgumentOutOfRangeException(nameof(sound))
    };

    /// <summary>A 16-bit mono WAV file.</summary>
    public static byte[] CreateWav(AlertSound sound)
    {
        var (wave, gain, notes) = Get(sound);
        var samples = new double[(int)(notes.Max(n => n.Start + n.Length) * SampleRate)];
        foreach (var (start, frequency, length) in notes)
        {
            var first = (int)(start * SampleRate);
            for (var i = first; i < Math.Min(samples.Length, first + (int)(length * SampleRate)); i++)
            {
                var time = (double)(i - first) / SampleRate;
                // Fades in and out like the website, so notes do not click.
                var volume = time < FadeInSeconds
                    ? time / FadeInSeconds
                    : Math.Pow(0.001, (time - FadeInSeconds) / (length - FadeInSeconds));
                samples[i] += wave(2 * Math.PI * frequency * time) * volume * gain;
            }
        }

        var dataSize = samples.Length * sizeof(short);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII);
        writer.Write("RIFF"u8);
        writer.Write(36 + dataSize);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1); // PCM
        writer.Write((short)1); // Mono
        writer.Write(SampleRate);
        writer.Write(SampleRate * sizeof(short));
        writer.Write((short)sizeof(short));
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(dataSize);
        foreach (var sample in samples)
            writer.Write((short)(sample * short.MaxValue));
        writer.Flush();
        return stream.ToArray();
    }

    private static double Square(double phase) => Math.Sign(Math.Sin(phase));

    private static double Triangle(double phase) => 2 / Math.PI * Math.Asin(Math.Sin(phase));
}
