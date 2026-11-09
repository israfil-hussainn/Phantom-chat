using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ChatBotApp;

public partial class AiAgentService
{
    readonly WebSocketServer _ws;
    readonly Action<string> _log;
    readonly Func<string, Task<string?>> _askUser;
    readonly Func<AgentPlan, Task<bool>> _confirmPlan;
    readonly Func<AgentAction, Task<bool>> _confirmRisky;

    readonly Dictionary<string, TaskCompletionSource<JsonElement>> _pending = new();
    readonly object _pendingLock = new();
    readonly ManualResetEventSlim _gate = new(true);
    CancellationTokenSource _cts = new();
    
    public bool IsRunning { get; private set; }

    public AiAgentService(WebSocketServer ws, Action<string> log,
        Func<string, Task<string?>> askUser,
        Func<AgentPlan, Task<bool>> confirmPlan,
        Func<AgentAction, Task<bool>> confirmRisky)
    {
        _ws = ws;
        _log = log;
        _askUser = askUser;
        _confirmPlan = confirmPlan;
        _confirmRisky = confirmRisky;
        _ws.OnMessage += HandleMessage;
    }

    public void Pause() => _gate.Reset();
    public void Resume() => _gate.Set();
    public void Stop() { try { _cts.Cancel(); } catch { } _gate.Set(); }

    void HandleMessage(JsonElement msg)
    {
        if (!msg.TryGetProperty("requestId", out var ridEl)) return;
        var rid = ridEl.GetString();
        if (rid == null) return;
        lock (_pendingLock)
        {
            if (_pending.TryGetValue(rid, out var tcs))
            {
                _pending.Remove(rid);
                tcs.TrySetResult(msg);
            }
        }
    }

    async Task<JsonElement?> RequestAsync(string type, Dictionary<string, object?>? extra = null, int timeoutMs = 20000)
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        var tcs = new TaskCompletionSource<JsonElement>();
        lock (_pendingLock) _pending[id] = tcs;

        var msg = new Dictionary<string, object?> { ["type"] = type, ["requestId"] = id };
        if (extra != null)
            foreach (var kv in extra) msg[kv.Key] = kv.Value;
        _ws.SendToExtension(msg);

