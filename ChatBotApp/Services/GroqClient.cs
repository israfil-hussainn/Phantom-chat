using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace ChatBotApp;

public class GroqClient
{
    readonly HttpClient _http = new();
    readonly string _key, _model;

    public GroqClient(string key, string model) { _key = key; _model = model; }

    public async Task<string> ChatAsync(List<Dictionary<string, string>> messages)
    {
        _http.DefaultRequestHeaders.Clear();
        _http.DefaultRequestHeaders.Add("Authorization", $"Bearer {_key}");
        var body = new { model = _model, messages, stream = false };
        var resp = await _http.PostAsJsonAsync("https://api.groq.com/openai/v1/chat/completions", body);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("choices")[0]
            .GetProperty("message").GetProperty("content").GetString() ?? "";
    }
}