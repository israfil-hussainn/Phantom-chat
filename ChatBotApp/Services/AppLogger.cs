using System;
using System.IO;

namespace ChatBotApp;

public static class AppLogger
{
    public static void Log(string msg)
    {
        try
        {
            File.AppendAllText(AppDataPaths.LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {msg}\n");
        }
        catch { }
    }
}