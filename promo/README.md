# Promo videos

Two 29-second motion videos made from the real interface (`../ui`), fed with made-up sample data
(`mock.js`, the same as `Demo.cs`). No real history ever shows up in them.

| File | Size | For |
|---|---|---|
| `out/promptrecovery-wide.mp4` | 1920×1080 | Website, README, YouTube, X, LinkedIn |
| `out/promptrecovery-tall.mp4` | 1080×1920 | Reels, TikTok, Shorts, Stories |

## The cut

| Time | Caption | On screen |
|---|---|---|
| 0–3.5 | 20 minutes on one prompt. | A long prompt types itself, the clock runs to 19:48 |
| 3.7–6.3 | One chat switch later… Gone. | The chat switches and comes back empty, the box shakes |
| 6.5–8.4 | Press Ctrl+Alt+V. | The three keys press, the window springs out of them |
| 8.6–10.9 | It kept every word. | The camera pushes into the saved prompt |
| 11.0–13.6 | Every version, too. | Alt+← rewinds to the first line, Alt+→ comes back |
| 13.8–16.5 | Enter pastes it back. | Enter, the window closes, the text lands back in the chat |
| 16.7–19.3 | Search all of it. | "webhook" typed, the match highlighted |
| 19.4–22.1 | Plus everything you copy. | Copied tab: code, a link, a screenshot of a flow sketch, files |
| 22.3–25.0 | Private by design. | Three privacy points |
| 25.1–29 | End card | Logo, "Win+V for your prompts.", the download address, "Free and open source" |

The ground is plain graphite (#131416), the same as the app. Layout rules: in the wide video the caption always sits on the left and the action on the right; in the tall one
the caption is on top and nothing important goes below y = 1500, where Reels and TikTok draw their buttons.
The app is always framed so its text reads at about 25 px or more.

## Render

Requires Node and Chrome or Edge.

```powershell
cd promo
npm install
node render.mjs wide
node render.mjs tall
```

`node render.mjs wide --stills 3,10.8` saves single frames to check a change quickly.
`node render.mjs wide --fps 2` renders a rough cut in seconds, good for a contact sheet.
`node render.mjs wide --serve` prints a link that plays the video live in a browser.

## Change it

Everything is in `stage.html`:

- **Text:** the `cap(...)` lines: start, end, words. `{word}` is red, `[word]` is blue, `/` breaks the line.
- **Timing:** each scene has its times in seconds; `window.DURATION` is the total.
- **Camera:** `V.detail`, `V.versions`… are parts of the app (in its own pixels) and `camTo(...)` moves between them.
- **What happens in the app:** the `at(...)` lines (keys, search, tabs).

The videos have no sound, so platforms can add their own music.
