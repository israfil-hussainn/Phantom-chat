using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ChatBotApp;

public class AiChatResult
{
    public string? Reply { get; init; }
    public string? UsedProvider { get; init; }
    public string? LastError { get; init; }
}

public class AiChatService
{
    readonly Action<string> _log;

    public AiChatService(Action<string> log)
    {
        _log = log;
    }

    public async Task<AiChatResult> GetReplyAsync(
        List<AiProvider> providers,
        List<Dictionary<string, string>> history)
    {
        string? reply = null, usedProvider = null, lastErr = null;
        for (int i = 0; i < providers.Count; i++)
        {
            var p = providers[i];
            if (!p.Enabled || string.IsNullOrWhiteSpace(p.BaseUrl)) continue;
            var keys = p.GetKeys().ToList();
            for (int j = 0; j < keys.Count; j++)
            {
                var km = keys[j];
                if (string.IsNullOrWhiteSpace(km.ApiKey)
                    || string.IsNullOrWhiteSpace(km.Model)) continue;
                try
                {
                    reply = await OpenAiClient.ChatAsync(p.BaseUrl, km.ApiKey, km.Model, history);
                    usedProvider = $"Provider {i + 1} · Key {j + 1} · {km.Model}";
                    break;
                }
                catch (Exception ex)
                {
                    lastErr = ex.Message;
                    _log($"Provider {i + 1} key {j + 1} failed: {ex.Message}");
                }
            }
            if (reply != null) break;
        }
        return new AiChatResult { Reply = reply, UsedProvider = usedProvider, LastError = lastErr };
    }
}