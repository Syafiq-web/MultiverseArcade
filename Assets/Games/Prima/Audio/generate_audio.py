import wave
import struct
import math
import random
import os

SAMPLE_RATE = 44100

def save_wav(filepath, samples):
    with wave.open(filepath, 'w') as wav_file:
        wav_file.setnchannels(1) # Mono
        wav_file.setsampwidth(2) # 16-bit
        wav_file.setframerate(SAMPLE_RATE)
        max_val = max(max(abs(s) for s in samples), 0.001)
        scaling = 0.88 / max_val
        frames = bytearray()
        for s in samples:
            val = int(s * scaling * 32767.0)
            val = max(-32767, min(32767, val))
            frames.extend(struct.pack('<h', val))
        wav_file.writeframes(frames)
    print(f"Generated: {filepath} ({len(samples)/SAMPLE_RATE:.2f}s)")

output_dir = os.path.dirname(os.path.abspath(__file__))
os.makedirs(output_dir, exist_ok=True)

# 1. Door Bell: Gentle, pleasant two-tone chime (G5 -> C6)
def gen_door_bell():
    dur = 0.75
    total = int(SAMPLE_RATE * dur)
    samples = []
    p1 = 0.0
    p2 = 0.0
    f1 = 784.0 # G5
    f2 = 1046.5 # C6
    for i in range(total):
        t = i / SAMPLE_RATE
        sig = 0.0
        # Tone 1
        if t < 0.6:
            env1 = math.exp(-6.0 * t)
            p1 += 2.0 * math.pi * f1 / SAMPLE_RATE
            sig += (math.sin(p1) + 0.25 * math.sin(2.0 * p1)) * env1
        # Tone 2 (starts slightly delayed at 0.15s)
        if t >= 0.15:
            t2 = t - 0.15
            env2 = math.exp(-5.0 * t2)
            p2 += 2.0 * math.pi * f2 / SAMPLE_RATE
            sig += (math.sin(p2) + 0.3 * math.sin(2.0 * p2)) * env2
        samples.append(sig)
    return samples

# 2. Coin Earn: Classic double sparkle chime
def gen_coin_earn():
    dur = 0.35
    total = int(SAMPLE_RATE * dur)
    samples = []
    p = 0.0
    for i in range(total):
        t = i / SAMPLE_RATE
        if t < 0.1:
            freq = 987.77 # B5
            env = math.exp(-8.0 * t)
        else:
            t2 = t - 0.1
            freq = 1318.51 # E6
            env = math.exp(-7.0 * t2)
        p += 2.0 * math.pi * freq / SAMPLE_RATE
        sig = math.sin(p) + 0.2 * math.sin(2.0 * p) + 0.1 * math.sin(3.0 * p)
        samples.append(sig * env)
    return samples

# 3. Food Ready: Kitchen service bell "Ding!"
def gen_food_ready():
    dur = 0.8
    total = int(SAMPLE_RATE * dur)
    samples = []
    p1, p2, p3 = 0.0, 0.0, 0.0
    # Resonant metallic spectrum: fundamental + high inharmonic overtones
    f1 = 1568.0 # G6
    f2 = 3136.0 # G7
    f3 = 4700.0
    for i in range(total):
        t = i / SAMPLE_RATE
        env1 = math.exp(-3.5 * t)
        env2 = math.exp(-6.0 * t)
        env3 = math.exp(-10.0 * t)
        p1 += 2.0 * math.pi * f1 / SAMPLE_RATE
        p2 += 2.0 * math.pi * f2 / SAMPLE_RATE
        p3 += 2.0 * math.pi * f3 / SAMPLE_RATE
        sig = math.sin(p1) * env1 + 0.4 * math.sin(p2) * env2 + 0.15 * math.sin(p3) * env3
        samples.append(sig)
    return samples

# 4. Order Take: Pen scratch / Paper flip sound
def gen_order_take():
    dur = 0.22
    total = int(SAMPLE_RATE * dur)
    samples = []
    phase = 0.0
    for i in range(total):
        t = i / total
        noise = (random.random() * 2.0 - 1.0)
        freq = 600.0 + 800.0 * math.sin(t * math.pi)
        phase += 2.0 * math.pi * freq / SAMPLE_RATE
        env = math.sin(t * math.pi)
        sig = (math.sin(phase) * 0.4 + noise * 0.6) * env
        samples.append(sig)
    return samples

