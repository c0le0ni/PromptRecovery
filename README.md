<div align="center">

<img src="assets/logo.png" width="88" alt="">

# PromptRecovery

**Win+V for your prompts.** Keeps everything you type in AI apps, split prompt by prompt,
so you never lose that long text that vanished from the input box again.

Windows 10 and 11 · runs only on your PC · nothing leaves your machine

**[⬇ Download for Windows](https://promptrecovery.vercel.app)** · free · no install steps, no account

</div>

<br>

![PromptRecovery: prompt list on the left, the open prompt with its versions on the right](docs/main.png)

## Why it exists

You write a huge prompt in Claude, switch sessions, send something else, and when you come back it's gone.
It was never sent, it's not in Ctrl+V, it's nowhere.

PromptRecovery sits next to the clock and keeps what you type in AI apps.
Next time it happens, press **Ctrl+Alt+V**, find the prompt and press **Enter**: it's pasted back into the app you were in.

## What it does

- **Splits prompts on its own.** A prompt is everything you wrote in a field until it was emptied (because you sent it, cut it or deleted it)
  or until you replaced the whole text. It's not a keystroke log: it's the list of texts you actually wrote.
- **Keeps versions.** Wrote, deleted half, rewrote? Every step is saved, and you move between them with **Alt+← / Alt+→**.
  If you held backspace until everything was gone, it suggests the text from before you started deleting.
- **No duplicates.** Switched sessions and came back to an old draft? It continues the same item.
- **Keeps your Ctrl+C.** Text, images and files, in a separate tab, for much longer than Win+V.
- **Pastes it back.** Enter pastes into the app you were in. Shift+Enter just copies. You can edit or select a part first.
- **Searches everything**, accent-insensitive, with the match highlighted.
- **Shows where it came from.** Each item has the app's icon, taken from its installed `.exe`. When the prompt was written in a browser tab
  or a terminal, you get the service's logo (Claude, ChatGPT, Gemini, Lovable, Claude Code…) and "via Chrome", "via Terminal".

## Where it reads

| | |
|---|---|
| **Apps** | Claude, ChatGPT, Codex, Cursor, Windsurf, VS Code, Antigravity, Kiro, Trae, Zed, Perplexity, Copilot, LM Studio… |
| **Browsers** | Only tabs with Claude, ChatGPT, Gemini, Lovable, Bolt, v0, Replit, AI Studio, Perplexity and others in the title |
| **Terminals** | Only the input box of Claude Code and similar CLIs (the text between the two `────` lines) |
| **Clipboard** | Text, images and files (their paths) |

The list is yours: add or remove apps in Settings.

## Privacy

An app that reads what you type has to earn your trust. So:

- **Everything stays on your PC.** No server, no account, no telemetry, no auto-update. The interface loads from inside the `.exe`, no CDN.
- **Encrypted.** History lives in `%LOCALAPPDATA%\PromptRecovery\store.dat`, compressed and encrypted with your Windows account (DPAPI).
  Another user on the PC, or someone who copies the file, can't read it.
- **Not a keylogger.** It doesn't record keystrokes. It reads the text of the focused field through Windows accessibility (UI Automation), and only in the apps on the list.
- **Skips secrets.** Password fields, and fields named like password, token, key, card, 2FA code and so on, are skipped.
  Copies from password managers (which mark themselves as "exclude from history") too.
- **Clears on shutdown.** By default, like Win+V: when the PC shuts down or restarts, everything except what you pinned is erased.
- **Pause in one click.** The "Recording" button at the top stops capture right away.

## Shortcuts

| Key | What it does |
|---|---|
| **Ctrl+Alt+V** | Opens from anywhere (or Win+Shift+V, if it's free on your PC) |
| **Type** | Search |
| **↑ ↓** | Pick an item |
| **Enter** | Paste into the app you were in |
| **Shift+Enter** | Copy only |
| **Alt+← / Alt+→** | Previous / next version |
| **Ctrl+P** | Pin (survives shutdown) |
| **Del** | Delete the item |
| **Ctrl+1 / Ctrl+2** or **Ctrl+Tab** | Prompts / Copied |
| **Esc** | Clears the search, then closes |

<table>
  <tr>
    <td><img src="docs/search.png" alt="Search with the match highlighted"></td>
    <td><img src="docs/clips.png" alt="Copied tab with text, a link, an image and files"></td>
  </tr>
  <tr>
    <td><img src="docs/light.png" alt="Light theme"></td>
    <td><img src="docs/settings.png" alt="Settings"></td>
  </tr>
</table>

## Install

Download `PromptRecovery.exe` from **[promptrecovery.vercel.app](https://promptrecovery.vercel.app)** and open it.
There's no need to build anything or install .NET: it's all inside the file.

- It installs itself for your user, without admin rights, in `%LOCALAPPDATA%\Programs\PromptRecovery`,
  adds itself to the Start menu and starts with Windows.
- The `.exe` isn't code-signed yet, so Windows may say it protected your PC: click **More info**, then **Run anyway**.
  The site shows the file's SHA-256 if you want to check it.
- WebView2 ships with Windows 11. On Windows 10, install the [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) if it asks.
- To update, download the new version and open it. It replaces the old one and keeps your history.
- To remove it, go to Settings → Apps → Installed apps → PromptRecovery. It asks whether to delete your history too.

It lives in the tray icon next to the clock. Click it or press Ctrl+Alt+V to open.

## Advanced settings

In Settings, **Apps, browsers and terminals** opens `settings.json`. Save it and it applies right away.

| Field | What it does | Default |
|---|---|---|
| `Apps` | Process names (without `.exe`) it reads | AI apps list |
| `Browsers` | Browsers | Chrome, Edge, Firefox, Brave, Arc… |
| `BrowserTitleKeywords` | Words that must appear in the tab title | Claude, ChatGPT, Gemini… |
| `CaptureAllBrowserTabs` | `true` reads any tab | `false` |
| `Terminals` | Terminals where it looks for the Claude Code box | Windows Terminal, PowerShell, WezTerm… |
| `MinChars` | Minimum length to become a prompt | `20` |
| `CaptureClipboard` | Save Ctrl+C | `true` |
| `WipeOnShutdown` | Clear on shutdown (except pinned) | `true` |
| `Theme` | `dark` or `light` | `dark` |
| `MaxPrompts` / `MaxClips` / `MaxImages` | History limits | `3000` / `1500` / `80` |
| `Debug` | Writes a `debug.log` of what it read, **without the text** | `false` |

## Build

Requires the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).

```powershell
.\publish.ps1
```

You get `release\PromptRecovery.exe`: one self-contained file (about 66 MB) with .NET and the interface inside.
The script runs the tests on it and copies it to `site\download\`, ready to deploy.

Opened with a double-click, that `.exe` installs itself (see `Install.cs`). Started with any option,
or from a normal `dotnet build` in `bin\`, it just runs where it is.

### Website and download

`site/` is the landing page at [promptrecovery.vercel.app](https://promptrecovery.vercel.app), plain HTML with no build step.
To publish a new version:

```powershell
.\publish.ps1
cd site
vercel deploy --prod
```

The page reads the version, size and SHA-256 from `site\download\latest.json`, which `publish.ps1` writes.
The promo videos come from `promo/` (see its README).

### Code layout

| File | What's in it |
|---|---|
| `Capture.cs` | Reads the focused field (UI Automation) every 400 ms, only in listed apps, and the Claude Code box in terminals |
| `Store.cs` | Splits into prompts and versions, keeps the clipboard, saves encrypted |
| `TrayApp.cs` | Tray icon, global shortcut, clipboard, pasting into the previous app |
| `Install.cs` | Installs itself per user on first run, Start menu, Settings > Apps entry, uninstall |
| `MainForm.cs` | Window that hosts the interface (WebView2) and talks to it through messages; serves app icons |
| `ui/` | The interface: plain HTML, CSS and JS, no build step. Embedded in the `.exe` |
| `Brand.cs` | The app icon, drawn in code |
| `SelfTest.cs` | Tests for prompt splitting, terminal reading and encryption |

### Tests and demo mode

```powershell
# logic tests (exit code = number of failures)
.\dist\PromptRecovery.exe --selftest result.txt

# sample data in a separate folder, never touching your real history
$env:PROMPTRECOVERY_HOME = "$env:TEMP\pr-demo"
.\dist\PromptRecovery.exe --seed-demo
.\dist\PromptRecovery.exe --paused
```

| Option | What it does |
|---|---|
| `--tray` | Starts hidden, in the tray only (this is how it starts with Windows) |
| `--paused` | Starts with capture paused |
| `--selftest <file>` | Runs the tests |
| `--seed-demo` | Creates sample prompts and copies |
| `--shot <file.png> [js]` | Opens, runs the JS and saves a screenshot of the window (makes the images in this README) |
| `--make-icon <folder>` | Writes `app.ico` and `logo.png` |
| `--uninstall [--quiet]` | Removes the app (what Settings > Apps runs) |
| `PROMPTRECOVERY_HOME` | Environment variable that changes the data folder |
| `PROMPTRECOVERY_INSTALL_DIR` | Installs to another folder under test names, to try the installer without touching a real install |

## Known limits

- Windows only.
- Reads apps that expose their text through Windows accessibility. The listed apps do; an app that doesn't is left out (its Ctrl+C is still saved).
- In terminals, it understands the Claude Code box and CLIs that draw their box the same way. A plain shell prompt isn't saved.
- If the target app runs as administrator and PromptRecovery doesn't, Windows blocks pasting into it. Use Shift+Enter and paste with Ctrl+V.

## License

Free to use, at home or at work. The code is under the [MIT license with the Commons Clause](LICENSE):
you can read it, change it and share it, but you can't sell it, or sell a service built on it.
Because of that one condition it's source-available rather than open source in the OSI sense.

## Credits

Fonts [Funnel Sans and Funnel Display](https://fonts.google.com/specimen/Funnel+Sans) and [Geist Mono](https://vercel.com/font) (SIL Open Font License).
Icons [Remix Icon](https://remixicon.com).
AI service logos: [Lobe Icons](https://github.com/lobehub/lobe-icons) (MIT) and [Simple Icons](https://simpleicons.org) (CC0), in `ui/brands/`.
Trademarks belong to their owners and are shown only to identify which app each prompt came from.

Made by [Coleoni](https://coleoni.com).
