using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class ScreenshotStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "NewtScreenshotTests-" + Guid.NewGuid().ToString("N"));
    private string Game => Path.Combine(_root, "game");
    private string AppData => Path.Combine(_root, "app-data");

    [Fact]
    public void SavesBesideGameAndUsesUniqueNames()
    {
        var first = ScreenshotStorage.SavePng(s => s.WriteByte(42), 3840, 1240, Game, AppData);
        var second = ScreenshotStorage.SavePng(s => s.WriteByte(43), 3840, 1240, Game, AppData);
        Assert.Equal(Path.Combine(Game, "Screenshots"), Path.GetDirectoryName(first));
        Assert.NotEqual(first, second);
        Assert.Equal(new byte[] { 42 }, File.ReadAllBytes(first));
        Assert.False(Directory.Exists(AppData));
    }

    [Fact]
    public void UnwritableGameLocationFallsBackToGameOwnedAppData()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Game, "blocked");
        var path = ScreenshotStorage.SavePng(s => s.WriteByte(42), 1280, 720, Game, AppData);
        Assert.Equal(Path.Combine(AppData, "Newt", "Screenshots"), Path.GetDirectoryName(path));
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void PartialWriteIsCleanedUpBeforeFallback()
    {
        var attempts = 0;
        var path = ScreenshotStorage.SavePng(s =>
        {
            s.WriteByte(42);
            if (++attempts == 1) throw new IOException("Disk full");
        }, 1280, 720, Game, AppData);
        Assert.Empty(Directory.GetFiles(Path.Combine(Game, "Screenshots")));
        Assert.True(File.Exists(path));
        Assert.Equal(2, attempts);
    }

    [Fact]
    public void BothLocationsFailWithUsefulError()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Game, "blocked");
        File.WriteAllText(AppData, "blocked");
        var error = Assert.Throws<IOException>(() => ScreenshotStorage.SavePng(s => s.WriteByte(42), 1280, 720, Game, AppData));
        Assert.Contains("not writable", error.Message);
    }

    [Fact]
    public void EncoderFailureCleansPartialFileAndPropagatesToCaptureErrorHandler()
    {
        Assert.Throws<InvalidOperationException>(() => ScreenshotStorage.SavePng(_ => throw new InvalidOperationException("Encoder failed"), 1280, 720, Game, AppData));
        Assert.Empty(Directory.GetFiles(Path.Combine(Game, "Screenshots")));
        Assert.False(Directory.Exists(AppData));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
