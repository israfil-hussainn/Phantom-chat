using System;
using System.IO;

namespace ChatBotApp;

public static class AppDataPaths
{
    public static string DirectoryPath
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "PhantomChat");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string ConfigPath => Path.Combine(DirectoryPath, "config.json");
    public static string ChatHistoryPath => Path.Combine(DirectoryPath, "chat_history.json");
    public static string AgentHistoryPath => Path.Combine(DirectoryPath, "agent_history.json");
    public static string LogPath => Path.Combine(DirectoryPath, "log.txt");
}