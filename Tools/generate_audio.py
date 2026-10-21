"""
Synthesizes Echo Run's sound effects and adaptive music into WAV files (original, no third-party audio).

    python Tools/generate_audio.py

Writes Assets/Audio/Sfx/<Name>.wav (one per AudioManager Sfx enum value) and Assets/Audio/Music/<Layer>.wav
(Pad, Bass, Drums, Arp: equal-length seamless loops at 100 BPM that AudioManager mixes by run intensity).
Style: "neon synth" - clean electronic blips, soft zaps, shimmering chimes. Deterministic (fixed seed).
Needs numpy and scipy.
"""
import os
import wave

import numpy as np
from scipy.signal import butter, lfilter, sosfilt

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
SFX_DIR = os.path.join(ROOT, "Assets", "Audio", "Sfx")
MUSIC_DIR = os.path.join(ROOT, "Assets", "Audio", "Music")
rng = np.random.default_rng(7)


# ---------------------------------------------------------------- building blocks

def t_axis(seconds):
    return np.arange(int(seconds * SR)) / SR


def note(name):
    """'A4' -> Hz."""
    names = {"C": -9, "C#": -8, "D": -7, "D#": -6, "E": -5, "F": -4, "F#": -3, "G": -2, "G#": -1, "A": 0, "A#": 1, "B": 2}
    pitch, octave = name[:-1], int(name[-1])
    return 440.0 * 2 ** ((names[pitch] + 12 * (octave - 4)) / 12)


def phase_of(freq, seconds):
    """Phase for a constant or per-sample frequency (array), so glides stay continuous."""
    n = int(seconds * SR)
    f = np.broadcast_to(np.asarray(freq, dtype=float), (n,)) if np.ndim(freq) == 0 else np.asarray(freq, dtype=float)[:n]
    return 2 * np.pi * np.cumsum(f) / SR


def sine(freq, seconds):
    return np.sin(phase_of(freq, seconds))


def saw(freq, seconds, harmonics=24):
    p = phase_of(freq, seconds)
    out = np.zeros_like(p)
    fmax = np.max(np.atleast_1d(freq))
    for k in range(1, harmonics + 1):
        if k * fmax > SR * 0.45:
            break
        out += np.sin(k * p) / k
    return out * 0.6


def square(freq, seconds, harmonics=15):
    p = phase_of(freq, seconds)
    out = np.zeros_like(p)
    fmax = np.max(np.atleast_1d(freq))
    for k in range(1, harmonics + 1, 2):
        if k * fmax > SR * 0.45:
            break
        out += np.sin(k * p) / k
    return out * 0.8


def noise(seconds):
    return rng.uniform(-1, 1, int(seconds * SR))


def env(n, attack, decay, sustain=0.0, release=0.0, hold=0.0):
    """Linear attack, exponential decay towards sustain, optional hold and exponential release."""
    t = np.arange(n) / SR
    e = np.where(t < attack, t / max(attack, 1e-6), 1.0)
    after = np.clip(t - attack - hold, 0, None)
    e = np.where(t >= attack + hold, sustain + (1 - sustain) * np.exp(-after / max(decay, 1e-6)), e)
    if release > 0:
        tail = int(release * SR)
        if tail < n:
            e[-tail:] *= np.exp(-np.linspace(0, 5, tail))
    return e


def lowpass(x, cutoff, order=2):
    sos = butter(order, min(cutoff, SR * 0.45), "low", fs=SR, output="sos")
    return sosfilt(sos, x)


def highpass(x, cutoff, order=2):
    sos = butter(order, cutoff, "high", fs=SR, output="sos")
    return sosfilt(sos, x)


def bandpass(x, low, high, order=2):
    sos = butter(order, [low, min(high, SR * 0.45)], "band", fs=SR, output="sos")
    return sosfilt(sos, x)


def sweep_filter(x, start, end, kind="low", steps=48):
    """Time-varying filter by crossfading blocks filtered at stepped cutoffs."""
    out = np.zeros_like(x)
    edges = np.linspace(0, len(x), steps + 1).astype(int)
    for i in range(steps):
        a, b = edges[i], edges[i + 1]
        cutoff = start * (end / start) ** (i / max(steps - 1, 1))
        filtered = lowpass(x, cutoff) if kind == "low" else bandpass(x, cutoff * 0.7, cutoff * 1.4)
        out[a:b] = filtered[a:b]
    return out


