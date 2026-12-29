using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace WhipCursor.Engine.Audio;

/// <summary>A decoded sound: stereo float samples, left and right in turn, at <see cref="CrackSounds.SampleRate"/>.</summary>
public sealed record Sound(float[] Samples);

/// <summary>A WAV file that has not been read yet.</summary>
public sealed record SoundSource(string Name, Func<Stream> Open);

public sealed record LoadedSounds(IReadOnlyList<Sound> Sounds, bool AreFromUser);

/// <summary>Reads crack sounds. The user's files can be anything, so a bad one is logged and skipped.</summary>
public static class CrackSounds
{
    public const int SampleRate = 44100;
    public const int Channels = 2;
    public const int MaxSeconds = 5;
    public const int MaxUserFiles = 20;
    public const long MaxFileBytes = 10 * 1024 * 1024;

    private const int MaxSamples = MaxSeconds * SampleRate * Channels;

    /// <summary>The user's sounds if at least one works, otherwise the built-in ones.</summary>
    public static LoadedSounds Load(IEnumerable<SoundSource> user, IEnumerable<SoundSource> builtIn, Action<string> log)
    {
        var userFiles = user.Take(MaxUserFiles + 1).ToList();
        if (userFiles.Count > MaxUserFiles)
        {
            userFiles.RemoveAt(MaxUserFiles);
            log($"Only the first {MaxUserFiles} sound files are used.");
        }

        var sounds = DecodeAll(userFiles, log);
        return sounds.Count > 0
            ? new LoadedSounds(sounds, AreFromUser: true)
            : new LoadedSounds(DecodeAll(builtIn, log), AreFromUser: false);
    }

    private static List<Sound> DecodeAll(IEnumerable<SoundSource> sources, Action<string> log)
    {
        var sounds = new List<Sound>();
        foreach (var source in sources)
        {
            try
            {
                using var stream = source.Open();
                sounds.Add(Decode(stream));
            }
            catch (Exception ex) // the decoder throws many kinds of exception for damaged files
            {
                log($"Skipped the sound '{source.Name}': {ex.Message}");
            }
        }
        return sounds;
    }

    private static Sound Decode(Stream stream)
    {
        if (stream.Length > MaxFileBytes)
            throw new InvalidDataException($"The file is larger than {MaxFileBytes / 1024 / 1024} MB.");

        using var reader = new WaveFileReader(stream);
        var format = reader.WaveFormat;
        if (format.Channels is not (1 or 2)) throw new InvalidDataException($"It has {format.Channels} channels; 1 or 2 work.");
        if (format.SampleRate is < 4000 or > 384000) throw new InvalidDataException($"Its sample rate is {format.SampleRate} Hz.");

        var provider = reader.ToSampleProvider();
        if (format.Channels == 1) provider = provider.ToStereo();
        if (format.SampleRate != SampleRate) provider = new WdlResamplingSampleProvider(provider, SampleRate);

        var samples = new float[MaxSamples];
        int count = 0, read;
        while (count < MaxSamples && (read = provider.Read(samples, count, MaxSamples - count)) > 0) count += read;
        if (count == 0) throw new InvalidDataException("It contains no audio.");

        Array.Resize(ref samples, count);
        // A float WAV can hold any number. Anything outside -1 to 1 would be painfully loud.
        for (int i = 0; i < count; i++) samples[i] = float.IsNaN(samples[i]) ? 0f : Math.Clamp(samples[i], -1f, 1f);
        return new Sound(samples);
    }
}