        var timeout = Task.Delay(timeoutMs);
        var done = await Task.WhenAny(tcs.Task, timeout);
        lock (_pendingLock) _pending.Remove(id);
        if (done != tcs.Task) return null;
        return await tcs.Task;
    }

    public async Task RunAsync(string instruction, List<AiProvider> providers)
    {
        IsRunning = true;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        try
        {
            var maxIterations = 1; // single pass — no re-scan loop; agent does this page's task once
            var seenPlans = new HashSet<string>();

            for (var iter = 1; iter <= maxIterations; iter++)
            {
                ct.ThrowIfCancellationRequested();
                _gate.Wait(ct);

                _log("Agent: scanning page...");
                var scanTask = RequestAsync("scan_page");
                var readTask = RequestAsync("read_page");
                var scan = await scanTask;
                var read = await readTask;
                if (scan == null) { _log($"Agent: page scan failed (extension clients: {_ws.ClientCount})"); return; }

                var scanData = scan.Value.TryGetProperty("data", out var sd) ? sd.GetRawText() : "{}";
                var readData = read != null && read.Value.TryGetProperty("data", out var rd) ? rd.GetRawText() : "{}";

                try
                {
                    using var sdDoc = JsonDocument.Parse(scanData);
                    var d = sdDoc.RootElement;
                    int Count(string n) => d.TryGetProperty(n, out var a) && a.ValueKind == JsonValueKind.Array ? a.GetArrayLength() : 0;
                    _log($"Agent: page has {Count("fields")} fields, {Count("buttons")} buttons, {Count("clickables")} clickables");
                }
                catch { }

                var images = await CaptureQuestionImagesAsync(
                    scan.Value.TryGetProperty("data", out var sdEl) ? sdEl : default, ct);

                _log("Agent: planning...");
                var plan = await GetPlanAsync(providers, instruction, scanData, readData, images, ct);
                if (plan == null) { _log("Agent: could not generate plan"); return; }
                if (plan.Actions.Count == 0) { _log("Agent: no actions needed — " + plan.Summary); return; }

                var pageFp = readData.GetHashCode();
                var signature = string.Join("|", plan.Actions.Select(a => a.Type + ":" + a.Selector + ":" + a.Value)) + "#" + pageFp;
                if (!seenPlans.Add(signature)) { _log("Agent: no progress — same plan repeated on same page, stopping"); return; }

                _log($"Agent plan: " + plan.Summary);
                foreach (var a in plan.Actions)
                    _log($"  • {a.Type}: {(string.IsNullOrEmpty(a.Label) ? a.Selector : a.Label)}" +
                         (a.AskUser ? " [will ask you]" : "") + (a.Risk ? " [confirm]" : ""));

                int i = 0;
                foreach (var action in plan.Actions)
                {
                    ct.ThrowIfCancellationRequested();
                    _gate.Wait(ct);
                    i++;
                    _log($"Agent: step {i}/{plan.Actions.Count} — {action.Type} {action.Label}");

                    if (action.Type == "ask_user" || action.AskUser)
                    {
                        var answer = await _askUser(string.IsNullOrEmpty(action.Label) ? action.Reason : action.Label);
                        if (string.IsNullOrEmpty(answer)) { _log("Agent: skipped (no input)"); continue; }
                        action.Value = answer;
                    }

                    var err = await ExecuteActionAsync(action, ct);
                    if (err == null)
                    {
                        _log($"Agent: step {i} done");
                    }
                    else
                    {
                        _log($"Agent: step {i} FAILED — {err}");
                        break; // don't skip ahead (e.g. Next) after a failed action — re-plan next round
                    }
                    await Task.Delay(500, ct);
                }
                _log("Agent: done");
            }
        }
        catch (OperationCanceledException) { _log("Agent: stopped"); }
        catch (Exception ex) { _log("Agent error: " + ex.Message); }
        finally { IsRunning = false; _gate.Set(); }
    }

    /// <summary>Returns null on success, or an error message on failure.</summary>
    async Task<string?> ExecuteActionAsync(AgentAction action, CancellationToken ct)
    {
        Dictionary<string, object?>? payload = action.Type switch
        {
            "fill" => new() { ["selector"] = action.Selector, ["value"] = action.Value },
            "click" or "submit" => new() { ["selector"] = action.Selector, ["textHint"] = action.Label },
            "navigate" => new() { ["url"] = action.Value },
            _ => null
        };
        if (payload == null) return null;

        var wsType = action.Type switch
        {
            "fill" => "fill_field",
            "click" or "submit" => "click_element",
            "navigate" => "navigate",
            _ => ""
        };
        var resp = await RequestAsync(wsType, payload);
        if (resp == null) return "no response from extension";
        if (resp.Value.TryGetProperty("success", out var s) && s.GetBoolean()) return null;
        var err = resp.Value.TryGetProperty("error", out var e) ? e.GetString() : null;
        return err ?? "action failed";
    }

    async Task<AgentPlan?> GetPlanAsync(List<AiProvider> providers, string instruction,
        string scanJson, string readJson, List<string> images, CancellationToken ct)
    {
        var system = """
You are a browser automation agent. The user gives an instruction and you receive a JSON scan of the current page (fields, buttons, clickables) and page content. You get ONE shot — produce a complete plan for everything doable on THIS page right now. Do not plan for future pages or assume re-scans.
Respond with ONLY a JSON object, no markdown, no explanation:
{"summary":"short description of what you will do","actions":[{"type":"fill|click|navigate|ask_user","selector":"css selector from scan","value":"text to enter or url","label":"human readable field name","reason":"why","risk":true/false,"ask_user":true/false}]}
Rules:
- Use ONLY selectors that appear in the scan's fields/buttons/clickables lists.
- type "fill" for inputs/selects/checkboxes/textareas. For select, value must match one of its options (text or value).
- For radio/checkbox/option/switch fields: pick the ONE option element whose label is the correct answer, and set value to "true". Do NOT fill every option — only the correct one.
- "clickables" are custom clickable elements (quiz options, cards, tiles). To select one, use type "click" with its selector.
- type "click" for buttons/links/clickables. type "navigate" with a full URL in value.
- Set risk=true for: password fields, payment/credit card fields, submit/login buttons, delete/destructive actions.
- Set ask_user=true and leave value empty for credentials (username/password) the user must provide.
- Do everything the instruction needs ON THIS PAGE in one plan: answer all visible questions, then click the appropriate Next/Continue/Save/Submit button if the task continues elsewhere. Decide yourself which button fits based on the buttons available and what remains to be done.
- If images are attached, they show questions/options/figures — read them and use their content to decide answers.
- Fields with "hiddenInput":true have an invisible input but visible label — use them normally with value "true" for the correct option.
- Look at fields' currentValue/checked state to know what is already answered — do not re-answer completed questions.
""";

        var user = $"INSTRUCTION: {instruction}\n\nPAGE SCAN:\n{scanJson}\n\nPAGE CONTENT:\n{readJson}";

        string? lastErr = null;

        // Phase 1: try vision-capable providers with attached screenshots
        if (images.Count > 0)
        {
            _log($"Agent: trying vision plan with {images.Count} image(s)...");
            foreach (var p in providers)
            {
                if (!p.Enabled || string.IsNullOrWhiteSpace(p.BaseUrl)) continue;
                foreach (var k in p.GetKeys())
                {
                    if (string.IsNullOrWhiteSpace(k.ApiKey) || string.IsNullOrWhiteSpace(k.Model)) continue;
                    try
                    {
                        var raw = await OpenAiClient.ChatWithImagesAsync(
                            p.BaseUrl, k.ApiKey, k.Model, system, user, images);
                        var plan = ParsePlan(raw);
                        if (plan != null) return plan;
                        lastErr = "AI returned invalid plan JSON";
                    }
                    catch (Exception ex) { lastErr = ex.Message; }
                }
            }
            _log("Agent: vision plan failed — falling back to OCR");

            // Phase 2: OCR the captured images, then text-only plan
            var ocrText = await OcrImagesAsync(images, ct);
            if (!string.IsNullOrWhiteSpace(ocrText))
            {
                user += "\n\nIMAGE TEXT (OCR):\n" + ocrText;
                _log("Agent: retrying plan with OCR text...");
            }
        }

        var messages = new List<Dictionary<string, string>>
        {
            new() { ["role"] = "system", ["content"] = system },
            new() { ["role"] = "user", ["content"] = user }
        };

        foreach (var p in providers)
        {
            if (!p.Enabled || string.IsNullOrWhiteSpace(p.BaseUrl)) continue;
            foreach (var k in p.GetKeys())
            {
                if (string.IsNullOrWhiteSpace(k.ApiKey) || string.IsNullOrWhiteSpace(k.Model)) continue;
                try
                {
                    var raw = await OpenAiClient.ChatAsync(p.BaseUrl, k.ApiKey, k.Model, messages);
                    var plan = ParsePlan(raw);
                    if (plan != null) return plan;
                    lastErr = "AI returned invalid plan JSON";
                }
                catch (Exception ex) { lastErr = ex.Message; }
            }
        }
        if (lastErr != null) _log("Agent: AI error — " + lastErr);
        return null;
    }

    static AgentPlan? ParsePlan(string raw)
    {
        try
        {
            var json = raw.Trim();
            if (json.StartsWith("```"))
            {
                var start = json.IndexOf('{');
                var end = json.LastIndexOf('}');
                if (start >= 0 && end > start) json = json[start..(end + 1)];
            }
            return JsonSerializer.Deserialize<AgentPlan>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch { return null; }
    }
}
