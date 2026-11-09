using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ChatBotApp;

public class WebSocketServer
{
    readonly int _port;
    HttpListener _listener = null!;
    CancellationTokenSource _cts = new();
    readonly List<WebSocket> _clients = new();

    public event Action<JsonElement>? OnMessage;

    public WebSocketServer(int port) { _port = port; }

    public void Start()
    {
        try
        {
            _listener = new HttpListener();
            _listener.Prefixes.Add($"http://127.0.0.1:{_port}/");
            _listener.Start();
            _ = AcceptLoop();
            Log($"WS listening on {_port}");
        }
        catch (Exception ex)
        {
            Log($"WS START FAILED: {ex.Message}");
            throw;
        }
    }

    static void Log(string msg)
    {
        try
        {
            System.IO.File.AppendAllText(
                System.IO.Path.Combine(AppContext.BaseDirectory, "log.txt"),
                $"[{DateTime.Now:HH:mm:ss}] {msg}\n");
        }
        catch { }
    }

    public void Stop() { _cts.Cancel(); try { _listener.Stop(); } catch { } }

    public void SendToExtension(object data)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(data));
        WebSocket[] snapshot;
        lock (_clients) snapshot = _clients.ToArray();
        foreach (var ws in snapshot)
            if (ws.State == WebSocketState.Open)
                try { _ = ws.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None); }
                catch { }
    }

    async Task AcceptLoop()
{
    while (!_cts.IsCancellationRequested)
    {
        try
        {
            var ctx = await _listener.GetContextAsync();
            if (ctx.Request.IsWebSocketRequest)
            {
                var wsc = await ctx.AcceptWebSocketAsync(null);
                lock (_clients) _clients.Add(wsc.WebSocket);
                Log("WS client connected");
                _ = HandleClient(wsc.WebSocket);
            }
            else { ctx.Response.StatusCode = 400; ctx.Response.Close(); }
        }
        catch (HttpListenerException) { if (_cts.IsCancellationRequested) break; }
        catch (ObjectDisposedException) { break; }
        catch (Exception ex)
        {
            System.IO.File.AppendAllText(
                System.IO.Path.Combine(AppContext.BaseDirectory, "log.txt"),
                $"[{DateTime.Now:HH:mm:ss}] Accept err: {ex.Message}\n");
        }
    }
}

    public int ClientCount { get { lock (_clients) return _clients.Count; } }

    async Task HandleClient(WebSocket ws)
    {
        try
        {
            while (ws.State == WebSocketState.Open)
            {
                var ms = new MemoryStream();
                WebSocketReceiveResult r;
                do
                {
                    var buf = new byte[65536];
                    r = await ws.ReceiveAsync(buf, _cts.Token);
                    if (r.MessageType == WebSocketMessageType.Close) return;
                    ms.Write(buf, 0, r.Count);
                } while (!r.EndOfMessage);
                var json = Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
                try { using var doc = JsonDocument.Parse(json); OnMessage?.Invoke(doc.RootElement.Clone()); }
                catch { }
            }
        }
        catch { }
        finally
        {
            lock (_clients) _clients.Remove(ws);
            Log("WS client disconnected");
        }
    }
}