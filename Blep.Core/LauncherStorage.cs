using Serilog;
using System.Diagnostics;
using System.Text.Json;

namespace Blep.Core;

public static class LauncherStorage
{
    public static string ConfigDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BlepLaucher"
    );
    public static string ConfigFile => Path.Combine(ConfigDirectory, "BlepSettings.json");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    public static LauncherData CreateDefault(bool shouldSave = true)
    {
        LauncherData data = new();
        data.Normalize();
        if (shouldSave)
            Save(data);
        return data;
    }
    public static LauncherData Load()
    {
        Log.Debug("Config is loading");
        Directory.CreateDirectory(ConfigDirectory);
        if (!File.Exists(ConfigFile))
        {
            Log.Warning($"Конфиг по пути {ConfigFile} не найден");
            return CreateDefault(true);
        }
        try
        {
            string json = File.ReadAllText(ConfigFile);
            LauncherData data = JsonSerializer.Deserialize<LauncherData>(json, JsonOptions) ?? new LauncherData();
            data.Normalize();
            Log.Debug("Config succesfully loaded");
            return data;
        }
        catch (JsonException e)
        {
            Log.Warning($"Ошибка в чтении json по пути {ConfigFile}: {e}");
            return CreateDefault();
        }
    }
    public static LauncherData Save(LauncherData data)
    {
        data.Normalize();
        Directory.CreateDirectory(ConfigDirectory);

        string json = JsonSerializer.Serialize(data, JsonOptions);
        File.WriteAllText(ConfigFile, json);

        Log.Debug("Config succesfully saved");
        return data;
    }
}

public class LauncherSettings
{
    public bool CloseLauncherAfterGameStart { get; set; } = false;
    public bool LauncherDebugMode { get; set; } = false;
    public bool BiggerFont { get; set; } = false;
}

public class Profile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "New Profile";
    public string? GameDirectory { get; set; }
    public bool GameDebugMode { get; set; } = false;
    public string PlayerName { get; set; } = "player";
    public string PlayerUID { get; set; } = GenPlayerUid();

    public static string GenPlayerUid() => Guid.NewGuid().ToString("N")[..16];
}

public class LauncherData
{
    public LauncherSettings AppSettings { get; set; } = new();
    public List<Profile> Profiles { get; set; } = new();

    public Guid? SelectedProfileId { get; set; }
    public Profile? SelectedProfile => Profiles.FirstOrDefault(profile => profile.Id == SelectedProfileId);

    public void Normalize()
    {
        AppSettings ??= new LauncherSettings();
        Profiles ??= new List<Profile>();

        var usedId = new HashSet<Guid>();

        foreach (var profile in Profiles)
        {
            if(profile.Id == Guid.Empty || !usedId.Add(profile.Id))
            {
                profile.Id = Guid.NewGuid();
                usedId.Add(profile.Id);
            }
            profile.Name ??= "Profile";
            profile.GameDirectory ??= string.Empty;
        }
        bool t = !Profiles.Any(profile => profile.Id == SelectedProfileId);
        if (SelectedProfileId != null && t)
        {
            SelectedProfileId = null;
        }
    }
}
