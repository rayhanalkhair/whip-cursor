using WhipCursor.Engine.Settings;

namespace WhipCursor.Engine.Tests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("whip-settings-").FullName;
    private readonly List<string> _log = [];

    private string FilePath => Path.Combine(_dir, "settings.json");
    private string V1Copy => Path.Combine(_dir, "settings.v1.json");
    private string BadCopy => Path.Combine(_dir, "settings.bad.json");

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private SettingsStore NewStore() => new(FilePath, _log.Add);

    private WhipSettings LoadText(string json)
    {
        File.WriteAllText(FilePath, json);
        return NewStore().Load();
    }

    [Fact]
    public void NoFile_GivesDefaults()
    {
        var settings = NewStore().Load();

        Assert.True(settings.Enabled);
        Assert.Equal(WhipStyle.MouseCable, settings.Style);
        Assert.Equal(50, settings.VolumePercent);
        Assert.Equal(120, settings.LengthDip);
        Assert.Equal(5000, settings.FlickSpeedDip);
        Assert.True(settings.CrackEffect);
        Assert.False(settings.StartWithWindows);
        Assert.Equal(new Shortcut(ShortcutModifiers.Ctrl | ShortcutModifiers.Alt, 'W'), settings.Shortcut);
        Assert.Empty(_log);
    }

    [Theory]
    [InlineData("Mute", 0)]
    [InlineData("Low", 25)]
    [InlineData("Medium", 50)]
    [InlineData("High", 85)]
    public void V1Volume_IsMapped(string old, int expected) =>
        Assert.Equal(expected, LoadText($$"""{"Volume":"{{old}}"}""").VolumePercent);

    [Theory]
    [InlineData("Short", 80)]
    [InlineData("Medium", 120)]
    [InlineData("Long", 180)]
    public void V1Length_IsMapped(string old, int expected) =>
        Assert.Equal(expected, LoadText($$"""{"Length":"{{old}}"}""").LengthDip);

    [Theory]
    [InlineData("Low", 7000)]
    [InlineData("Medium", 5000)]
    [InlineData("High", 3500)]
    public void V1Sensitivity_IsMapped(string old, int expected) =>
        Assert.Equal(expected, LoadText($$"""{"Sensitivity":"{{old}}"}""").FlickSpeedDip);

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void V1Switches_AreKept(string old, bool expected)
    {
        var settings = LoadText($$"""{"Enabled":{{old}},"SparksEnabled":{{old}},"StartWithWindows":{{old}}}""");

        Assert.Equal(expected, settings.Enabled);
        Assert.Equal(expected, settings.CrackEffect);
        Assert.Equal(expected, settings.StartWithWindows);
    }

    [Fact]
    public void V1File_GetsNewSettingsAtTheirDefaults()
    {
        var settings = LoadText("""{"Volume":"High"}""");

        Assert.Equal(WhipStyle.MouseCable, settings.Style);
        Assert.Equal(Shortcut.Default, settings.Shortcut);
    }

    [Fact]
    public void FileWrittenByV010_LoadsAsAWhole()
    {
        // The exact text v0.1.0 writes.
        var old = new Core.AppSettings
        {
            Enabled = false,
            Volume = Core.VolumeLevel.High,
            Length = Core.WhipLength.Long,
            Sensitivity = Core.CrackSensitivity.Low,
            SparksEnabled = false,
            StartWithWindows = true,
        };
        new Core.SettingsStore(FilePath).Save(old);

        var settings = NewStore().Load();

        Assert.Equal(
            new WhipSettings
            {
                Enabled = false, VolumePercent = 85, LengthDip = 180, FlickSpeedDip = 7000,
                CrackEffect = false, StartWithWindows = true,
            },
            settings);
    }

    [Fact]
    public void SaveThenLoad_KeepsEveryValue()
    {
        var settings = new WhipSettings
        {
            Enabled = false, Style = WhipStyle.Bullwhip, VolumePercent = 35, LengthDip = 150, FlickSpeedDip = 6500,
            CrackEffect = false, StartWithWindows = true,
            Shortcut = new Shortcut(ShortcutModifiers.Ctrl | ShortcutModifiers.Shift, 0x78),
        };

        Assert.True(NewStore().TrySave(settings, out var error), error);

        Assert.Equal(settings, NewStore().Load());
        Assert.Contains("\"Version\": 2", File.ReadAllText(FilePath));
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void FirstSaveOverV1_KeepsACopyOfTheOldFile()
    {
        const string old = """{"Volume":"High"}""";
        File.WriteAllText(FilePath, old);
        var store = NewStore();

        Assert.True(store.TrySave(store.Load(), out _));

        Assert.Equal(old, File.ReadAllText(V1Copy));
    }

    [Fact]
    public void ExistingV1Copy_IsNeverOverwritten()
    {
        File.WriteAllText(V1Copy, "first copy");
        File.WriteAllText(FilePath, """{"Volume":"High"}""");
        var store = NewStore();

        Assert.True(store.TrySave(store.Load(), out _));

        Assert.Equal("first copy", File.ReadAllText(V1Copy));
    }

    [Fact]
    public void SavingV2_MakesNoCopies()
    {
        Assert.True(NewStore().TrySave(new WhipSettings(), out _));
        Assert.True(NewStore().TrySave(new WhipSettings { VolumePercent = 10 }, out _));

        Assert.Equal(["settings.json"], Directory.GetFiles(_dir).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ not json")]
    [InlineData("[1,2]")]
    [InlineData("null")]
    public void UnreadableText_GivesDefaultsACopyAndALogLine(string text)
    {
        Assert.Equal(new WhipSettings(), LoadText(text));

        Assert.Equal(text, File.ReadAllText(BadCopy));
        Assert.Single(_log);
    }

    [Fact]
    public void NumbersOutOfRange_AreClamped()
    {
        var high = LoadText("""{"Version":2,"VolumePercent":900,"LengthDip":1e300,"FlickSpeedDip":99999}""");
        var low = LoadText("""{"Version":2,"VolumePercent":-5,"LengthDip":1,"FlickSpeedDip":0}""");

        Assert.Equal((100, 180, 7000), (high.VolumePercent, high.LengthDip, high.FlickSpeedDip));
        Assert.Equal((0, 80, 3500), (low.VolumePercent, low.LengthDip, low.FlickSpeedDip));
    }

    [Fact]
    public void OneBadValue_DoesNotLoseTheOthers()
    {
        var settings = LoadText("""{"Version":2,"Style":"Lasso","VolumePercent":"loud","LengthDip":150,"Shortcut":7}""");

        Assert.Equal(new WhipSettings { LengthDip = 150 }, settings);
    }

    [Theory]
    [InlineData("""{"Modifiers":"Ctrl","Key":67}""")]
    [InlineData("""{"Modifiers":"Ctrl, Alt","Key":0}""")]
    [InlineData("""{"Modifiers":"Ctrl, Alt","Key":17}""")]
    [InlineData("""{"Modifiers":64,"Key":67}""")]
    public void UnusableShortcutInTheFile_FallsBackToTheDefault(string shortcut) =>
        Assert.Equal(Shortcut.Default, LoadText($$"""{"Version":2,"Shortcut":{{shortcut}}}""").Shortcut);

    [Fact]
    public void FailedWrite_ReportsAnErrorAndKeepsTheOldFile()
    {
        Assert.True(NewStore().TrySave(new WhipSettings { VolumePercent = 10 }, out _));
        using (File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.False(NewStore().TrySave(new WhipSettings { VolumePercent = 90 }, out var error));
            Assert.False(string.IsNullOrWhiteSpace(error));
        }

        Assert.Equal(10, NewStore().Load().VolumePercent);
    }

    [Fact]
    public void FileLockedOnlyAtLaunch_IsCopiedBeforeItIsReplaced()
    {
        Assert.True(NewStore().TrySave(new WhipSettings { VolumePercent = 10, Style = WhipStyle.Bullwhip }, out _));
        string original = File.ReadAllText(FilePath);
        var store = NewStore();
        using (File.Open(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.Equal(new WhipSettings(), store.Load());

        Assert.True(store.LoadFailed);
        Assert.True(store.TrySave(new WhipSettings { VolumePercent = 90 }, out _));
        Assert.Equal(original, File.ReadAllText(Path.Combine(_dir, "settings.unread.json")));
    }

    [Fact]
    public async Task FileLockedForAMoment_IsStillRead()
    {
        Assert.True(NewStore().TrySave(new WhipSettings { VolumePercent = 10 }, out _));
        var locked = File.Open(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var release = Task.Run(async () => { await Task.Delay(60); await locked.DisposeAsync(); });
        var store = NewStore();

        Assert.Equal(10, store.Load().VolumePercent);
        Assert.False(store.LoadFailed);
        await release;
    }

    [Fact]
    public void LockedFile_IsNotReplacedByDefaults()
    {
        Assert.True(NewStore().TrySave(new WhipSettings { VolumePercent = 10 }, out _));
        var store = NewStore();
        using (File.Open(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal(new WhipSettings(), store.Load());
            Assert.False(store.TrySave(new WhipSettings(), out _));
        }

        Assert.Equal(10, NewStore().Load().VolumePercent);
    }
}
