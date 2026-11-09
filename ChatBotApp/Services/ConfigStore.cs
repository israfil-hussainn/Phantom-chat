using System;
using System.IO;
using System.Text.Json;

namespace ChatBotApp;

public class ConfigStore
{
    public AppConfig Load()
    {
        var path = AppDataPaths.ConfigPath;
        if (!File.Exists(path))
            return new AppConfig();
        AppConfig cfg;
        try
        {
            cfg = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(path)) ?? new AppConfig();
        }
        catch { return new AppConfig(); }
        if (cfg.Providers.Count == 0 && !string.IsNullOrEmpty(cfg.ApiKey))
            cfg.Providers.Add(new AiProvider
            {
                BaseUrl = "https://api.groq.com/openai/v1",
                ApiKey = cfg.ApiKey,
                Model = cfg.Model
            });
        return cfg;
    }

    public void Save(AppConfig cfg)
    {
        try
        {
            File.WriteAllText(AppDataPaths.ConfigPath,
                JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { AppLogger.Log("SaveConfig err: " + ex.Message); }
    }
}