def pad_to(x, seconds):
    n = int(seconds * SR)
    return np.pad(x, (0, max(0, n - len(x))))[:n]


def mix_at(buffer, x, start_seconds, gain=1.0):
    s = int(start_seconds * SR)
    end = min(len(buffer), s + len(x))
    buffer[s:end] += gain * x[: end - s]


def delay(x, seconds, feedback, mix, taps=6, lp=None):
    out = x.copy()
    d = int(seconds * SR)
    echo = x.copy()
    for i in range(1, taps + 1):
        echo = np.pad(echo, (d, 0))[: len(x)] * feedback
        if lp:
            echo = lowpass(echo, lp)
        out += mix * echo
    return out


def reverb(x, mix=0.3, size=1.0, tail_seconds=1.2):
    """Small Schroeder reverb (4 combs + 2 allpasses)."""
    x = np.pad(x, (0, int(tail_seconds * SR)))
    wet = np.zeros_like(x)
    for ms, g in ((29.7, 0.80), (37.1, 0.78), (41.1, 0.76), (43.7, 0.74)):
        d = int(ms * size * SR / 1000)
        a = np.zeros(d + 1)
        a[0], a[d] = 1.0, -g
        wet += lfilter([1.0], a, x)
    for ms, g in ((5.0, 0.7), (1.7, 0.7)):
        d = int(ms * SR / 1000)
        b = np.zeros(d + 1)
        b[0], b[d] = -g, 1.0
        a = np.zeros(d + 1)
        a[0], a[d] = 1.0, -g
        wet = lfilter(b, a, wet)
    wet = lowpass(wet, 6000) * 0.25
    return (1 - mix) * x + mix * wet


def bell(freq, seconds, decay=0.35):
    """Glassy bell: fundamental plus an inharmonic partial."""
    n = int(seconds * SR)
    e = env(n, 0.002, decay)
    e2 = env(n, 0.002, decay * 0.4)
    return (sine(freq, seconds) * e + 0.35 * sine(freq * 2.76, seconds) * e2 + 0.12 * sine(freq * 5.4, seconds) * e2 * e2)


def chime(freqs, spacing, seconds, decay=0.25):
    out = np.zeros(int(seconds * SR))
    for i, f in enumerate(freqs):
        n = out[int(i * spacing * SR):]
        tone = sine(f, len(n) / SR) + 0.3 * sine(2 * f, len(n) / SR) + 0.12 * sine(3 * f, len(n) / SR)
        mix_at(out, tone * env(len(n), 0.002, decay), i * spacing)
    return out


def normalize(x, peak=0.89):
    m = np.max(np.abs(x))
    return x if m < 1e-9 else x * (peak / m)


def fade_edges(x, fade_in=0.002, fade_out=0.02):
    x = x.copy()
    a, b = int(fade_in * SR), int(fade_out * SR)
    if a:
        x[:a] *= np.linspace(0, 1, a)
    if b:
        x[-b:] *= np.linspace(1, 0, b)
    return x


def write(path, x):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    data = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


# ---------------------------------------------------------------- sound effects (names match AudioManager.Sfx)

def sfx_tap():
    s = 0.09
    f = np.linspace(1250, 900, int(s * SR))
    x = sine(f, s) * env(int(s * SR), 0.001, 0.025) + 0.15 * highpass(noise(s), 4000) * env(int(s * SR), 0.0005, 0.004)
    return x


def sfx_cell():
    x = chime([note("E6"), note("B6")], 0.045, 0.5, decay=0.16)
    return reverb(x, mix=0.18, tail_seconds=0.4)


def sfx_echo_collect():
    # "Your echo sounds like you": the pickup chime, lower, darker, delayed and ghostly.
    x = chime([note("E6") * 0.75, note("B6") * 0.75], 0.06, 0.6, decay=0.2)
    x = x + 0.5 * chime([note("E6") * 0.75 * 1.006, note("B6") * 0.75 * 1.006], 0.06, 0.6, decay=0.2)  # chorus
    x = lowpass(x, 2600)
    x = np.pad(x, (int(0.06 * SR), 0))
    x = delay(np.pad(x, (0, int(0.6 * SR))), 0.11, 0.55, 0.8, taps=5, lp=2200)
    return reverb(x, mix=0.5, size=1.4, tail_seconds=0.8)


