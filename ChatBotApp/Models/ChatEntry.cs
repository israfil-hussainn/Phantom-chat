using System;

namespace ChatBotApp;

public class ChatEntry
{
    public string Role { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTime Time { get; set; }
}