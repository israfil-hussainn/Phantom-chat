using System.Collections.Generic;

namespace ChatBotApp;

public class AiKeyModel
{
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "";
}

public class AiProvider
{
    public string Name { get; set; } = "";
    public string BaseUrl { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public List<AiKeyModel> Keys { get; set; } = new();

    // legacy single key/model (auto-migrated via GetKeys)
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "";

    public IEnumerable<AiKeyModel> GetKeys()
    {
        if (Keys.Count > 0)
        {
            foreach (var k in Keys) yield return k;
        }
        else if (!string.IsNullOrWhiteSpace(ApiKey))
        {
            yield return new AiKeyModel { ApiKey = ApiKey, Model = Model };
        }
    }
}