def sfx_tick():
    s = 0.12
    n = int(s * SR)
    return (sine(880, s) + 0.18 * square(880, s, 7)) * env(n, 0.001, 0.035)


def sfx_echo_arrive():
    s = 1.3
    n = int(s * SR)
    whoosh = sweep_filter(noise(s), 250, 3200, kind="band") * env(n, 0.55, 0.25, release=0.1, hold=0.05)
    boom_t = 0.6
    boom = sine(np.linspace(85, 42, int(boom_t * SR)), boom_t) * env(int(boom_t * SR), 0.004, 0.22)
    out = 0.55 * whoosh
    mix_at(out, boom, 0.55, 1.0)
    shimmer = chime([note("A5"), note("E6")], 0.03, 0.7, decay=0.3) * 0.25
    mix_at(out, shimmer, 0.55)
    return reverb(out, mix=0.35, size=1.3, tail_seconds=0.6)


def sfx_death():
    s = 1.1
    n = int(s * SR)
    boom = sine(np.geomspace(95, 32, n), s) * env(n, 0.002, 0.35)
    crunch = lowpass(noise(s), 1800) * env(n, 0.001, 0.12)
    fall_t = 0.55
    fall = np.tanh(2.5 * saw(np.geomspace(700, 70, int(fall_t * SR)), fall_t)) * env(int(fall_t * SR), 0.002, 0.25)
    out = boom + 0.5 * crunch
    mix_at(out, 0.35 * lowpass(fall, 3000), 0.0)
    return reverb(out, mix=0.3, size=1.5, tail_seconds=0.8)


def sfx_shield_gain():
    x = np.zeros(int(0.9 * SR))
    for i, name in enumerate(["C6", "E6", "G6", "C7"]):
        mix_at(x, bell(note(name), 0.6, decay=0.25), i * 0.045, 0.6)
    return reverb(x, mix=0.3, tail_seconds=0.6)


def sfx_shield_break():
    s = 0.7
    n = int(s * SR)
    out = highpass(noise(s), 3000) * env(n, 0.0005, 0.06) * 0.6
    for _ in range(14):
        f = rng.uniform(2600, 6500)
        at = rng.uniform(0, 0.22)
        ping = sine(f, 0.25) * env(int(0.25 * SR), 0.0005, 0.05)
        mix_at(out, ping, at, 0.25)
    thud = sine(np.geomspace(140, 60, int(0.3 * SR)), 0.3) * env(int(0.3 * SR), 0.002, 0.08)
    mix_at(out, thud, 0.0, 0.8)
    return reverb(out, mix=0.25, tail_seconds=0.5)


def sfx_new_best():
    x = np.zeros(int(1.6 * SR))
    for i, name in enumerate(["C5", "E5", "G5", "C6", "E6"]):
        tone = saw(note(name), 0.5, 10) * env(int(0.5 * SR), 0.003, 0.18)
        mix_at(x, lowpass(tone, 4000), i * 0.07, 0.35)
    chord = sum(bell(note(nm), 1.2, decay=0.6) for nm in ["C6", "E6", "G6"])
    mix_at(x, chord, 0.35, 0.35)
    return reverb(x, mix=0.3, tail_seconds=0.8)


def sfx_unlock():
    x = np.zeros(int(1.2 * SR))
    for i, name in enumerate(["G5", "D6", "G6", "B6", "D7"]):
        mix_at(x, bell(note(name), 0.8, decay=0.35), i * 0.06 + rng.uniform(0, 0.01), 0.4)
    return reverb(x, mix=0.4, size=1.2, tail_seconds=0.8)


def sfx_go():
    s = 0.4
    n = int(s * SR)
    a = (sine(note("A5"), s) + 0.2 * square(note("A5"), s, 7)) * env(n, 0.001, 0.05)
    b = (sine(note("E6"), s) + 0.2 * square(note("E6"), s, 7)) * env(n, 0.001, 0.12)
    out = np.zeros(int(0.5 * SR))
    mix_at(out, a, 0.0, 0.6)
    mix_at(out, b, 0.07, 0.8)
    return reverb(out, mix=0.2, tail_seconds=0.3)


def sfx_orb_spawn():
    return reverb(bell(note("G6"), 0.5, decay=0.2) * 0.5, mix=0.45, size=1.2, tail_seconds=0.6)


