using NAudio.Wave;
using WhipCursor.Engine.Audio;

namespace WhipCursor.Engine.Tests.Audio;

public class CrackSoundsTests
{
    private readonly List<string> _log = [];

    private static byte[] Wav(WaveFormat format, double seconds, float level = 0.5f)
    {
        var memory = new MemoryStream();
        using (var writer = new WaveFileWriter(memory, format))
        {
            int samples = (int)(seconds * format.SampleRate) * format.Channels;
            for (int i = 0; i < samples; i++)
            {
                if (format.BitsPerSample == 8) writer.WriteByte((byte)(128 + level * 127)); // NAudio cannot write 8-bit samples
                else writer.WriteSample(level);
            }
        }
        return memory.ToArray();
    }

    private static SoundSource Source(string name, byte[] data) => new(name, () => new MemoryStream(data));

    private static SoundSource Good(string name, double seconds = 0.1) => Source(name, Wav(new WaveFormat(44100, 16, 2), seconds));

    private Sound Decode(byte[] data)
    {
        var sounds = CrackSounds.Load([Source("test", data)], [], _log.Add);
        Assert.Empty(_log);
        return Assert.Single(sounds.Sounds);
    }

    [Theory]
    [InlineData(44100, 16, 2)]
    [InlineData(44100, 16, 1)]
    [InlineData(48000, 16, 2)]
    [InlineData(48000, 24, 1)]
    [InlineData(22050, 8, 1)]
    public void EveryCommonFormat_BecomesStereoAt44100(int rate, int bits, int channels)
    {
        var sound = Decode(Wav(new WaveFormat(rate, bits, channels), 0.5));

        Assert.Equal(0.5, sound.Samples.Length / 2 / 44100.0, 0.01);
        int middle = sound.Samples.Length / 4 * 2;
        Assert.Equal(0.5f, sound.Samples[middle], 0.02);
        Assert.Equal(0.5f, sound.Samples[middle + 1], 0.02);
    }

    [Fact]
    public void FloatWav_IsRead() =>
        Assert.Equal(0.5f, Decode(Wav(WaveFormat.CreateIeeeFloatWaveFormat(44100, 2), 0.1)).Samples[100], 0.001);

    [Fact]
    public void LongSound_IsCutAtFiveSeconds() =>
        Assert.Equal(5 * 44100 * 2, Decode(Wav(new WaveFormat(44100, 16, 2), 7)).Samples.Length);

    [Fact]
    public void WildSampleValues_AreMadeSafe()
    {
        var format = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);

        Assert.All(Decode(Wav(format, 0.01, 1000f)).Samples, s => Assert.Equal(1f, s));
        Assert.All(Decode(Wav(format, 0.01, float.NaN)).Samples, s => Assert.Equal(0f, s));
    }

    [Theory]
    [InlineData("empty file")]
    [InlineData("no audio")]
    [InlineData("not a WAV")]
    [InlineData("cut off header")]
    [InlineData("six channels")]
    [InlineData("impossible rate")]
    [InlineData("too large")]
    public void UnusableFile_IsSkippedWithALogLine(string kind)
    {
        byte[] data = kind switch
        {
            "empty file" => [],
            "no audio" => Wav(new WaveFormat(44100, 16, 2), 0),
            "not a WAV" => "this is text, not sound"u8.ToArray(),
            "cut off header" => Wav(new WaveFormat(44100, 16, 2), 0.1)[..30],
            "six channels" => Wav(new WaveFormat(44100, 16, 6), 0.1),
            "impossible rate" => Wav(new WaveFormat(1, 16, 2), 3),
            _ => new byte[CrackSounds.MaxFileBytes + 1],
        };

        var loaded = CrackSounds.Load([Source(kind, data), Good("good")], [], _log.Add);

        Assert.Single(loaded.Sounds);
        Assert.Contains(kind, Assert.Single(_log));
        if (kind == "too large") Assert.Contains("larger than 10 MB", _log[0]);
    }

    [Fact]
    public void FileThatCannotBeOpened_IsSkipped()
    {
        var locked = new SoundSource("locked", () => throw new IOException("in use"));

        Assert.Single(CrackSounds.Load([locked, Good("good")], [], _log.Add).Sounds);
        Assert.Contains("in use", Assert.Single(_log));
    }

    [Fact]
    public void UserSounds_WinOverBuiltInOnes()
    {
        var loaded = CrackSounds.Load([Good("mine", 0.2)], [Good("built-in"), Good("built-in 2")], _log.Add);

        Assert.True(loaded.AreFromUser);
        Assert.Equal(0.2, Assert.Single(loaded.Sounds).Samples.Length / 2 / 44100.0, 0.01);
    }

    [Fact]
    public void NoUsableUserSound_FallsBackToBuiltIn()
    {
        var loaded = CrackSounds.Load([Source("broken", [1, 2, 3])], [Good("built-in"), Good("built-in 2")], _log.Add);

        Assert.False(loaded.AreFromUser);
        Assert.Equal(2, loaded.Sounds.Count);
    }

    [Fact]
    public void OnlyTheFirstTwentyUserFiles_AreUsed()
    {
        int opened = 0;
        var many = Enumerable.Range(0, 30).Select(i => new SoundSource($"s{i}", () =>
        {
            opened++;
            return new MemoryStream(Wav(new WaveFormat(44100, 16, 2), 0.01));
        }));

        Assert.Equal(20, CrackSounds.Load(many, [], _log.Add).Sounds.Count);
        Assert.Equal(20, opened);
        Assert.Single(_log);
    }
}
