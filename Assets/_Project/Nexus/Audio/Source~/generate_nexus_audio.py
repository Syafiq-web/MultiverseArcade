"""Generator audio prosedural Nexus (SPK-002) berbasis Python standard library.
Menghasilkan 11 SFX mono dan 2 loop ambience (drone stereo, sealed mono)
berkarakter kristal, batu, udara, dan gema halus pada 44,1 kHz 16-bit PCM.
"""

import math
import os
import random
import struct
import wave

SAMPLE_RATE = 44100
PEAK_DBFS = -3.0
PEAK_AMP = 10 ** (PEAK_DBFS / 20.0)  # ~0.7079

OUT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))


def remove_dc_and_normalize(samples, peak=PEAK_AMP):
    if not samples:
        return samples
    mean = sum(samples) / len(samples)
    centered = [s - mean for s in samples]
    max_val = max(max(abs(s) for s in centered), 1e-6)
    scale = peak / max_val
    return [s * scale for s in centered]


def apply_fades(samples, fade_in_ms=4.0, fade_out_ms=12.0):
    n = len(samples)
    fi = min(n // 4, int(SAMPLE_RATE * fade_in_ms / 1000.0))
    fo = min(n // 2, int(SAMPLE_RATE * fade_out_ms / 1000.0))
    out = list(samples)
    for i in range(fi):
        t = i / max(1, fi)
        out[i] *= 0.5 * (1.0 - math.cos(math.pi * t))
    for i in range(fo):
        t = i / max(1, fo)
        out[n - 1 - i] *= 0.5 * (1.0 - math.cos(math.pi * t))
    return out


def add_subtle_reverb(samples, delays_ms=(23.0, 41.0, 67.0), decay=0.22):
    out = list(samples)
    n = len(out)
    for idx, d_ms in enumerate(delays_ms):
        d = int(SAMPLE_RATE * d_ms / 1000.0)
        g = decay * (0.72 ** idx)
        for i in range(d, n):
            out[i] += samples[i - d] * g
    return out


def save_wav_mono(filename, samples):
    path = os.path.join(OUT_DIR, filename)
    samples = remove_dc_and_normalize(samples)
    with wave.open(path, "w") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SAMPLE_RATE)
        buf = bytearray()
        for s in samples:
            v = max(-32767, min(32767, int(round(s * 32767.0))))
            buf.extend(struct.pack("<h", v))
        wf.writeframes(bytes(buf))
    size_kb = os.path.getsize(path) / 1024.0
    print(f"{filename}: {len(samples)/SAMPLE_RATE:.3f}s, {size_kb:.1f} KB (mono)")


def save_wav_stereo(filename, left, right):
    path = os.path.join(OUT_DIR, filename)
    mean_l = sum(left) / len(left)
    mean_r = sum(right) / len(right)
    cl = [s - mean_l for s in left]
    cr = [s - mean_r for s in right]
    max_val = max(max(abs(s) for s in cl), max(abs(s) for s in cr), 1e-6)
    scale = PEAK_AMP / max_val
    with wave.open(path, "w") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SAMPLE_RATE)
        buf = bytearray()
        for l_s, r_s in zip(cl, cr):
            vl = max(-32767, min(32767, int(round(l_s * scale * 32767.0))))
            vr = max(-32767, min(32767, int(round(r_s * scale * 32767.0))))
            buf.extend(struct.pack("<hh", vl, vr))
        wf.writeframes(bytes(buf))
    size_kb = os.path.getsize(path) / 1024.0
    print(f"{filename}: {len(left)/SAMPLE_RATE:.3f}s, {size_kb:.1f} KB (stereo)")


def filtered_noise(n, alpha=0.12):
    """Low-pass filtered noise untuk tekstur udara dan batu."""
    out = []
    lp = 0.0
    for _ in range(n):
        w = random.uniform(-1.0, 1.0)
        lp = lp + alpha * (w - lp)
        out.append(lp)
    return out


def gen_dive():
    """Hembusan udara menurun 0,8 s + nada kristal halus."""
    dur = 0.80
    n = int(SAMPLE_RATE * dur)
    noise = filtered_noise(n, 0.14)
    out = []
    phase = 0.0
    lp = 0.0
    for i in range(n):
        t = i / n
        # Sapuan frekuensi kristal turun lembut dari 420 Hz ke 110 Hz
        freq = 420.0 * ((110.0 / 420.0) ** (t ** 0.85))
        phase += 2.0 * math.pi * freq / SAMPLE_RATE
        lp = lp + (0.04 + 0.18 * (1.0 - t)) * (noise[i] - lp)
        env = math.sin(math.pi * min(1.0, t * 1.1)) * math.exp(-1.8 * t)
        sig = (lp * 1.4 + 0.35 * math.sin(phase) + 0.12 * math.sin(phase * 2.0)) * env
        out.append(sig)
    return apply_fades(add_subtle_reverb(out, (29.0, 53.0), 0.25), 5.0, 40.0)


