"""
Generates the placeholder audio for Ocean Secrets (all synthesized, so there is no licence to worry about).
Run:  PYTHONPATH=E:/pylibs python Tools/GenerateAudio.py
Output: Assets/OceanSecrets/Audio/{Music,Ambient,SFX}/<name>.wav   (22.05 kHz, 16 bit, mono)
Replace any file with a real recording of the same name to upgrade it (see Tools/AudioSources.md).
"""
import os, wave
import numpy as np

SR = 22050
rng = np.random.default_rng(7)
OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "OceanSecrets", "Audio")

def t(sec): return np.arange(int(sec * SR)) / SR
def sine(f, sec, ph=0.0): return np.sin(2 * np.pi * f * t(sec) + ph)
def noise(sec): return rng.standard_normal(int(sec * SR))

def fft_filter(x, lo=None, hi=None):
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR)
    m = np.ones_like(f)
    if lo: m *= 1.0 / (1.0 + (lo / np.maximum(f, 1e-3)) ** 4)
    if hi: m *= 1.0 / (1.0 + (f / hi) ** 4)
    return np.fft.irfft(X * m, len(x))

def lowpass(x, hi): return fft_filter(x, None, hi)
def highpass(x, lo): return fft_filter(x, lo, None)
def bandpass(x, lo, hi): return fft_filter(x, lo, hi)

def env(n, a=0.01, d=0.1, s=0.7, r=0.2):
    e = np.ones(n) * s
    a_n, d_n, r_n = int(a * SR), int(d * SR), int(r * SR)
    if a_n: e[:a_n] = np.linspace(0, 1, a_n)
    if d_n: e[a_n:a_n + d_n] = np.linspace(1, s, min(d_n, n - a_n))[:max(0, n - a_n)]
    if r_n and r_n < n: e[-r_n:] = e[-r_n] * np.linspace(1, 0, r_n)
    return e

def decay(sec, tau): return np.exp(-t(sec) / tau)
def norm(x, peak=0.85): return x / (np.max(np.abs(x)) + 1e-9) * peak

def loopify(x, fade=0.6):
    """x is longer than the loop by `fade` seconds; fold the tail onto the head so it loops without a click."""
    f = int(fade * SR); n = len(x) - f
    w = np.linspace(0, 1, f)
    out = x[:n].copy()
    out[:f] = out[:f] * w + x[n:] * (1 - w)
    return out

