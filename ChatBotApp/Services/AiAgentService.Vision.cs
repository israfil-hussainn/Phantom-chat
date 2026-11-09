using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ChatBotApp;

/// <summary>
/// Image capture + OCR fallback for agent planning.
/// Captures screenshots of large page images (questions/figures) via the extension,
/// then either sends them to a vision model or OCRs them with Tesseract.
/// </summary>
public partial class AiAgentService
{
    const int MaxImages = 3;
    
    /// <summary>
    /// Picks the largest visible images from the page scan and captures them
    /// as base64 PNG screenshots through the extension.
    /// </summary>
    async Task<List<string>> CaptureQuestionImagesAsync(JsonElement scanData, CancellationToken ct)
    {
        var result = new List<string>();
        if (scanData.ValueKind != JsonValueKind.Object
            || !scanData.TryGetProperty("images", out var arr)
            || arr.ValueKind != JsonValueKind.Array)
            return result;

        var candidates = new List<(string Selector, long Area)>();
        foreach (var img in arr.EnumerateArray())
        {
            var sel = img.TryGetProperty("selector", out var s) ? s.GetString() : null;
            if (string.IsNullOrEmpty(sel)) continue;
            var w = img.TryGetProperty("width", out var wv) && wv.ValueKind == JsonValueKind.Number ? wv.GetInt32() : 0;
            var h = img.TryGetProperty("height", out var hv) && hv.ValueKind == JsonValueKind.Number ? hv.GetInt32() : 0;
            if (w < 60 || h < 60) continue;
            candidates.Add((sel, (long)w * h));
        }

        foreach (var c in candidates.OrderByDescending(c => c.Area).Take(MaxImages))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var resp = await RequestAsync("capture_element",
                    new Dictionary<string, object?> { ["selector"] = c.Selector }, timeoutMs: 30000);
                if (resp == null) continue;
                if (resp.Value.TryGetProperty("success", out var ok) && ok.GetBoolean()
                    && resp.Value.TryGetProperty("data", out var d)
                    && d.ValueKind == JsonValueKind.String)
                {
                    var b64 = d.GetString();
                    if (!string.IsNullOrEmpty(b64))
                    {
                        result.Add(b64);
                        _log("Agent: captured page image for vision");
                    }
                }
            }
            catch (Exception ex) { _log("Agent: image capture failed — " + ex.Message); }
        }
        return result;
    }

    /// <summary>
    /// OCRs captured images using Windows built-in OCR (offline, no CSP issues).
    /// </summary>
    async Task<string> OcrImagesAsync(List<string> images, CancellationToken ct)
    {
        var sb = new StringBuilder();
        foreach (var img in images)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var text = await WindowsOcr.RecognizePngBase64Async(img);
                if (!string.IsNullOrWhiteSpace(text))
                    sb.AppendLine(text.Trim());
            }
            catch (Exception ex) { _log("Agent: OCR failed — " + ex.Message); }
        }
        return sb.ToString();
    }
}