# 5. Dish Clean: Ceramic clatter / squeak clean
def gen_dish_clean():
    dur = 0.32
    total = int(SAMPLE_RATE * dur)
    samples = []
    p = 0.0
    for i in range(total):
        t = i / total
        freq = 1200.0 + 400.0 * math.sin(t * 12.0)
        p += 2.0 * math.pi * freq / SAMPLE_RATE
        env = math.exp(-4.0 * t)
        noise = (random.random() * 2.0 - 1.0) * 0.15
        sig = (math.sin(p) + noise) * env
        samples.append(sig)
    return samples

# 6. Angry Leave: Disappointed buzz / sigh
def gen_angry_leave():
    dur = 0.45
    total = int(SAMPLE_RATE * dur)
    samples = []
    p = 0.0
    for i in range(total):
        t = i / total
        freq = 280.0 - 120.0 * t # Pitch drop
        p += 2.0 * math.pi * freq / SAMPLE_RATE
        env = (1.0 - t) * (0.8 + 0.2 * math.sin(2.0 * math.pi * 15.0 * (i / SAMPLE_RATE)))
        sig = (math.sin(p) + 0.4 * math.sin(2.0 * p) + 0.3 * math.sin(3.0 * p)) * env
        samples.append(sig)
    return samples

# 7. BGM: Cozy Cafe Bistro Lounge (cheerful bouncy bass + chord melody loop ~8 bars, ~8.0s)
def gen_bgm_cozy_bistro():
    bpm = 116.0
    beat_dur = 60.0 / bpm
    total_beats = 16 # 4 bars in 4/4
    dur = total_beats * beat_dur
    total_samples = int(SAMPLE_RATE * dur)
    samples = [0.0] * total_samples
    
    # Chord progression: C - Am - Dm - G (cozy classic progression)
    chords = [
        [261.63, 329.63, 392.00], # C (C4, E4, G4)
        [220.00, 261.63, 329.63], # Am (A3, C4, E4)
        [293.66, 349.23, 440.00], # Dm (D4, F4, A4)
        [246.94, 293.66, 392.00], # G (B3, D4, G4)
    ]
    bass_notes = [130.81, 110.00, 146.83, 98.00] # C3, A2, D3, G2
    
    for beat in range(total_beats):
        chord_idx = (beat // 4) % len(chords)
        start_t = beat * beat_dur
        start_idx = int(start_t * SAMPLE_RATE)
        
        # Bass on beat 1 and 3 of each bar
        if beat % 2 == 0:
            b_freq = bass_notes[chord_idx]
            b_dur = beat_dur * 0.9
            b_samples = int(b_dur * SAMPLE_RATE)
            p = 0.0
            for i in range(b_samples):
                idx = start_idx + i
                if idx >= total_samples: break
                t = i / SAMPLE_RATE
                env = math.exp(-4.5 * t)
                p += 2.0 * math.pi * b_freq / SAMPLE_RATE
                sig = (math.sin(p) + 0.3 * math.sin(2.0 * p)) * env * 0.45
                samples[idx] += sig
                
        # Acoustic piano chord pulse on upbeat (2 and 4)
        if beat % 2 == 1:
            chord = chords[chord_idx]
            c_dur = beat_dur * 0.7
            c_samples = int(c_dur * SAMPLE_RATE)
            for freq in chord:
                p = 0.0
                for i in range(c_samples):
                    idx = start_idx + i
                    if idx >= total_samples: break
                    t = i / SAMPLE_RATE
                    env = math.exp(-6.0 * t)
                    p += 2.0 * math.pi * freq / SAMPLE_RATE
                    sig = (math.sin(p) + 0.2 * math.sin(2.0 * p)) * env * 0.22
                    samples[idx] += sig
                    
        # Snappy finger-click / light shaker on backbeats
        if beat % 2 == 1:
            n_dur = 0.04
            n_samples = int(n_dur * SAMPLE_RATE)
            for i in range(n_samples):
                idx = start_idx + i
                if idx >= total_samples: break
                t = i / n_samples
                env = (1.0 - t) * (1.0 - t)
                noise = (random.random() * 2.0 - 1.0) * env * 0.15
                samples[idx] += noise

    # Light bell melody over top
    melody_notes = [523.25, 587.33, 659.25, 783.99, 659.25, 523.25, 440.00, 493.88]
    for m_i, m_note in enumerate(melody_notes):
        m_start = m_i * (2.0 * beat_dur)
        m_idx = int(m_start * SAMPLE_RATE)
        m_dur = beat_dur * 1.5
        m_samples = int(m_dur * SAMPLE_RATE)
        p = 0.0
        for i in range(m_samples):
            idx = m_idx + i
            if idx >= total_samples: break
            t = i / SAMPLE_RATE
            env = math.exp(-3.5 * t)
            p += 2.0 * math.pi * m_note / SAMPLE_RATE
            sig = (math.sin(p) + 0.3 * math.sin(2.0 * p)) * env * 0.28
            samples[idx] += sig

    return samples

# 8. Level Win Fanfare: Bright major arpeggio (C5 -> E5 -> G5 -> C6 chord)
def gen_level_win():
    dur = 1.6
    total = int(SAMPLE_RATE * dur)
    samples = [0.0] * total
    notes = [
        (0.00, 523.25, 0.45), # C5
        (0.14, 659.25, 0.45), # E5
        (0.28, 783.99, 0.50), # G5
        (0.44, 1046.50, 1.10), # C6
        (0.44, 659.25, 1.00),  # E5 harmony
        (0.44, 783.99, 1.00),  # G5 harmony
    ]
    for start_t, freq, n_dur in notes:
        start_i = int(start_t * SAMPLE_RATE)
        n_samples = int(n_dur * SAMPLE_RATE)
        p = 0.0
        for i in range(n_samples):
            idx = start_i + i
            if idx >= total: break
            t = i / SAMPLE_RATE
            env = math.exp(-2.8 * t) * min(1.0, t / 0.015)
            p += 2.0 * math.pi * freq / SAMPLE_RATE
            sig = (math.sin(p) + 0.35 * math.sin(2.0 * p) + 0.15 * math.sin(3.0 * p)) * env * 0.35
            samples[idx] += sig
    return samples

# 9. Level Lose: Gentle descending trombone-like triad (G4 -> Eb4 -> C4)
def gen_level_lose():
    dur = 1.2
    total = int(SAMPLE_RATE * dur)
    samples = [0.0] * total
    notes = [
        (0.00, 392.00, 0.35),
        (0.32, 311.13, 0.35),
        (0.64, 261.63, 0.55),
    ]
    for start_t, freq, n_dur in notes:
        start_i = int(start_t * SAMPLE_RATE)
        n_samples = int(n_dur * SAMPLE_RATE)
        p = 0.0
        for i in range(n_samples):
            idx = start_i + i
            if idx >= total: break
            t = i / SAMPLE_RATE
            env = math.exp(-3.2 * t)
            p += 2.0 * math.pi * freq / SAMPLE_RATE
            sig = (math.sin(p) + 0.3 * math.sin(2.0 * p)) * env * 0.5
            samples[idx] += sig
    return samples

# 10. Score Up: Crisp ascending chime (E6 -> A6)
def gen_score_up():
    dur = 0.38
    total = int(SAMPLE_RATE * dur)
    samples = [0.0] * total
    for start_t, freq, n_dur in [(0.0, 1318.51, 0.22), (0.09, 1760.00, 0.28)]:
        start_i = int(start_t * SAMPLE_RATE)
        n_samples = int(n_dur * SAMPLE_RATE)
        p = 0.0
        for i in range(n_samples):
            idx = start_i + i
            if idx >= total: break
            t = i / SAMPLE_RATE
            env = math.exp(-7.5 * t)
            p += 2.0 * math.pi * freq / SAMPLE_RATE
            samples[idx] += (math.sin(p) + 0.25 * math.sin(2.0 * p)) * env * 0.5
    return samples

if __name__ == "__main__":
    save_wav(os.path.join(output_dir, "sfx_door_bell.wav"), gen_door_bell())
    save_wav(os.path.join(output_dir, "sfx_coin_earn.wav"), gen_coin_earn())
    save_wav(os.path.join(output_dir, "sfx_food_ready.wav"), gen_food_ready())
    save_wav(os.path.join(output_dir, "sfx_order_take.wav"), gen_order_take())
    save_wav(os.path.join(output_dir, "sfx_dish_clean.wav"), gen_dish_clean())
    save_wav(os.path.join(output_dir, "sfx_angry_leave.wav"), gen_angry_leave())
    save_wav(os.path.join(output_dir, "bgm_cozy_bistro.wav"), gen_bgm_cozy_bistro())
    save_wav(os.path.join(output_dir, "sfx_level_win.wav"), gen_level_win())
    save_wav(os.path.join(output_dir, "sfx_level_lose.wav"), gen_level_lose())
    save_wav(os.path.join(output_dir, "sfx_score_up.wav"), gen_score_up())
    print("All Restaurant Rush audio assets generated successfully!")
