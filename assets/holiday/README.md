# Christmas Edition 2026 assets

Used only from 1 Dec 2026 to 6 Jan 2027 (`src/Holiday.cs`); removed with the rest of the edition in January.

| File | Use |
|---|---|
| `natal-source.png` | The Santa-hat V, cleaned (opaque alpha, no stray pixels, trimmed), 1024 px. Source of the icons. |
| `icon-natal.ico` | Window, taskbar, tray and `.exe` icon (16 to 256 px). |
| `icon-natal-256.png` | The header logo. |
| `bell-start.wav`, `bell-stop.wav` | Sleigh-bell sound cues for Start and Stop (synthesized, mono 44.1 kHz 16-bit, peak -6 dBFS). |

Regenerate from the original art (the ChatGPT image with the hat):

```powershell
uv run --with pillow --with numpy python -I assets/holiday/make-holiday-assets.py <raw.png> assets/holiday
```
