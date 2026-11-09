using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ChatBotApp;

public class ChatHistoryStore
{
    readonly string _fileName;

    public ChatHistoryStore(string fileName = "chat_history.json")
    {
        _fileName = fileName;
    }

    string FilePath => System.IO.Path.Combine(AppDataPaths.DirectoryPath, _fileName);

    public List<ChatEntry>? Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            return JsonSerializer.Deserialize<List<ChatEntry>>(File.ReadAllText(FilePath));
        }
        catch (Exception ex)
        {
            AppLogger.Log("LoadChatHistory err: " + ex.Message);
            return null;
        }
    }

    public void Save(List<ChatEntry> entries)
    {
        try
        {
            File.WriteAllText(FilePath,
                JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { AppLogger.Log("SaveChatHistory err: " + ex.Message); }
    }
}