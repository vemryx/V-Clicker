"""Makes the Christmas 2026 edition assets (see README.md here).

    uv run --with pillow --with numpy python -I assets/holiday/make-holiday-assets.py <raw.png> <outdir>

<raw.png> is the Santa-hat V art. Writes natal-source.png (cleaned), icon-natal-256.png, icon-natal.ico and two
synthesized sleigh-bell cues, bell-start.wav and bell-stop.wav (no third-party samples).
"""
import sys
import wave
from pathlib import Path

import numpy as np
from PIL import Image

ICO_SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]
RATE = 44100


def clean(raw: Image.Image) -> Image.Image:
    """Snaps near-opaque alpha to opaque and stray near-transparent pixels to transparent, then trims."""
    im = raw.convert("RGBA")
    rgba = np.array(im)
    alpha = rgba[:, :, 3]
    alpha[alpha >= 250] = 255
    alpha[alpha <= 8] = 0
    rgba[alpha == 0, :3] = 0
    im = Image.fromarray(rgba, "RGBA")
    return im.crop(im.getchannel("A").getbbox())


def square(art: Image.Image, side: int, fill: float) -> Image.Image:
    """The art centred on a transparent square, its longer side at `fill` of the square (like assets/icon-256.png)."""
    scale = side * fill / max(art.size)
    w, h = max(1, round(art.width * scale)), max(1, round(art.height * scale))
    canvas = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    canvas.alpha_composite(art.resize((w, h), Image.LANCZOS), ((side - w) // 2, (side - h) // 2))
    return canvas


def bell(path: Path, pitch: float, strikes: int, length_ms: int) -> None:
    """A sleigh bell: a few strikes, each a sum of inharmonic partials with a fast attack and exponential decay."""
    n = int(RATE * length_ms / 1000)
    t = np.arange(n) / RATE
    rng = np.random.default_rng(2026)
    out = np.zeros(n)
    partials = [(2637.0, 1.0), (3951.0, 0.6), (5274.0, 0.4), (7040.0, 0.25)]
    for k in range(strikes):
        start = k * 0.025
        local = t - start
        on = local >= 0
        env = np.where(on, np.minimum(local / 0.002, 1.0) * np.exp(-np.clip(local, 0, None) / 0.045), 0.0)
        tone = sum(a * np.sin(2 * np.pi * f * pitch * local + k) for f, a in partials)
        noise = rng.standard_normal(n)
        noise = np.convolve(noise, np.ones(4) / 4, mode="same")  # a soft, high rattle on the attack
        rattle = noise * np.where(on, np.exp(-np.clip(local, 0, None) / 0.006), 0.0) * 0.35
        out += (tone + rattle) * env * (0.85 ** k)
    fade = int(RATE * 0.005)
    out[-fade:] *= np.linspace(1, 0, fade)
    out *= (10 ** (-6 / 20)) / np.max(np.abs(out))  # peak at -6 dBFS
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes((out * 32767).astype("<i2").tobytes())


def main(raw_path: str, out_dir: str) -> None:
    out = Path(out_dir)
    art = clean(Image.open(raw_path))
    square(art, 1024, 0.99).save(out / "natal-source.png", optimize=True)
    big = square(art, 256, 0.99)
    big.save(out / "icon-natal-256.png", optimize=True)
    big.save(out / "icon-natal.ico", sizes=[(s, s) for s in ICO_SIZES],
             append_images=[square(art, s, 0.99) for s in ICO_SIZES if s != 256])
    bell(out / "bell-start.wav", 1.0, 3, 180)
    bell(out / "bell-stop.wav", 0.75, 2, 200)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