def sfx_freeze():
    s = 0.9
    n = int(s * SR)
    crackle = np.zeros(n)
    for _ in range(40):
        at = int(rng.uniform(0, 0.45) * SR)
        crackle[at:at + 40] += rng.uniform(-1, 1, len(crackle[at:at + 40])) * np.exp(-np.arange(len(crackle[at:at + 40])) / 8)
    crackle = highpass(crackle, 3500)
    glide = sine(np.geomspace(3200, 1500, n), s) * env(n, 0.005, 0.25) * 0.4
    glide += 0.5 * sine(np.geomspace(3200, 1500, n) * 1.5, s) * env(n, 0.005, 0.15) * 0.4
    return reverb(0.7 * crackle + glide, mix=0.35, size=1.1, tail_seconds=0.6)


def sfx_ghost():
    s = 1.0
    n = int(s * SR)
    breath = sweep_filter(noise(s), 700, 2600, kind="band") * env(n, 0.25, 0.3, release=0.3) * 0.5
    vib = 1 + 0.006 * np.sin(2 * np.pi * 5.5 * np.arange(n) / SR)
    pad = (sine(note("A5") * vib, s) + 0.7 * sine(note("E6") * vib, s)) * env(n, 0.12, 0.4, release=0.3) * 0.35
    return reverb(breath + pad, mix=0.55, size=1.5, tail_seconds=0.9)


def sfx_magnet():
    s = 0.6
    n = int(s * SR)
    f = np.geomspace(180, 620, n)
    wob = 0.55 + 0.45 * np.sin(2 * np.pi * 22 * np.arange(n) / SR)
    x = lowpass(saw(f, s, 12), 2200) * wob * env(n, 0.01, 0.3, release=0.08)
    return reverb(x, mix=0.2, tail_seconds=0.3)


def sfx_double():
    out = np.zeros(int(0.6 * SR))
    for i, name in enumerate(["G6", "D7", "G7"]):
        blip = (square(note(name), 0.2, 9) * 0.5 + sine(note(name), 0.2)) * env(int(0.2 * SR), 0.001, 0.06)
        mix_at(out, blip, i * 0.055, 0.45)
    return reverb(out, mix=0.2, tail_seconds=0.3)


def sfx_ally():
    out = np.zeros(int(0.9 * SR))
    for i, name in enumerate(["C5", "E5", "G5", "C6"]):
        tone = lowpass(saw(note(name), 0.6, 12), 2400) * env(int(0.6 * SR), 0.004, 0.22)
        mix_at(out, tone, i * 0.06, 0.4)
    return reverb(out, mix=0.3, tail_seconds=0.5)


def sfx_slow_time():
    s = 0.95
    n = int(s * SR)
    bend = np.linspace(1.0, 0.55, n) ** 1.5
    chord = sum(lowpass(saw(note(nm) * bend, s, 12), 2000) for nm in ["A4", "C5", "E5"]) / 3
    x = chord * env(n, 0.01, 0.5, release=0.15)
    x += 0.3 * sweep_filter(noise(s), 2400, 300) * env(n, 0.05, 0.4)
    return reverb(x, mix=0.3, size=1.3, tail_seconds=0.5)


SFX = {
    "Tap": sfx_tap,
    "Cell": sfx_cell,
    "EchoCollect": sfx_echo_collect,
    "Tick": sfx_tick,
    "EchoArrive": sfx_echo_arrive,
    "Death": sfx_death,
    "ShieldGain": sfx_shield_gain,
    "ShieldBreak": sfx_shield_break,
    "NewBest": sfx_new_best,
    "Unlock": sfx_unlock,
    "Go": sfx_go,
    "OrbSpawn": sfx_orb_spawn,
    "Freeze": sfx_freeze,
    "Ghost": sfx_ghost,
    "Magnet": sfx_magnet,
    "ScoreDouble": sfx_double,
    "Ally": sfx_ally,
    "SlowTime": sfx_slow_time,
}

# ---------------------------------------------------------------- adaptive music (100 BPM, 8 bars, A minor)

BPM = 100
BEAT = 60 / BPM
BARS = 8
LOOP = BARS * 4 * BEAT
LOOP_N = int(round(LOOP * SR))
CHORDS = [  # two bars each: Am - F - C - G
    ["A3", "C4", "E4", "A4"],
    ["F3", "A3", "C4", "F4"],
    ["C4", "E4", "G4", "C5"],
    ["G3", "B3", "D4", "G4"],
]
ROOTS = ["A2", "F2", "C3", "G2"]