def save(folder, name, x):
    d = os.path.join(OUT, folder); os.makedirs(d, exist_ok=True)
    x = np.clip(x, -1, 1)
    with wave.open(os.path.join(d, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype("<i2").tobytes())
    print(folder, name, round(len(x) / SR, 1), "s")

def mix(parts, n=None):
    n = n or max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts: out[:len(p)] += p[:n]
    return out

def place(out, sound, at):
    i = int(at * SR)
    if i >= len(out): return
    j = min(len(out), i + len(sound)); out[i:j] += sound[:j - i]

def note(f, sec, vol=1.0, a=0.05, r=0.5, bright=0.3):
    n = int(sec * SR); x = sine(f, sec) + bright * sine(2 * f, sec) * 0.5 + bright * 0.3 * sine(3 * f, sec)
    return x * env(n, a, 0.05, 0.8, r) * vol

def bell(f, sec, vol=1.0):
    x = sine(f, sec) + 0.4 * sine(f * 2.76, sec) + 0.25 * sine(f * 5.4, sec)
    return x * decay(sec, sec / 4) * vol

def note_hz(n): return 440.0 * 2 ** ((n - 69) / 12)

# ============================================================ MUSIC (24 s loops)
def pad(freqs, sec, vol=0.3, wob=0.1):
    out = np.zeros(int(sec * SR))
    for k, f in enumerate(freqs):
        detune = 1 + 0.002 * (k - len(freqs) / 2)
        out += vol * np.sin(2 * np.pi * f * detune * t(sec) + 0.3 * np.sin(2 * np.pi * wob * t(sec) + k))
    return out

def music(kind):
    L = 24.0; n = int((L + 1) * SR); x = np.zeros(n)
    if kind == "menu":      # calm, mysterious
        chords = [[57, 60, 64, 71], [53, 57, 60, 67], [55, 59, 62, 69], [52, 55, 59, 66]]
        for i, c in enumerate(chords):
            seg = pad([note_hz(m) for m in c], 7.5, 0.18) * env(int(7.5 * SR), 2.0, 0.1, 0.9, 2.5)
            place(x, seg, i * 6.0)
        for i, m in enumerate([81, 76, 79, 74, 84, 79, 76, 72]):
            place(x, bell(note_hz(m), 3.0, 0.18), 1.5 + i * 3.0)
    elif kind == "explore":  # soft hum + gentle notes
        x += 0.25 * sine(55, L + 1) * (0.8 + 0.2 * sine(0.125, L + 1)) + 0.12 * sine(82.5, L + 1)
        x += 0.1 * lowpass(noise(L + 1), 400)
        chords = [[50, 57, 62], [48, 55, 60], [53, 60, 65], [47, 54, 59]]
        for i, c in enumerate(chords):
            seg = pad([note_hz(m) for m in c], 7.0, 0.1) * env(int(7.0 * SR), 2.5, 0.1, 0.9, 2.5)
            place(x, seg, i * 6.0)
        for at, m in [(2.0, 74), (7.5, 77), (12.0, 72), (17.0, 79), (21.0, 74)]:
            place(x, bell(note_hz(m), 3.5, 0.12), at)
    elif kind == "tense":    # dark ambient, no melody
        x += 0.3 * sine(41.2, L + 1) * (0.6 + 0.4 * sine(0.25, L + 1))
        x += 0.18 * sine(43.65, L + 1) + 0.12 * sine(61.7, L + 1) * (0.5 + 0.5 * sine(0.0833, L + 1))
        x += 0.22 * lowpass(noise(L + 1), 220) * (0.5 + 0.5 * sine(0.125, L + 1))
        for at in (3.0, 11.0, 19.0):
            sw = highpass(noise(3.0), 2500) * decay(3.0, 0.9) * 0.06
            place(x, sw, at)
        pulse = (np.sin(2 * np.pi * 1.0 * t(L + 1)) > 0.97) * 1.0
        x += 0.2 * lowpass(noise(L + 1), 90) * np.convolve(pulse, np.hanning(2000), "same")
    elif kind == "repair":   # slightly tense, hopeful
        for i, c in enumerate([[45, 52, 57, 64], [48, 55, 60, 67], [43, 50, 55, 62], [52, 59, 64, 71]]):
            seg = pad([note_hz(m) for m in c], 7.0, 0.13) * env(int(7.0 * SR), 1.5, 0.1, 0.9, 2.0)
            place(x, seg, i * 6.0)
        beat = 0.5
        for k in range(int(L / beat)):
            place(x, sine(55, 0.25) * decay(0.25, 0.08) * 0.35, k * beat)
        for i, m in enumerate([69, 72, 76, 72, 71, 74, 79, 74]):
            place(x, bell(note_hz(m), 2.5, 0.14), 1.0 + i * 3.0)
    elif kind == "triumph":
        prog = [[48, 55, 60, 64], [53, 57, 60, 65], [55, 59, 62, 67], [48, 55, 60, 64]]
        for i, c in enumerate(prog):
            seg = pad([note_hz(m) for m in c], 7.0, 0.16) * env(int(7.0 * SR), 0.6, 0.1, 0.9, 1.5)
            place(x, seg, i * 6.0)
            for j, m in enumerate(c + [c[0] + 12, c[1] + 12, c[2] + 12, c[3] + 12]):
                place(x, bell(note_hz(m + 12), 1.6, 0.16), i * 6.0 + j * 0.75)
        for k in range(24):
            place(x, sine(65.4, 0.3) * decay(0.3, 0.1) * 0.3, k * 1.0)
    return norm(loopify(x, 1.0), 0.7)

# ============================================================ AMBIENT LOOPS (14 s)
def ambient(kind):
    L = 14.0; n = int((L + 1) * SR); x = np.zeros(n)
    tt = t(L + 1)
    if kind == "ocean":
        x += 0.35 * sine(48, L + 1) * (0.7 + 0.3 * sine(1 / 14 * 1, L + 1)) + 0.15 * sine(72, L + 1)
        x += 0.3 * lowpass(noise(L + 1), 350) * (0.6 + 0.4 * sine(1 / 7, L + 1))
        x += 0.04 * bandpass(noise(L + 1), 1500, 4000) * (0.5 + 0.5 * sine(1 / 14, L + 1))
    elif kind == "station":
        x += 0.35 * sine(50, L + 1) + 0.2 * sine(100, L + 1) + 0.1 * sine(150, L + 1) + 0.05 * sine(300, L + 1)
        x += 0.18 * bandpass(noise(L + 1), 300, 2500) * (0.8 + 0.2 * sine(1 / 7, L + 1))
    elif kind == "cave":
        x += 0.28 * lowpass(noise(L + 1), 500) * (0.4 + 0.6 * np.abs(sine(1 / 7, L + 1))) 
        x += 0.1 * bandpass(noise(L + 1), 600, 1300) * (0.5 + 0.5 * sine(1 / 14, L + 1 , 1.0))
        for at in (1.3, 4.9, 6.2, 9.8, 12.1):
            d = bell(1900 + rng.integers(-300, 300), 0.5, 0.25) * decay(0.5, 0.08)
            place(x, d, at); place(x, d * 0.4, at + 0.22); place(x, d * 0.2, at + 0.45)
    elif kind == "wreck":
        x += 0.22 * lowpass(noise(L + 1), 300) * (0.6 + 0.4 * sine(1 / 7, L + 1))
        x += 0.18 * sine(46, L + 1)
        for at, f in ((2.0, 160), (7.0, 120), (11.0, 200)):
            m = int(1.6 * SR); cr = sine(f * (1 + 0.2 * np.sin(2 * np.pi * 3 * t(1.6))), 1.6)
            cr += 0.6 * bandpass(noise(1.6), 500, 1500) * np.abs(sine(11, 1.6))
            place(x, cr * np.hanning(m) * 0.2, at)
    elif kind == "industrial":
        x += 0.3 * sine(60, L + 1) + 0.2 * sine(120, L + 1) + 0.12 * sine(180, L + 1) + 0.06 * sine(240, L + 1)
        x *= 0.85 + 0.15 * sine(2, L + 1)
        x += 0.1 * bandpass(noise(L + 1), 200, 1800)
        for k in range(36):       # bubbling pipes
            at = rng.uniform(0, L); f = rng.uniform(300, 900)
            b = sine(f * (1 + 2 * decay(0.08, 0.03)), 0.08) * decay(0.08, 0.03) * 0.12
            place(x, b, at)
    return norm(loopify(x, 1.0), 0.6)

# ============================================================ LOOPING SFX
def loops():
    d = {}
    L = 6.0
    x = 0.5 * bandpass(noise(L + 0.5), 150, 900) * (0.6 + 0.4 * sine(0.5, L + 0.5)); d["swim_loop"] = norm(loopify(x, 0.5), 0.35)
    x = 0.7 * bandpass(noise(L + 0.5), 200, 2600) * (0.7 + 0.3 * sine(1.0, L + 0.5)); d["swim_fast_loop"] = norm(loopify(x, 0.5), 0.5)
    x = np.zeros(int((L + 0.5) * SR))
    for k in range(40):
        at = rng.uniform(0, L); f = rng.uniform(500, 1400)
        place(x, sine(f * (1 + 1.5 * decay(0.07, 0.03)), 0.07) * decay(0.07, 0.025) * 0.5, at)
    d["bubbles_loop"] = norm(loopify(x, 0.5), 0.35)
    x = 0.4 * sine(100, L + 0.5) + 0.25 * sine(200, L + 0.5) + 0.1 * bandpass(noise(L + 0.5), 400, 2000)
    x *= 0.85 + 0.15 * sine(4, L + 0.5); d["machine_hum"] = norm(loopify(x, 0.5), 0.4)
    x = 0.8 * sine(35, L + 0.5) + 0.3 * sine(52.5, L + 0.5); x *= 0.7 + 0.3 * sine(0.5, L + 0.5); d["shark_hum"] = norm(loopify(x, 0.5), 0.6)
    siren = np.zeros(int((2.0 + 0.5) * SR))
    for k in range(4):
        siren += 0.0
    ph = 2 * np.pi * np.cumsum(660 + 330 * (np.sin(2 * np.pi * 1.0 * t(2.5)) > 0)) / SR
    d["alarm_loop"] = norm(loopify(np.sin(ph) * 0.6 + 0.2 * np.sin(2 * ph), 0.5), 0.5)
    return d

# ============================================================ ONE-SHOT SFX
def sfx():
    d = {}
    # heavy metal clunk
    s = np.zeros(int(1.2 * SR)); place(s, sine(70, 0.5) * decay(0.5, 0.12), 0); place(s, bandpass(noise(0.5), 300, 3000) * decay(0.5, 0.05) * 0.8, 0)
    place(s, bell(380, 0.8, 0.3) * decay(0.8, 0.2), 0.0); place(s, sine(55, 0.4) * decay(0.4, 0.1) * 0.7, 0.35); d["door_clunk"] = norm(s)
    # water rush in
    r = lowpass(noise(5.0), 2500) * np.linspace(0.2, 1, int(5.0 * SR)) * env(int(5.0 * SR), 0.5, 0.1, 0.9, 0.6); d["airlock_flood"] = norm(r, 0.7)
    # draining gurgle
    r = lowpass(noise(5.0), 1500) * np.linspace(1, 0.2, int(5.0 * SR)); g = np.zeros_like(r)
    for k in range(18): place(g, sine(rng.uniform(150, 350), 0.2) * decay(0.2, 0.07) * 0.4, rng.uniform(0, 4.5))
    d["airlock_drain"] = norm(r * 0.6 + g * 0.6 + 0.0, 0.7)
    # suit zip + click
    z = np.zeros(int(1.2 * SR)); zi = highpass(noise(0.7), 3000) * (np.sin(2 * np.pi * 45 * t(0.7)) > 0) * np.linspace(0.3, 1, int(0.7 * SR)); place(z, zi * 0.5, 0)
    place(z, bandpass(noise(0.05), 1200, 5000) * decay(0.05, 0.01) * 1.5, 0.85); place(z, bandpass(noise(0.05), 800, 4000) * decay(0.05, 0.01), 1.0); d["suit_change"] = norm(z)
    # sample ping + bubble pop
    p = np.zeros(int(1.0 * SR)); place(p, bell(1318, 0.8, 0.7), 0); place(p, bell(1760, 0.6, 0.3), 0.08)
    place(p, sine(900 * (1 + 2.5 * decay(0.08, 0.03)), 0.08) * decay(0.08, 0.03) * 0.6, 0.25); d["sample_collect"] = norm(p)
    c = bandpass(noise(0.08), 1500, 6000) * decay(0.08, 0.012) * 2 + sine(1100, 0.08) * decay(0.08, 0.02) * 0.3; d["item_pickup"] = norm(c, 0.6)
    # analyzer deposit: clunk + beep
    a = np.zeros(int(1.0 * SR)); place(a, sine(80, 0.4) * decay(0.4, 0.1) + bandpass(noise(0.4), 400, 3000) * decay(0.4, 0.05), 0)
    place(a, sine(1000, 0.12) * env(int(0.12 * SR), 0.005, 0.01, 0.8, 0.02) * 0.6, 0.45); place(a, sine(1000, 0.12) * env(int(0.12 * SR), 0.005, 0.01, 0.8, 0.02) * 0.6, 0.65); d["analyzer_deposit"] = norm(a)
    # power failure: crackle + boom + (alarm is a loop)
    pf = np.zeros(int(3.0 * SR)); cr = highpass(noise(1.0), 2000) * ((rng.random(int(1.0 * SR)) > 0.985) * 1.0); cr = np.convolve(cr, np.hanning(40), "same") * 8
    place(pf, cr, 0); place(pf, sine(40, 2.0) * decay(2.0, 0.5) * 1.2 + lowpass(noise(2.0), 200) * decay(2.0, 0.3), 0.9)
    place(pf, sine(220 * np.ones(1), 0.01)[:0], 0); d["power_failure"] = norm(pf)
    f = sine(1800, 0.04) * decay(0.04, 0.008) + bandpass(noise(0.04), 1000, 6000) * decay(0.04, 0.008); d["flashlight"] = norm(f, 0.6)
    # generator repair: power surge + hum returning
    g = np.zeros(int(4.0 * SR)); fr = np.linspace(60, 400, len(g)) ** 1.0; ph = 2 * np.pi * np.cumsum(np.linspace(60, 420, int(1.5 * SR))) / SR
    place(g, np.sin(ph) * np.linspace(0.1, 1, len(ph)) * 0.7, 0); place(g, (sine(50, 2.5) * 0.4 + sine(100, 2.5) * 0.2) * env(int(2.5 * SR), 0.4, 0.1, 0.8, 0.8), 1.5)
    place(g, bell(880, 1.5, 0.4), 1.6); d["generator_repair"] = norm(g)
    # research complete: chime + data beeps
    rc = np.zeros(int(3.5 * SR))
    for i, m in enumerate([72, 76, 79, 84]): place(rc, bell(note_hz(m), 2.0, 0.6), i * 0.18)
    for i in range(7): place(rc, sine(1500 + (i % 3) * 300, 0.05) * env(int(0.05 * SR), 0.003, 0.01, 0.8, 0.01) * 0.3, 1.2 + i * 0.12)
    d["research_complete"] = norm(rc)
    b = sine(880, 0.25) * env(int(0.25 * SR), 0.01, 0.02, 0.8, 0.08); d["o2_warn_30"] = norm(b, 0.4)
    b = np.zeros(int(0.4 * SR)); place(b, sine(1320, 0.12) * env(int(0.12 * SR), 0.005, 0.01, 0.9, 0.02), 0); place(b, sine(1320, 0.12) * env(int(0.12 * SR), 0.005, 0.01, 0.9, 0.02), 0.18); d["o2_warn_15"] = norm(b, 0.65)
    ph = 2 * np.pi * np.cumsum(500 + 500 * np.abs(np.sin(np.pi * 1.5 * t(3.0)))) / SR; d["o2_depleted"] = norm(np.sin(ph) * env(int(3.0 * SR), 0.01, 0.05, 0.9, 0.3), 0.7)
    d["o2_refill"] = norm(highpass(noise(1.8), 2500) * env(int(1.8 * SR), 0.2, 0.2, 0.8, 0.7), 0.5)
    d["step_dry"] = norm(sine(110, 0.15) * decay(0.15, 0.04) + bandpass(noise(0.15), 600, 3500) * decay(0.15, 0.02) * 0.8, 0.6)
    d["step_seabed"] = norm(lowpass(noise(0.3), 700) * decay(0.3, 0.07) + sine(80, 0.3) * decay(0.3, 0.06) * 0.5, 0.5)
    d["ui_click"] = norm(sine(1500, 0.05) * decay(0.05, 0.01) + bandpass(noise(0.05), 2000, 6000) * decay(0.05, 0.008) * 0.5, 0.5)
    d["ui_open"] = norm(bandpass(noise(0.4), 300, 3000) * np.hanning(int(0.4 * SR)) ** 0.5 * np.linspace(0.3, 1, int(0.4 * SR)), 0.45)
    d["ui_close"] = norm(bandpass(noise(0.35), 300, 3000) * np.hanning(int(0.35 * SR)) ** 0.5 * np.linspace(1, 0.3, int(0.35 * SR)), 0.45)
    d["waypoint"] = norm(bell(1046, 0.7, 0.6) + 0.5 * bell(1568, 0.7, 0.4), 0.5)
    # whale call
    wc = np.zeros(int(6.0 * SR)); ph = 2 * np.pi * np.cumsum(90 + 110 * np.sin(np.pi * t(6.0) / 6.0) ** 2 + 8 * np.sin(2 * np.pi * 1.3 * t(6.0))) / SR
    d["whale_call"] = norm((np.sin(ph) + 0.4 * np.sin(2 * ph)) * np.hanning(int(6.0 * SR)), 0.5)
    return d

if __name__ == "__main__":
    for k in ("menu", "explore", "tense", "repair", "triumph"): save("Music", "music_" + k, music(k))
    for k in ("ocean", "station", "cave", "wreck", "industrial"): save("Ambient", "amb_" + k, ambient(k))
    for k, v in loops().items(): save("SFX", k, v)
    for k, v in sfx().items(): save("SFX", k, v)
