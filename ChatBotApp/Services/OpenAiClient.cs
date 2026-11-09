using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace ChatBotApp;

public static class OpenAiClient
{
    static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(60) };

    public static async Task<string> ChatAsync(string baseUrl, string apiKey, string model,
        List<Dictionary<string, string>> messages)
    {
        var url = baseUrl.Trim().TrimEnd('/') + "/chat/completions";
        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Add("Authorization", $"Bearer {apiKey.Trim()}");
        req.Content = JsonContent.Create(new { model = model.Trim(), messages, stream = false });
        var resp = await _http.SendAsync(req);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("choices")[0]
            .GetProperty("message").GetProperty("content").GetString() ?? "";
    }

    /// <summary>
    /// Vision-capable chat call. images = base64 PNG strings (no data: prefix).
    /// Throws on HTTP error so caller can fall back to text-only/OCR.
    /// </summary>
    public static async Task<string> ChatWithImagesAsync(string baseUrl, string apiKey, string model,
        string system, string userText, List<string> images)
    {
        var userContent = new List<object> { new { type = "text", text = userText } };
        foreach (var img in images)
            userContent.Add(new { type = "image_url", image_url = new { url = "data:image/png;base64," + img } });

        var messages = new object[]
        {
            new { role = "system", content = system },
            new { role = "user", content = userContent }
        };

        var url = baseUrl.Trim().TrimEnd('/') + "/chat/completions";
        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Add("Authorization", $"Bearer {apiKey.Trim()}");
        req.Content = JsonContent.Create(new { model = model.Trim(), messages, stream = false });
        var resp = await _http.SendAsync(req);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("choices")[0]
            .GetProperty("message").GetProperty("content").GetString() ?? "";
    }
}
