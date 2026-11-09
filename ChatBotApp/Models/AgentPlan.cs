using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ChatBotApp;

public class AgentAction
{
    [JsonPropertyName("type")] public string Type { get; set; } = "";
    [JsonPropertyName("selector")] public string Selector { get; set; } = "";
    [JsonPropertyName("value")] public string Value { get; set; } = "";
    [JsonPropertyName("label")] public string Label { get; set; } = "";
    [JsonPropertyName("reason")] public string Reason { get; set; } = "";
    [JsonPropertyName("risk")] public bool Risk { get; set; }
    [JsonPropertyName("ask_user")] public bool AskUser { get; set; }
}

public class AgentPlan
{
    [JsonPropertyName("summary")] public string Summary { get; set; } = "";
    [JsonPropertyName("actions")] public List<AgentAction> Actions { get; set; } = new();
}
