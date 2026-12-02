# Project Instructions — NativKey (QuickTranslateAI)

## 1. Git & Release Policy (Important)
- **Do NOT push to GitHub (`git push`) or publish a GitHub Release automatically after making edits.**
- Keep all code changes and local build outputs (`dist/`, `dist-standalone/`, `dist-setup/`) local for testing first.
- Only commit/push to GitHub or publish a GitHub Release when the user **explicitly** asks to publish/push.

## 2. Local Build & Testing Workflow
When modifying C# source files, always rebuild and restart the local app so the user tests the latest code (otherwise an older `dist\QuickTranslateAI.exe` may still be running in the background):

1. Stop any running instance:
   ```powershell
   Stop-Process -Name "QuickTranslateAI" -Force -ErrorAction SilentlyContinue
   ```
2. Publish the local runnable build (`dist/`):
   ```powershell
   dotnet publish QuickTranslateAI.csproj -c Release -o dist
   ```
3. Build the standalone portable and setup executables when preparing a release/update test:
   ```powershell
   dotnet publish QuickTranslateAI.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o dist-standalone
   dotnet publish installer\QuickTranslateAI-Setup.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o dist-setup
   ```
4. Relaunch `dist\QuickTranslateAI.exe` for the user to test.

## 3. Auto-Updater & Versioning
- `AutoUpdater.cs` checks `https://api.github.com/repos/sofyanol/NativKey/releases/latest` on startup (5s) and every 1 hour, updating silently via `--silent`.
- When the user approves publishing a new release:
  - Ensure `<Version>` in `QuickTranslateAI.csproj` and `installer\QuickTranslateAI-Setup.csproj` matches the GitHub Release tag (e.g. `2.9.0` for `v2.9.0`).
  - Rebuild `dist-standalone\QuickTranslateAI.exe` and `dist-setup\QuickTranslateAI-Setup.exe`.
  - Push to GitHub and attach **only `QuickTranslateAI-Setup.exe`** to the GitHub Release (one `.exe` only so downloaders are never confused).
  - Update `winget\manifests\s\sofyanol\NativKey\<Version>\` with the new SHA256 and submit a PR to `microsoft/winget-pkgs` for UniGetUI/WinGet discovery.