def gen_blink():
    """Kilau kristal pendek 0,15 s."""
    dur = 0.15
    n = int(SAMPLE_RATE * dur)
    out = []
    for i in range(n):
        t = i / SAMPLE_RATE
        env = math.exp(-26.0 * t)
        sig = (
            math.sin(2.0 * math.pi * 1318.5 * t) * 0.55
            + math.sin(2.0 * math.pi * 1975.5 * t) * 0.32
            + math.sin(2.0 * math.pi * 2637.0 * t) * 0.18
        ) * env
        out.append(sig)
    return apply_fades(out, 3.0, 15.0)


def gen_land():
    """Hentakan lembut di batu + denting kristal tipis (0,28 s)."""
    dur = 0.28
    n = int(SAMPLE_RATE * dur)
    noise = filtered_noise(n, 0.22)
    out = []
    phase = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        freq = 135.0 * math.exp(-6.0 * t) + 55.0
        phase += 2.0 * math.pi * freq / SAMPLE_RATE
        thud = (math.sin(phase) * 0.7 + noise[i] * 0.6) * math.exp(-18.0 * t)
        chime = (
            math.sin(2.0 * math.pi * 1174.66 * t) * 0.18
            + math.sin(2.0 * math.pi * 1760.0 * t) * 0.10
        ) * math.exp(-14.0 * t)
        out.append(thud + chime)
    return apply_fades(add_subtle_reverb(out, (19.0, 37.0), 0.18), 3.0, 20.0)


def gen_reward():
    """Gong kristal rendah, hangat (1,15 s)."""
    dur = 1.15
    n = int(SAMPLE_RATE * dur)
    out = []
    partials = [(220.0, 0.55, 2.4), (330.0, 0.35, 2.8), (440.0, 0.28, 3.2), (659.25, 0.18, 4.0), (880.0, 0.10, 5.0)]
    for i in range(n):
        t = i / SAMPLE_RATE
        sig = 0.0
        for f, amp, dec in partials:
            sig += math.sin(2.0 * math.pi * f * t) * amp * math.exp(-dec * t)
        out.append(sig)
    return apply_fades(add_subtle_reverb(out, (31.0, 59.0), 0.25), 5.0, 60.0)


def gen_shard():
    """Denting sangat pendek <= 120 ms dengan attack lembut agar enak diulang 14x."""
    dur = 0.11
    n = int(SAMPLE_RATE * dur)
    out = []
    for i in range(n):
        t = i / SAMPLE_RATE
        env = math.exp(-28.0 * t)
        sig = (
            math.sin(2.0 * math.pi * 1046.5 * t) * 0.6
            + math.sin(2.0 * math.pi * 1567.98 * t) * 0.3
            + math.sin(2.0 * math.pi * 2093.0 * t) * 0.12
        ) * env
        out.append(sig)
    return apply_fades(out, 4.5, 16.0)


def gen_purchase():
    """Dua nada naik, cerah bertema kristal (0,32 s)."""
    dur = 0.32
    n = int(SAMPLE_RATE * dur)
    split = int(SAMPLE_RATE * 0.11)
    out = []
    for i in range(n):
        t = i / SAMPLE_RATE
        if i < split:
            lt = t
            f1, f2 = 587.33, 1174.66
            env = math.exp(-14.0 * lt)
        else:
            lt = (i - split) / SAMPLE_RATE
            f1, f2 = 880.0, 1760.0
            env = math.exp(-10.0 * lt)
        sig = (math.sin(2.0 * math.pi * f1 * lt) * 0.65 + math.sin(2.0 * math.pi * f2 * lt) * 0.28) * env
        out.append(sig)
    return apply_fades(add_subtle_reverb(out, (21.0,), 0.16), 4.0, 25.0)


def gen_denied():
    """Ketukan batu tumpul, tidak kasar (0,18 s)."""
    dur = 0.18
    n = int(SAMPLE_RATE * dur)
    noise = filtered_noise(n, 0.10)
    out = []
    phase = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        freq = 160.0 * math.exp(-5.0 * t) + 75.0
        phase += 2.0 * math.pi * freq / SAMPLE_RATE
        env = math.exp(-20.0 * t)
        sig = (math.sin(phase) * 0.75 + noise[i] * 0.35) * env
        out.append(sig)
    return apply_fades(out, 4.0, 20.0)


def gen_equip():
    """Klik logam/kain kecil (0,10 s)."""
    dur = 0.10
    n = int(SAMPLE_RATE * dur)
    noise = filtered_noise(n, 0.30)
    out = []
    for i in range(n):
        t = i / SAMPLE_RATE
        env = math.exp(-38.0 * t)
        sig = (math.sin(2.0 * math.pi * 820.0 * t) * 0.55 + noise[i] * 0.45) * env
        out.append(sig)
    return apply_fades(out, 3.0, 12.0)


