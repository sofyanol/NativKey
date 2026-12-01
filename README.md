<div align="center">

![QuickTranslate AI Banner](assets/banner.jpg)

# QuickTranslate AI

**Ultra-lightweight Windows background utility for instant, natural English translation powered by Google Gemini.**

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6?style=flat-square&logo=windows)](https://github.com/sofyanol/QuickTranslateAI)
[![Runtime](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![AI](https://img.shields.io/badge/Powered%20By-Google%20Gemini-4285F4?style=flat-square&logo=googlegemini)](https://aistudio.google.com/)
[![License](https://img.shields.io/badge/License-MIT-10B981?style=flat-square)](LICENSE)

</div>

---

## Why QuickTranslate AI?

Traditional machine translation sounds stiff, literal, and unnatural. **QuickTranslate AI** runs silently in your Windows system tray (`~163 KB` native executable, zero Electron/browser overhead) and translates whatever you're typing in **any app** (WhatsApp, Discord, Chrome, Slack, Word, VS Code) into **native-sounding English** — either **Casual** or **Professional** — and replaces it right in place.

---

## Key Features

- **⚡ Instant In-Place Translation**: Type in any language or dialect (including Arabic Gulf, Egyptian, Levantine, or MSA), press a hotkey, and your text is replaced seamlessly in the active field.
- **🎭 Two Distinct Tones**:
  - **Casual**: Everyday, natural spoken/chat English with contractions and authentic phrasing.
  - **Professional**: Clear, polished, modern business English for emails, Slack/Teams, and work docs.
- **✦ Starry Confirm Popup & Smooth Animations**: Press `Ctrl+Alt+T` and your typed/selected text is automatically highlighted while a silky-smooth, animated starry prompt (`Translate selected text?`) slides in without stealing window focus—pick `Casual [1]` or `Professional [2]` to translate & replace instantly.
- **🔑 Personal Google Account (Free Tier)**: Connects directly to Google Gemini (`gemini-3-flash-preview`, `gemini-3.1-flash-lite`, or `gemini-3.1-pro-preview`) using your personal Google AI Studio API key.
- **📋 Clipboard-Safe**: Automatically saves and restores your previous clipboard content after pasting.
- **🪶 Featherweight Native App**: Built with pure .NET 10 WinForms + Win32 APIs (`RegisterHotKey`, `SendInput`, DWM dark mode & rounded corners) with zero external dependencies.

---

## How It Works

```mermaid
flowchart LR
    A["Type in any app"] --> B["Press Global Hotkey"]
    B --> C{"Mode?"}
    C -- "Ctrl+Alt+T" --> D["AI Command Bar (Choose Style)"]
    C -- "Ctrl+Alt+C / P" --> E["Direct Casual / Pro"]
    D --> F["Google Gemini API"]
    E --> F
    F --> G["Replace Text In-Place & Restore Clipboard"]
```

---

## Default Global Shortcuts

| Shortcut | Action | Description |
| :--- | :--- | :--- |
| **`Ctrl + Alt + T`** | **Quick Translate** | Highlights text & opens the animated Starry Prompt (`Casual` / `Professional`) |
| **`Ctrl + Alt + C`** | **Direct Casual** | Instantly translates & replaces in natural casual English |
| **`Ctrl + Alt + P`** | **Direct Professional** | Instantly translates & replaces in polished professional English |

> All shortcuts are fully customizable inside **Settings**.

---

## Quick Start

1. Download **`QuickTranslateAI-v1.1.0.zip`** from the [Latest Release](https://github.com/sofyanol/QuickTranslateAI/releases/latest) and extract it.
2. Run **`QuickTranslateAI.exe`** (requires [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)).
3. Click the **Google AI Studio** link in Settings to create a free API key with your personal Google account.
4. Paste your key, click **Test Connection**, and hit **Save Settings**.

---

## Build From Source

```bash
git clone https://github.com/sofyanol/QuickTranslateAI.git
cd QuickTranslateAI
dotnet publish -c Release -o dist
```

---

## License

Released under the [MIT License](LICENSE).
