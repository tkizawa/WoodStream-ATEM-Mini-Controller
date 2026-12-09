using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace ATEMController;

internal sealed class AppSettings
{
    public required string IpAddress { get; set; }
    public required bool SimulationMode { get; set; }
    public required double Left { get; set; }
    public required double Top { get; set; }
    public required double Width { get; set; }
    public required double Height { get; set; }
    public required bool Maximized { get; set; }
}

internal static class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static string PathName => Path.Combine(
        Environment.GetEnvironmentVariable("LOCALAPPDATA")
            ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WoodStream ATEM Mini Controller", "settings.json");

    public static AppSettings? Load()
    {
        var path = PathName;
        string json;
        try
        {
            json = File.ReadAllText(path, new UTF8Encoding(false, true));
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }

        var settings = JsonSerializer.Deserialize<AppSettings>(json, Options)
            ?? throw new JsonException("Settings are empty.");
        if (settings.IpAddress is null || !double.IsFinite(settings.Left) || !double.IsFinite(settings.Top)
            || !double.IsFinite(settings.Width) || !double.IsFinite(settings.Height)
            || settings.Width < 800 || settings.Height < 620 || settings.Width > 10000 || settings.Height > 10000)
        {
            throw new JsonException("Settings contain invalid values.");
        }
        return settings;
    }

    public static void Save(AppSettings settings)
    {
        var path = PathName;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, Options), new UTF8Encoding(false));
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }
}
