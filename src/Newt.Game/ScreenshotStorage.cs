namespace Newt.Game;

/// <summary>Saves game captures beside the executable, with a writable app-data fallback.</summary>
internal static class ScreenshotStorage
{
    internal static string SavePng(Action<Stream> encode, int width, int height,
        string? gameDirectory = null, string? appDataDirectory = null)
    {
        gameDirectory ??= AppContext.BaseDirectory;
        appDataDirectory ??= Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var directories = new List<string> { Path.Combine(gameDirectory, "Screenshots") };
        if (!string.IsNullOrWhiteSpace(appDataDirectory))
            directories.Add(Path.Combine(appDataDirectory, "Newt", "Screenshots"));
        var name = $"Newt-{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}-{width}x{height}-{Guid.NewGuid():N}.png";
        Exception? lastError = null;
        foreach (var directory in directories)
        {
            string? path = null;
            var created = false;
            var completed = false;
            try
            {
                Directory.CreateDirectory(directory);
                path = Path.Combine(directory, name);
                using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                {
                    created = true;
                    encode(stream);
                }
                completed = true;
                return path;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                lastError = error;
            }
            finally
            {
                // Only remove files created by this capture, never an existing file.
                if (created && !completed)
                {
                    try { File.Delete(path!); }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
                }
            }
        }
        throw new IOException("Cannot save screenshot: game and app-data folders are not writable.", lastError);
    }
}
