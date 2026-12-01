<div align="center">

![QuickTranslate AI Banner](assets/banner.jpg)

# ✦ QuickTranslate AI

**Ultra-lightweight Windows background utility for instant, natural English translation powered by Google Gemini.**

[![Download Installer](https://img.shields.io/badge/Installer-QuickTranslateAI--Setup.exe-E07A5F?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/sofyanol/QuickTranslateAI/releases/latest/download/QuickTranslateAI-Setup.exe)
[![Download Portable EXE](https://img.shields.io/badge/Standalone-QuickTranslateAI.exe-6366F1?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/sofyanol/QuickTranslateAI/releases/latest/download/QuickTranslateAI.exe)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20(x64)-0078D6?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/sofyanol/QuickTranslateAI)
[![AI](https://img.shields.io/badge/Powered%20By-Google%20Gemini-4285F4?style=for-the-badge&logo=googlegemini&logoColor=white)](https://aistudio.google.com/)
[![Donate with PayPal](https://img.shields.io/badge/☕_Support-PayPal-00457C?style=for-the-badge&logo=paypal&logoColor=white)](https://www.paypal.com/ncp/payment/HZXA4F94TEA2A)
[![License](https://img.shields.io/badge/License-MIT-10B981?style=for-the-badge)](LICENSE)

[Download Installer (.exe)](https://github.com/sofyanol/QuickTranslateAI/releases/latest/download/QuickTranslateAI-Setup.exe) • [Standalone (.exe)](https://github.com/sofyanol/QuickTranslateAI/releases/latest/download/QuickTranslateAI.exe) • [Visual Tour](#-visual-tour) • [Shortcuts](#-global-shortcuts) • [☕ Support](#-support-the-project)

</div>

---

## ✨ Why QuickTranslate AI?

Traditional translators sound stiff, literal, and robotic. **QuickTranslate AI** runs silently in your Windows system tray (`~163 KB` native executable, zero Electron/browser overhead) and translates whatever you're typing in **any app** (WhatsApp, Discord, Chrome, Brave, Slack, Word, VS Code) into **native-sounding English** — either **Casual** or **Professional** — and replaces it right in place.

---

## 📸 Visual Tour

### ✦ Non-Focus-Stealing Starry Prompt
Press **`Ctrl + Alt + T`** anywhere. Your text stays highlighted in your app while a smooth, 60fps animated starry prompt (`Translate selected text?`) glides in near your cursor.

![Starry Confirm Popup Showcase](assets/showcase-star-prompt.jpg)

---

### 🎭 Two Distinct AI Tones: Casual vs. Professional
Whether you're chatting with friends on Discord or writing an executive email on Outlook/Slack, Gemini adapts the phrasing, idioms, and tone naturally.

![Casual vs Professional Comparison](assets/showcase-tones.jpg)

---

### ⚡ 3-Step Instant Workflow
Type in any language or dialect (Arabic Gulf, Egyptian, Levantine, MSA, or any world language) → press one shortcut → replaced in-place in under a second.

![3-Step Visual Workflow](assets/showcase-workflow.jpg)

---

### 🎛️ Sleek Dark-Mode Settings
Native Windows 11 dark title bar, rounded cards, one-click connection test, and full hotkey customization.

![Modern Dark Settings UI](assets/showcase-settings.jpg)

---

## 🚀 Key Features

- **⚡ Instant In-Place Translation**: Captures selected text (or auto-selects the active input field) and replaces it seamlessly without switching windows.
- **✦ 60fps Per-Pixel Alpha Animations**: Built with Win32 `UpdateLayeredWindow` (`32bppPArgb`) for razor-sharp anti-aliased corners, soft drop shadows, twinkling vector stars, and silky-smooth scale/slide/fade transitions.
- **🔑 Personal Google Account (Free Tier)**: Connects directly to Google Gemini (`gemini-3-flash-preview`, `gemini-3.1-flash-lite`, or `gemini-3.1-pro-preview`) using your personal Google AI Studio API key.
- **📋 Clipboard-Safe**: Automatically saves and restores your previous clipboard content after pasting.
- **🪶 Featherweight Native App**: Pure .NET 10 WinForms + Win32 APIs (`RegisterHotKey`, `SendInput`, `WH_KEYBOARD_LL`, DWM dark mode) with zero external dependencies.

---

## ⌨️ Global Shortcuts

| Shortcut | Action | Description |
| :--- | :--- | :--- |
| **`Ctrl + Alt + T`** | **Quick Translate** | Highlights text & opens the animated Starry Prompt (`Casual` / `Pro` / `Read View` + Language) |
| **`Ctrl + Alt + C`** | **Direct Casual** | Instantly translates & replaces in natural everyday tone |
| **`Ctrl + Alt + P`** | **Direct Professional** | Instantly translates & replaces in polished business tone |
| **`Ctrl + Alt + R`** | **Smart Reader Window** | Opens an adaptive AI reader window for any selected word, paragraph, or full page |

> Every shortcut is customizable inside **Settings** by clicking the box and pressing your preferred key combo.

---

## 🛠️ Quick Start

1. Choose your preferred download from the [Latest Release](https://github.com/sofyanol/QuickTranslateAI/releases/latest):
   * **Option A — Windows Installer (Recommended)**: Download [**`QuickTranslateAI-Setup.exe`**](https://github.com/sofyanol/QuickTranslateAI/releases/latest/download/QuickTranslateAI-Setup.exe) to install with Desktop/Start Menu shortcuts, Windows startup option, and Add/Remove Programs uninstaller.
   * **Option B — Standalone Portable**: Download [**`QuickTranslateAI.exe`**](https://github.com/sofyanol/QuickTranslateAI/releases/latest/download/QuickTranslateAI.exe) and run directly with zero installation.
2. Click the **Google AI Studio** link in Settings to create a free API key with your personal Google account.
3. Paste your key, click **Test Connection**, and hit **Save Settings**.

---

## 🧩 Build From Source

```bash
git clone https://github.com/sofyanol/QuickTranslateAI.git
cd QuickTranslateAI
dotnet publish -c Release -o dist
```

---

## ☕ Support the Project

If **QuickTranslate AI** helps you communicate faster and more naturally, please consider supporting its ongoing development and maintenance!

<div align="center">

[![Donate with PayPal](https://www.paypalobjects.com/en_US/i/btn/btn_donateCC_LG.gif)](https://www.paypal.com/ncp/payment/HZXA4F94TEA2A)

[![Donate via PayPal](https://img.shields.io/badge/Donate-PayPal-00457C?style=for-the-badge&logo=paypal&logoColor=white)](https://www.paypal.com/ncp/payment/HZXA4F94TEA2A)

*Your contributions help keep this project 100% free, privacy-first, and ad-free.*

</div>

---

## 📄 License

Released under the [MIT License](LICENSE).