def gen_panel(ascending=True):
    """Geser kaca sangat halus naik/turun (0,22 s)."""
    dur = 0.22
    n = int(SAMPLE_RATE * dur)
    noise = filtered_noise(n, 0.18)
    out = []
    phase = 0.0
    f_start, f_end = (440.0, 740.0) if ascending else (740.0, 400.0)
    for i in range(n):
        t = i / n
        freq = f_start + (f_end - f_start) * (t * (2.0 - t))
        phase += 2.0 * math.pi * freq / SAMPLE_RATE
        env = math.sin(math.pi * t) * math.exp(-2.2 * t)
        sig = (math.sin(phase) * 0.6 + noise[i] * 0.25) * env
        out.append(sig)
    return apply_fades(out, 4.0, 20.0)


def gen_quickjump():
    """Hembusan melingkar singkat (0,24 s)."""
    dur = 0.24
    n = int(SAMPLE_RATE * dur)
    noise = filtered_noise(n, 0.20)
    out = []
    phase = 0.0
    for i in range(n):
        t = i / n
        freq = 360.0 + 180.0 * math.sin(math.pi * t)
        phase += 2.0 * math.pi * freq / SAMPLE_RATE
        env = math.sin(math.pi * t)
        sig = (math.sin(phase) * 0.45 + noise[i] * 0.65) * env
        out.append(sig)
    return apply_fades(add_subtle_reverb(out, (19.0,), 0.15), 4.0, 20.0)


def gen_seamless_loop(dur, freqs_with_amps, noise_amp=0.05):
    """Loop mulus: seluruh frekuensi merupakan kelipatan bulat 1/dur, ditambah noise ter-crossfade."""
    n = int(SAMPLE_RATE * dur)
    # Crossfade noise sepanjang 0,5 detik agar sambungan benar-benar tanpa klik
    xfade = int(SAMPLE_RATE * 0.5)
    raw_noise = filtered_noise(n + xfade, 0.04)
    loop_noise = list(raw_noise[:n])
    for i in range(xfade):
        w = i / xfade
        loop_noise[i] = raw_noise[i] * w + raw_noise[n + i] * (1.0 - w)

    out = []
    for i in range(n):
        t = i / SAMPLE_RATE
        sig = loop_noise[i] * noise_amp
        for f, amp in freqs_with_amps:
            # Bulatkan frekuensi ke kelipatan 1/dur agar fase akhir == fase awal (0)
            k = max(1, round(f * dur))
            exact_f = k / dur
            sig += math.sin(2.0 * math.pi * exact_f * t) * amp
        out.append(sig)
    return out


def gen_drone():
    """Dengung gelap dan tenang 24 detik stereo, loop mulus."""
    dur = 24.0
    base_freqs = [(55.0, 0.50), (82.5, 0.28), (110.0, 0.22), (165.0, 0.12), (220.0, 0.06)]
    left = gen_seamless_loop(dur, base_freqs, noise_amp=0.045)
    # Kanal kanan sedikit bergeser harmonik kelipatan bulat untuk ruang stereo tanpa memutus loop
    right_freqs = [(55.0, 0.48), (82.5 + 1.0 / dur, 0.28), (110.0 - 1.0 / dur, 0.22), (165.0, 0.12), (220.0 + 2.0 / dur, 0.06)]
    right = gen_seamless_loop(dur, right_freqs, noise_amp=0.045)
    return left, right


def gen_sealed():
    """Dengung dingin rendah 6 detik mono, loop mulus."""
    dur = 6.0
    freqs = [(65.0, 0.55), (97.5, 0.25), (130.0, 0.14), (260.0, 0.05)]
    return gen_seamless_loop(dur, freqs, noise_amp=0.06)


def main():
    random.seed(42)
    os.makedirs(OUT_DIR, exist_ok=True)
    save_wav_mono("sfx_nexus_dive.wav", gen_dive())
    save_wav_mono("sfx_nexus_blink.wav", gen_blink())
    save_wav_mono("sfx_nexus_land.wav", gen_land())
    save_wav_mono("sfx_nexus_reward.wav", gen_reward())
    save_wav_mono("sfx_nexus_shard.wav", gen_shard())
    save_wav_mono("sfx_nexus_purchase.wav", gen_purchase())
    save_wav_mono("sfx_nexus_denied.wav", gen_denied())
    save_wav_mono("sfx_nexus_equip.wav", gen_equip())
    save_wav_mono("sfx_nexus_panel_open.wav", gen_panel(True))
    save_wav_mono("sfx_nexus_panel_close.wav", gen_panel(False))
    save_wav_mono("sfx_nexus_quickjump.wav", gen_quickjump())
    dl, dr = gen_drone()
    save_wav_stereo("amb_nexus_drone.wav", dl, dr)
    save_wav_mono("amb_portal_sealed.wav", gen_sealed())


if __name__ == "__main__":
    main()