def wrap_mix(buffer, x, start_seconds, gain=1.0):
    """Mixes into a loop buffer, wrapping tails around to the start so the loop is seamless."""
    s = int(round(start_seconds * SR)) % LOOP_N
    for i in range(0, len(x), LOOP_N):
        chunk = x[i:i + LOOP_N]
        idx = (np.arange(len(chunk)) + s + i) % LOOP_N
        np.add.at(buffer, idx, gain * chunk)


def music_pad():
    out = np.zeros(LOOP_N)
    length = 2 * 4 * BEAT
    for c, chord in enumerate(CHORDS):
        n = int((length + 1.0) * SR)
        e = env(n, 0.45, 9.0, sustain=0.85, release=1.2)
        tone = np.zeros(n)
        for nm in chord:
            f = note(nm)
            tone += saw(f * 1.004, n / SR, 16) + saw(f * 0.996, n / SR, 16)
        tone = lowpass(tone, 1100) * e
        wrap_mix(out, tone, c * length, 0.25)
    return normalize(out, 0.8)


def music_bass():
    out = np.zeros(LOOP_N)
    step = BEAT / 2
    for bar in range(BARS):
        root = note(ROOTS[bar // 2])
        for k in range(8):
            f = root * (2 if k % 2 == 1 else 1)
            dur = step * 0.95
            n = int(dur * SR)
            tone = lowpass(saw(f, dur, 14), 650) * env(n, 0.003, 0.16) + 0.6 * sine(f, dur) * env(n, 0.003, 0.2)
            wrap_mix(out, fade_edges(tone, 0.002, 0.01), (bar * 8 + k) * step, 0.5)
    return normalize(out, 0.8)


def music_drums():
    out = np.zeros(LOOP_N)
    kick_n = int(0.28 * SR)
    kick = sine(np.geomspace(125, 44, kick_n), 0.28) * env(kick_n, 0.001, 0.12)
    snare_n = int(0.22 * SR)
    snare = (bandpass(noise(0.22), 900, 6000) * env(snare_n, 0.001, 0.07) * 0.7
             + sine(185, 0.22) * env(snare_n, 0.001, 0.05) * 0.5)
    snare = reverb(snare, mix=0.25, tail_seconds=0.3)
    hat_n = int(0.05 * SR)
    hat = highpass(noise(0.05), 7000) * env(hat_n, 0.0005, 0.012)
    for beat in range(BARS * 4):
        t = beat * BEAT
        wrap_mix(out, kick, t, 0.9)
        if beat % 4 in (1, 3):
            wrap_mix(out, snare, t, 0.55)
        wrap_mix(out, hat, t + BEAT / 2, 0.25)
    return normalize(out, 0.85)


def music_arp():
    out = np.zeros(LOOP_N)
    step = BEAT / 4
    dry = np.zeros(LOOP_N)
    for bar in range(BARS):
        chord = [note(nm) * 2 for nm in CHORDS[bar // 2]]
        pattern = chord + [f * 2 for f in chord[:2]] + chord[2:][::-1]
        for k in range(16):
            f = pattern[k % len(pattern)]
            dur = step * 0.9
            n = int(dur * SR)
            tone = lowpass(square(f, dur, 9) * 0.6 + saw(f, dur, 9) * 0.4, 3200) * env(n, 0.002, 0.07)
            wrap_mix(dry, fade_edges(tone, 0.001, 0.005), (bar * 16 + k) * step, 0.3)
    # Dotted-eighth echo, wrapped so the loop stays seamless.
    d = int(round(BEAT * 0.75 * SR))
    out += dry
    tap = dry.copy()
    for _ in range(4):
        tap = lowpass(np.roll(tap, d), 2500) * 0.45
        out += tap
    return normalize(out, 0.8)


MUSIC = {"Pad": music_pad, "Bass": music_bass, "Drums": music_drums, "Arp": music_arp}


def main():
    for name, make in SFX.items():
        x = fade_edges(normalize(make()), 0.001, 0.03)
        write(os.path.join(SFX_DIR, name + ".wav"), x)
        print("sfx  ", name, "%.2fs" % (len(x) / SR))
    for name, make in MUSIC.items():
        x = make()
        assert len(x) == LOOP_N
        write(os.path.join(MUSIC_DIR, name + ".wav"), x)
        print("music", name, "%.2fs" % (len(x) / SR))


if __name__ == "__main__":
    main()
