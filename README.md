<div align="center">

# 🤖 Hussainx /Bot

### AI Chat Overlay for Windows — powered by Groq

[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![WPF](https://img.shields.io/badge/WPF-Desktop-5C2D91?style=for-the-badge&logo=windows&logoColor=white)](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/)
[![Chrome Extension](https://img.shields.io/badge/Chrome-MV3-4285F4?style=for-the-badge&logo=googlechrome&logoColor=white)](https://developer.chrome.com/docs/extensions/mv3/)
[![Groq](https://img.shields.io/badge/Groq-API-F55036?style=for-the-badge&logoColor=white)](https://groq.com/)

*A chatbot that lives beside your browser — type anywhere, in any mode and in any environment of your browser, and get answers instantly.*
</div>


<div align="center">

```
┌─────────────────────────────┐
│Hussainx /Phantom Chat  ⚙ ✕ │
├─────────────────────────────┤
│  You:  Hello Hussainx!      │
│                             │
│  AI:   # Hi there 👋        │
│        Here's Hussainx      │
│        ```                  │
│        chat anywhere in     │
│        any environment      │
│        ```                  │
│        [⤴ Insert into site] │
├─────────────────────────────┤
│  [ Type a message...    ➤ ] │
└─────────────────────────────┘
```

</div>


## 🚀 Getting Started

| Option 1: Quick Download (Recommended) | Option 2: Build from Source (Prerequisites) |
| :--- | :--- |
| • Download **[Phantom-chat.exe](https://github.com/israfil-hussainn/Phantom-chat/releases/latest)** directly from Releases.<br>• You can also download file from here **[Phantom-chat.exe](https://limewire.com/d/OnyjN#aX9cBFJzIt)** | • **[.NET 8 SDK](https://dotnet.microsoft.com/download)**<br>• **Google Chrome**<br>• **[Groq API Key](https://console.groq.com/keys)** *(free tier available)* |


### 2️⃣ Run the App if you choose Option-2
```powershell
git clone https://github.com/israfil-hussainn/Phantom-chat.git
# or
Download the zip file

cd ChatBotApp
dotnet build
dotnet run
```

### 3️⃣ Load the Extension
1. Open `chrome://extensions`
2. Enable **Developer mode**
3. Click **Load unpacked** → select the `/Phantom-chat/extension/` folder
4. Done! 🎉

### 4️⃣ Configure
1. Click the **phantom-chat.exe** to run application <br>
2. Click **⚙ settings icon** in the app → and paste your **API Key** & **Model** → Save.

---

## ⌨️ Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Alt + C` | Toggle chat input mode ON/OFF |
| `Alt + V` | Paste from clipboard into input |
| `Enter` | Send message |
| Click input box | Type directly |

---

## 🏗️ Architecture

```
┌──────────────────┐         WebSocket :8765           ┌──────────────────┐
│   ChatBotApp     │ ◄──────────────────────────────►  │ Chrome Extension │
│   (WPF .NET 8)   │                                   │   (MV3)          │
│                  │                                   │                  │
│  • Groq API      │                                   │  • content.js    │
│  • Keyboard hook │                                   │  • background.js │
│  • Markdown UI   │                                   │  • debugger API  │
└────────┬─────────┘                                   └──────────────────┘
         │
         ▼
   api.groq.com/openai/v1/chat/completions
```

- **`ChatBotApp/`** — WPF desktop app (UI, Groq client, keyboard hook, WebSocket server)
- **`extension/`** — Chrome MV3 extension (focus bypass, trusted typing via `chrome.debugger`)

---

## 📁 Project Structure

```
ChatBotProject/
├── ChatBotApp/
│   ├── Presentation/
│   │   ├── MainWindow.xaml(.cs) # Overlay and UI coordination
│   │   ├── Chat/MarkdownMessageRenderer.cs # Markdown-to-WPF message rendering
│   │   └── Settings/ProviderSettingsEditor.cs # Provider/key settings UI
│   ├── Models/                 # AppConfig, provider/key, and chat-history models
│   ├── Interop/                # Native Windows interop declarations
│   ├── Services/
│   │   ├── OpenAiClient.cs     # OpenAI-compatible API wrapper
│   │   ├── AiChatService.cs    # Provider/key fallback orchestration
│   │   ├── ConfigStore.cs      # Configuration JSON and migration
│   │   ├── ChatHistoryStore.cs # Chat history JSON persistence
│   │   ├── AppDataPaths.cs     # PhantomChat user-data paths
│   │   ├── AppLogger.cs        # Application log file
│   │   ├── KeyboardHook.cs    # Global hotkeys (WH_KEYBOARD_LL)
│   │   └── WebSocketServer.cs # Extension bridge
│   └── ChatBotApp.csproj
└── extension/
    ├── manifest.json
    ├── background.js          # Trusted input via debugger API
    └── content.js             # Focus/copy bypass + WS client
```

---

## 🛠️ Tech Stack

<p>
  <img src="https://img.shields.io/badge/C%23-239120?style=flat-square&logo=csharp&logoColor=white" alt="C#">
  <img src="https://img.shields.io/badge/WPF-512BD4?style=flat-square&logo=windows&logoColor=white" alt="WPF">
  <img src="https://img.shields.io/badge/JavaScript-F7DF1E?style=flat-square&logo=javascript&logoColor=black" alt="JS">
  <img src="https://img.shields.io/badge/WebSocket-010101?style=flat-square&logo=socket.io&logoColor=white" alt="WebSocket">
  <img src="https://img.shields.io/badge/Markdown-000000?style=flat-square&logo=markdown&logoColor=white" alt="Markdown">
</p>

---

<div align="center">

**Made with ❤️ Israfil Hussain**

</div>