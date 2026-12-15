"""Membuat ulang audio Lompat Awan yang perlu diolah.

Folder Source~ diabaikan Unity (akhiran ~), jadi skrip dan bahan mentah ini tidak ikut ke build.

1. Suara pantul (sfx_sky_bounce_1..3): bahan Kenney impactSoft_medium_000..002 hanya berisi dentuman
   bass sekitar 75 Hz yang hilang di speaker laptop. Dentuman itu dipertahankan di bawah, lalu ditumpuk
   lapisan "boing" sintetis (nada sinus yang naik 230 -> 520 Hz) supaya injakan awan tetap terdengar
   di speaker kecil. Tiap varian nadanya sedikit berbeda agar pantulan beruntun tidak terdengar seragam.
2. Musik latar: --music <file asli dari OpenGameArt> menurunkan volume 8 dB. Jalankan sekali pada
   file asli, bukan pada file di SkyJump/, karena setiap kali dijalankan volumenya turun lagi.

Pakai: python make_sky_audio.py [--music up_in_the_sky.ogg]
Butuh: numpy, soundfile.
"""
import argparse
from pathlib import Path

import numpy as np
import soundfile as sf

HERE = Path(__file__).parent
OUT = HERE.parent / "SkyJump"
SR = 44100
PEAK = 10 ** (-1 / 20)          # -1 dBFS, sama dengan SFX Kenney lain di game ini
MUSIC_GAIN = 10 ** (-8 / 20)


def boing(pitch: float) -> np.ndarray:
    dur = 0.17
    t = np.arange(int(SR * dur)) / SR
    # Nada naik eksponensial: memberi kesan "memantul ke atas", sesuai Nimbo yang terlontar.
    f = 230 * pitch * (520 / 230) ** (t / dur)
    phase = 2 * np.pi * np.cumsum(f) / SR
    tone = np.sin(phase) + 0.35 * np.sin(2 * phase) + 0.12 * np.sin(3 * phase)
    env = np.minimum(t / 0.004, 1) * np.exp(-t / 0.05)
    # Hembusan pendek di awal: tekstur "puff" awan yang lembut.
    rng = np.random.default_rng(int(pitch * 1000))
    puff = np.convolve(rng.standard_normal(len(t)), np.ones(12) / 12, "same") * np.exp(-t / 0.012)
    return tone * env + 0.5 * puff


def load_mono(path: Path) -> np.ndarray:
    d, sr = sf.read(path)
    d = d if d.ndim == 1 else d.mean(axis=1)
    assert sr == SR, f"{path.name}: sample rate {sr}, diharapkan {SR}"
    return d


def make_bounces() -> None:
    for i, pitch in enumerate((1.0, 1.09, 0.94)):
        thud = load_mono(HERE / f"impactSoft_medium_00{i}.ogg")
        b = boing(pitch)
        mix = np.zeros(max(len(thud), len(b)))
        mix[: len(thud)] += 0.45 * thud
        mix[: len(b)] += b
        mix *= PEAK / np.abs(mix).max()
        sf.write(OUT / f"sfx_sky_bounce_{i + 1}.ogg", mix, SR, format="OGG", subtype="VORBIS")


def make_music(src: Path) -> None:
    # Ditulis per potongan: libsndfile gagal diam-diam kalau lagu 3 menit ditulis sekaligus ke Vorbis.
    info = sf.info(src)
    with sf.SoundFile(OUT / "bgm_sky_up_in_the_sky.ogg", "w", info.samplerate, info.channels,
                      format="OGG", subtype="VORBIS") as out:
        for block in sf.blocks(src, blocksize=65536):
            out.write(block * MUSIC_GAIN)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--music", type=Path)
    a = ap.parse_args()
    make_bounces()
    if a.music:
        make_music(a.music)
