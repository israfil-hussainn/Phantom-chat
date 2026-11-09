using System.Collections.Generic;

namespace ChatBotApp;

public class AppConfig
{
    public List<AiProvider> Providers { get; set; } = new();
    public string Theme { get; set; } = "dark";
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "";
}