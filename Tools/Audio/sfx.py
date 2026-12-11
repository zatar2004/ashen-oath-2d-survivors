"""Sound-effect recipes. Each recipe returns a mono float array (unnormalised).

Recipes take (rng, variant) so frequent sounds can have several takes. Keep transients soft
(short attacks of 0.3-2 ms, no full-scale square waves) and highs tamed (gentle lowpasses):
these play hundreds of times per run.
"""
import numpy as np

from dsp import (SR, n_samples, t_axis, midi_hz, db, mix_into, env_exp, env_adsr, env_curve,
                 sine, additive, saw_bl, noise, lowpass, highpass, bandpass, resonator, svf,
                 karplus_strong, bell, metal_hit, reverb_ir, convolve_reverb)


def _buf(seconds):
    return np.zeros(n_samples(seconds))


def _room(rng, x, seconds=0.5, wet=0.15, damp=4500):
    ir = reverb_ir(rng, seconds, predelay=0.006, damp_hz=damp, stereo=False, density_early=8)
    return convolve_reverb(x, ir, wet)


def _thump(rng, seconds, f0, f1, decay, noise_amt=0.4, noise_lp=400):
    """Low body impact: pitch-dropping sine plus lowpassed noise."""
    n = n_samples(seconds)
    t = t_axis(n)
    f = f1 + (f0 - f1) * np.exp(-t / 0.03)
    body = sine(f) * env_exp(n, decay, attack=0.0015)
    nz = lowpass(noise(rng, n), noise_lp, 2) * env_exp(n, decay * 0.4, attack=0.0008)
    return body + noise_amt * nz / (np.max(np.abs(nz)) + 1e-9)


def _swish(rng, seconds, f_start, f_peak, f_end, q=1.2, peak_at=0.4, mode="bp"):
    """Filtered-noise motion sound with a bell-shaped amplitude and moving centre frequency."""
    n = n_samples(seconds)
    t = np.linspace(0, 1, n)
    rise = np.clip(t / peak_at, 0, 1)
    fall = np.clip((t - peak_at) / (1 - peak_at), 0, 1)
    centre = np.where(t < peak_at, f_start + (f_peak - f_start) * rise ** 1.5,
                      f_peak + (f_end - f_peak) * fall ** 0.8)
    amp = np.where(t < peak_at, rise ** 2, (1 - fall) ** 1.6)
    y = svf(noise(rng, n), centre, q=q, mode=mode)
    return y * amp


def _crackle(rng, seconds, density, f_lo=1500, f_hi=5000, decay_curve=None, grain=0.004):
    """Sparse clicks (fire crackle, bone fragments, debris)."""
    n = n_samples(seconds)
    out = np.zeros(n)
    gl = n_samples(grain)
    times = np.sort(rng.uniform(0, seconds, int(density * seconds)))
    for tt in times:
        w = 1.0 if decay_curve is None else decay_curve(tt / seconds)
        if rng.random() > w:
            continue
        g = noise(rng, gl) * env_exp(gl, grain * rng.uniform(0.5, 1.2), attack=0.0002)
        mix_into(out, g * rng.uniform(0.3, 1.0), int(tt * SR))
    return bandpass(out, f_lo, f_hi, 2)


def _pluck_note(rng, midi, seconds, bright=0.6, t60=1.2, damping=0.5):
    return karplus_strong(rng, float(midi_hz(midi)), seconds, brightness=bright, t60=t60, damping=damping)


def _horn(rng, midi, seconds, a=0.08, r=0.25, bright=1.0, vibrato=0.004, growl=0.0):
    """Brass/horn: harmonics whose brightness follows the amplitude envelope."""
    n = n_samples(seconds)
    t = t_axis(n)
    f0 = float(midi_hz(midi))
    vib = 1 + vibrato * np.sin(2 * np.pi * 5.2 * t) * np.clip((t - 0.15) / 0.3, 0, 1)
    f = f0 * vib * (1 - 0.02 * np.exp(-t / 0.04))   # slight scoop up at the start
    env = env_adsr(n, a, 0.12, 0.8, r)
    out = np.zeros(n)
    ph = 2 * np.pi * np.cumsum(f) / SR
    for k in range(1, 16):
        if f0 * k > 9000:
            break
        # higher harmonics need more envelope to appear (brass "blat")
        amp_k = (1.0 / k ** 1.1) * env ** (1 + 0.35 * (k - 1) / bright)
        out += amp_k * np.sin(k * ph)
    if growl > 0:
        out *= 1 + growl * sine(f0 * 0.5 * vib) * env
    return lowpass(out, 3500 * bright + 600, 2)


# ==============================================================================================
# UI

def ui_move(rng, v):
    n = n_samples(0.07)
    f = [1150, 1250, 1050][v % 3]
    tick = sine(f, n) * env_exp(n, 0.035, attack=0.0008)
    wood = resonator(noise(rng, n) * env_exp(n, 0.008, 0.0003), 2200, 6)
    return 0.8 * tick + 0.6 * wood / (np.max(np.abs(wood)) + 1e-9) * 0.5


def ui_confirm(rng, v):
    out = _buf(0.42)
    for i, m in enumerate([81, 88]):        # A5 -> E6
        p = _pluck_note(rng, m, 0.38, bright=0.55, t60=0.6)
        b = bell(float(midi_hz(m)), 0.38, decay=0.5, bright=0.4)
        mix_into(out, 0.6 * p + 0.25 * b, n_samples(0.06 * i))
    return lowpass(out, 7000)


def ui_back(rng, v):
    out = _buf(0.36)
    for i, m in enumerate([76, 69]):        # E5 -> A4
        p = _pluck_note(rng, m, 0.32, bright=0.4, t60=0.45)
        mix_into(out, 0.7 * p, n_samples(0.065 * i))
    return lowpass(out, 5000)


def ui_denied(rng, v):
    out = _buf(0.3)
    for i in range(2):
        n = n_samples(0.11)
        x = additive(155.0, n, [(1, 1), (2, 0.3), (3, 0.35), (5, 0.12)]) * env_exp(n, 0.1, attack=0.002)
        mix_into(out, lowpass(x, 1200), n_samples(0.12 * i))
    return out


def purchase(rng, v):
    out = _buf(1.0)
    for i in range(3):
        mix_into(out, 0.5 * coin_clink(rng, i, single=True), n_samples(0.05 * i + rng.uniform(0, 0.01)))
    for i, m in enumerate([86, 90, 93]):   # D6 F#6 A6 chime
        mix_into(out, 0.3 * bell(float(midi_hz(m)), 0.8, decay=0.9, bright=0.5), n_samples(0.16 + 0.05 * i))
    return lowpass(_room(rng, out, 0.5, 0.12), 9000)


def run_start(rng, v):
    out = _buf(2.3)
    # horn call: D3 - A3 - D4 (held)
    for st, m, d in [(0.0, 50, 0.32), (0.3, 57, 0.32), (0.6, 62, 1.1)]:
        mix_into(out, 0.45 * _horn(rng, m, d + 0.3, a=0.05, r=0.3), n_samples(st))
        mix_into(out, 0.22 * _horn(rng, m - 12, d + 0.3, a=0.06, r=0.3, bright=0.6), n_samples(st))
    for st, vel in [(0.0, 1.0), (0.3, 0.6), (0.6, 1.0), (0.9, 0.5), (1.05, 0.5), (1.2, 0.9)]:
        mix_into(out, vel * 0.8 * frame_drum(rng, 0.5), n_samples(st))
    return _room(rng, out, 1.0, 0.2)


def upgrade_select(rng, v):
    out = _buf(0.7)
    mix_into(out, 0.35 * _swish(rng, 0.25, 800, 3500, 5000, q=0.9, peak_at=0.7), 0)
    for i, m in enumerate([86, 93]):
        mix_into(out, 0.4 * bell(float(midi_hz(m)), 0.55, decay=0.6, bright=0.6), n_samples(0.18 + 0.04 * i))
    return lowpass(_room(rng, out, 0.5, 0.15), 9000)


# ==============================================================================================
# run events

def level_up(rng, v):
    out = _buf(1.6)
    notes = [74, 78, 81, 86, 90]           # D5 F#5 A5 D6 F#6, rising
    for i, m in enumerate(notes):
        mix_into(out, 0.32 * bell(float(midi_hz(m)), 1.2, decay=1.0, bright=0.5), n_samples(0.07 * i))
        mix_into(out, 0.25 * _pluck_note(rng, m - 12, 0.9, bright=0.5, t60=0.9), n_samples(0.07 * i))
    return lowpass(_room(rng, out, 0.9, 0.2), 9000)


def gem_pickup(rng, v):
    n = n_samples(0.13)
    f = [2350, 2640, 2960][v % 3]
    x = (sine(f, n) + 0.35 * sine(f * 2.76, n) + 0.15 * sine(f * 5.4, n)) * env_exp(n, 0.07, attack=0.0006)
    return lowpass(x, 8000, 1)


def coin_clink(rng, v, single=False):
    base = [3150, 3420, 2900][v % 3]
    ratios = [1.0, 1.58, 2.31, 2.97, 3.84]
    decs = [0.16, 0.11, 0.08, 0.06, 0.04]
    amps = [1.0, 0.6, 0.45, 0.3, 0.2]
    a = metal_hit(rng, 0.22, [base * r for r in ratios], decs, amps)
    if single:
        return lowpass(a, 10000)
    out = _buf(0.24)
    mix_into(out, a, 0)
    b = metal_hit(rng, 0.18, [base * 1.07 * r for r in ratios], [d * 0.6 for d in decs], amps)
    mix_into(out, 0.4 * b, n_samples(0.045))
    return lowpass(out, 10000)


def coin_pickup(rng, v):
    return coin_clink(rng, v)


def chest_open(rng, v):
    out = _buf(1.6)
    # creak: stick-slip pulse train through wooden resonances
    n = n_samples(0.55)
    t = t_axis(n)
    rate = 35 + 45 * t / t[-1] + 6 * np.sin(2 * np.pi * 3 * t)
    ph = np.cumsum(rate) / SR
    pulses = (np.diff(np.floor(ph), prepend=0) > 0).astype(float)
    pulses *= rng.uniform(0.6, 1.0, n)
    creak = resonator(pulses, 620, 12) + 0.7 * resonator(pulses, 1450, 14) + 0.4 * resonator(pulses, 2600, 10)
    creak *= env_curve(n, [(0, 0), (0.05, 1), (0.45, 0.8), (0.55, 0)])
    mix_into(out, 0.5 * creak / (np.max(np.abs(creak)) + 1e-9), 0)
    # lid thunk
    mix_into(out, 0.7 * _thump(rng, 0.3, 160, 90, 0.18, 0.6, 900), n_samples(0.52))
    # shimmer: bright bells + airy sparkle
    for i, m in enumerate([86, 93, 98, 102]):
        mix_into(out, 0.18 * bell(float(midi_hz(m)), 0.9, decay=0.8, bright=0.5), n_samples(0.58 + 0.06 * i))
    sp = highpass(noise(rng, n_samples(0.8)), 5000) * env_curve(n_samples(0.8), [(0, 0), (0.1, 1), (0.8, 0)])
    mix_into(out, 0.04 * sp, n_samples(0.55))
    return lowpass(_room(rng, out, 0.7, 0.15), 10000)


def consumable_use(rng, v):
    out = _buf(0.5)
    n = n_samples(0.04)
    t = t_axis(n)
    pop = sine(300 + 700 * np.exp(-t / 0.008)) * env_exp(n, 0.035, 0.0005)
    mix_into(out, 0.8 * pop, 0)
    mix_into(out, 0.25 * highpass(noise(rng, n), 1500) * env_exp(n, 0.01, 0.0003), 0)
    # glugs: short upward chirps (bubbles)
    for i in range(4):
        bn = n_samples(0.05)
        bt = t_axis(bn)
        f0 = rng.uniform(380, 620)
        bub = sine(f0 * (1 + 1.4 * bt / bt[-1])) * env_exp(bn, 0.045, 0.004)
        mix_into(out, 0.35 * bub, n_samples(0.1 + 0.07 * i + rng.uniform(0, 0.02)))
    return lowpass(out, 6000)


def player_hurt(rng, v):
    out = _buf(0.4)
    base = [420, 380, 460][v % 3]
    clank = metal_hit(rng, 0.3, [base, base * 2.63, base * 5.1, base * 7.3],
                      [0.18, 0.12, 0.07, 0.05], [0.6, 0.5, 0.25, 0.12])
    mix_into(out, 0.8 * lowpass(clank, 6000), 0)
    mix_into(out, 0.7 * _thump(rng, 0.25, 220, 95, 0.14, 0.6, 900), 0)
    return out


def player_death(rng, v):
    out = _buf(2.2)
    mix_into(out, 1.0 * _thump(rng, 0.6, 110, 45, 0.45, 0.7, 500), 0)
    for i, st in enumerate([0.0, 0.18, 0.33, 0.45, 0.6]):
        b = rng.uniform(300, 520)
        c = metal_hit(rng, 0.4, [b, b * 2.4, b * 4.9], [0.25, 0.15, 0.08], [0.6, 0.4, 0.2])
        mix_into(out, (0.45 - 0.07 * i) * lowpass(c, 5000), n_samples(st))
    # falling low tone (soul leaving): minor third down, choir-like
    n = n_samples(1.6)
    t = t_axis(n)
    f = 147 * 2 ** (-(3 / 12) * np.clip(t / 1.2, 0, 1))
    tone = additive(f, n, [(1, 1), (2, 0.5), (3, 0.3), (4, 0.15)]) * env_adsr(n, 0.2, 0.3, 0.7, 0.8)
    mix_into(out, 0.25 * lowpass(tone, 1500), n_samples(0.3))
    return _room(rng, out, 1.2, 0.22, 3500)


def enemy_hit(rng, v):
    f0 = [240, 210, 270][v % 3]
    x = _thump(rng, 0.13, f0, 115, 0.08, 0.9, 2200)
    n = len(x)
    knock = resonator(noise(rng, n) * env_exp(n, 0.02, 0.0005), [520, 610, 450][v % 3], 5)
    x = x + 0.9 * knock / (np.max(np.abs(knock)) + 1e-9)
    return lowpass(x, 3500)


def enemy_death(rng, v):
    out = _buf(0.5)
    mix_into(out, 0.5 * _thump(rng, 0.2, 140, 70, 0.12, 0.6, 700), 0)
    cr = _crackle(rng, 0.42, density=140, f_lo=900, f_hi=3800,
                  decay_curve=lambda x: (1 - x) ** 1.5, grain=0.006)
    cr = resonator(cr, [1100, 1350, 950][v % 3], 4) * 0.5 + cr
    mix_into(out, 0.9 * cr / (np.max(np.abs(cr)) + 1e-9), n_samples(0.01))
    return lowpass(out, 5000)


def boss_arrival(rng, v):
    out = _buf(3.4)
    n = n_samples(3.2)
    rumble = lowpass(noise(rng, n), 90, 4) * env_curve(n, [(0, 0), (1.0, 1), (2.4, 0.8), (3.2, 0)])
    mix_into(out, 0.9 * rumble / (np.max(np.abs(rumble)) + 1e-9), 0)
    # deep horn: A1 + A2 with growl, a fall at the end
    mix_into(out, 0.5 * _horn(rng, 45, 2.6, a=0.4, r=0.8, bright=0.7, growl=0.3), n_samples(0.2))
    mix_into(out, 0.3 * _horn(rng, 57, 2.4, a=0.5, r=0.8, bright=0.6), n_samples(0.25))
    mix_into(out, 0.25 * _horn(rng, 52, 2.3, a=0.6, r=0.8, bright=0.5), n_samples(0.3))
    for st in (0.2, 1.4):
        mix_into(out, 0.9 * war_drum(rng, 1.2), n_samples(st))
    return _room(rng, out, 2.0, 0.3, 2500)


def boss_death(rng, v):
    out = _buf(3.2)
    mix_into(out, 1.0 * _thump(rng, 1.2, 90, 32, 1.0, 0.8, 300), 0)
    cr = _crackle(rng, 1.8, density=220, f_lo=600, f_hi=3200, decay_curve=lambda x: (1 - x) ** 1.2, grain=0.008)
    mix_into(out, 0.5 * cr / (np.max(np.abs(cr)) + 1e-9), n_samples(0.05))
    n = n_samples(2.4)
    t = t_axis(n)
    f = float(midi_hz(45)) * 2 ** (-(5 / 12) * np.clip(t / 2.0, 0, 1))
    tone = additive(f, n, [(1, 1), (2, 0.6), (3, 0.4), (4, 0.2), (5, 0.1)]) * env_adsr(n, 0.15, 0.4, 0.6, 1.2)
    mix_into(out, 0.35 * lowpass(tone, 1200), n_samples(0.1))
    return _room(rng, out, 2.0, 0.3, 2500)


def victory(rng, v):
    out = _buf(3.6)
    seq = [(0.0, 62, 0.22), (0.22, 66, 0.22), (0.44, 69, 0.22), (0.66, 74, 1.6)]   # D F# A D
    for st, m, d in seq:
        mix_into(out, 0.42 * _horn(rng, m, d + 0.35, a=0.03, r=0.35), n_samples(st))
    for m in (62, 66, 69):          # held chord under the top note
        mix_into(out, 0.2 * _horn(rng, m - 12, 1.9, a=0.08, r=0.6, bright=0.7), n_samples(0.66))
    for i in range(10):             # drum roll into the chord
        mix_into(out, (0.3 + 0.05 * i) * frame_drum(rng, 0.4, tek=True), n_samples(0.06 * i))
    mix_into(out, 0.9 * frame_drum(rng, 0.8), n_samples(0.66))
    for i, m in enumerate([86, 90, 93, 98]):
        mix_into(out, 0.15 * bell(float(midi_hz(m)), 1.8, decay=1.6, bright=0.5), n_samples(0.7 + 0.08 * i))
    return _room(rng, out, 1.6, 0.25, 4000)


def defeat(rng, v):
    out = _buf(4.2)
    # D minor, low and slow, with the top voice sinking A -> F
    voices = [(38, None), (45, None), (50, None), (53, None), (57, 53)]
    n = n_samples(3.8)
    t = t_axis(n)
    for m0, m1 in voices:
        f0 = float(midi_hz(m0))
        f = np.full(n, f0) if m1 is None else f0 * 2 ** (((m1 - m0) / 12) * np.clip((t - 1.4) / 0.8, 0, 1))
        f = f * (1 + 0.003 * np.sin(2 * np.pi * 4.6 * t + rng.uniform(0, 6)))
        x = choir_voice(f, n)
        mix_into(out, 0.22 * x * env_adsr(n, 0.6, 0.5, 0.85, 1.6), 0)
    mix_into(out, 0.6 * war_drum(rng, 1.5), 0)
    return _room(rng, out, 2.2, 0.3, 2500)


# ==============================================================================================
# weapons

def sword_thrust(rng, v):
    out = _buf(0.32)
    mix_into(out, 0.8 * _swish(rng, 0.22, 1500, 4200, 2500, q=1.4, peak_at=0.35), 0)
    base = [2900, 3150][v % 2]
    ring = metal_hit(rng, 0.25, [base, base * 1.41, base * 2.13], [0.18, 0.12, 0.08], [0.25, 0.15, 0.08])
    mix_into(out, 0.25 * ring, n_samples(0.06))
    return lowpass(out, 9000)


def dagger_stab(rng, v):
    out = _buf(0.2)
    mix_into(out, 0.8 * _swish(rng, 0.12, 2200, 5000, 3000, q=1.6, peak_at=0.4), 0)
    mix_into(out, 0.5 * _thump(rng, 0.06, 900, 500, 0.04, 0.6, 3000), n_samples(0.08))
    return lowpass(out, 9000)


def mace_swing(rng, v):
    f = [1.0, 0.88][v % 2]
    x = _swish(rng, 0.42, 250 * f, 900 * f, 300 * f, q=0.9, peak_at=0.5)
    sub = sine(70 * f, len(x)) * np.sin(np.linspace(0, np.pi, len(x))) ** 2
    return lowpass(x + 0.3 * sub * np.max(np.abs(x)), 3000)


def knife_throw(rng, v):
    f = [1.0, 1.1, 0.92][v % 3]
    x = _swish(rng, 0.17, 1400 * f, 3600 * f, 2400 * f, q=2.2, peak_at=0.3)
    return lowpass(x, 6500)


def _twang(rng, midi, seconds, bright=0.85, t60=0.5, bend=0.06):
    """Bowstring release: KS string with a small downward bend, plus a wooden clack."""
    x = karplus_strong(rng, float(midi_hz(midi)), seconds, brightness=bright, t60=t60, damping=0.3)
    # quick pitch drop: time-warp the head of the string sound
    n = len(x)
    tt = np.arange(n)
    warp = tt * (1 + bend * np.exp(-tt / (0.03 * SR)))
    x = np.interp(np.minimum(warp, n - 1), tt, x)
    clack = resonator(noise(rng, n_samples(0.02)) * env_exp(n_samples(0.02), 0.012, 0.0003), 1800, 5)
    out = x.copy()
    mix_into(out, 0.8 * clack / (np.max(np.abs(clack)) + 1e-9) * np.max(np.abs(x)), 0)
    return out


def crossbow_shot(rng, v):
    out = _buf(0.42)
    mix_into(out, _twang(rng, [45, 46][v % 2], 0.4, bright=0.8, t60=0.35), 0)
    mix_into(out, 0.3 * _swish(rng, 0.15, 2000, 4500, 3000, q=2.0, peak_at=0.3), n_samples(0.02))
    return lowpass(out, 8000)


def arbalest_shot(rng, v):
    out = _buf(1.0)
    mix_into(out, _twang(rng, 38, 0.6, bright=0.8, t60=0.5, bend=0.1), 0)
    mix_into(out, 0.7 * _thump(rng, 0.3, 120, 55, 0.25, 0.6, 600), 0)
    n = n_samples(0.85)
    t = t_axis(n)
    hum = (sine(220, n) + 0.6 * sine(330.5, n) + 0.3 * sine(440.7, n)) * (0.7 + 0.3 * np.sin(2 * np.pi * 11 * t))
    hum *= env_adsr(n, 0.05, 0.15, 0.6, 0.5)
    mix_into(out, 0.18 * hum, n_samples(0.05))
    return lowpass(_room(rng, out, 0.6, 0.15), 7000)


def explosion(rng, v):
    out = _buf(1.4)
    mix_into(out, 1.0 * _thump(rng, 1.2, [90, 75][v % 2], 30, 0.9, 1.0, 250), 0)
    n = n_samples(0.9)
    blast = lowpass(noise(rng, n), 1600, 2) * env_exp(n, 0.5, 0.002)
    mix_into(out, 0.5 * blast, 0)
    deb = _crackle(rng, 1.0, density=90, f_lo=800, f_hi=4000, decay_curve=lambda x: (1 - x) ** 2, grain=0.006)
    mix_into(out, 0.35 * deb / (np.max(np.abs(deb)) + 1e-9), n_samples(0.08))
    return lowpass(_room(rng, out, 1.0, 0.2, 3000), 6000)


def book_hum(rng, v):
    out = _buf(0.8)
    n = n_samples(0.7)
    t = t_axis(n)
    shimmer = (sine(587.3, n) + 0.5 * sine(880.0 * (1 + 0.002 * np.sin(2 * np.pi * 6 * t)), n)
               + 0.25 * sine(1174.7, n)) * (0.75 + 0.25 * np.sin(2 * np.pi * 7 * t))
    shimmer *= env_adsr(n, 0.08, 0.2, 0.5, 0.35)
    mix_into(out, 0.35 * shimmer, 0)
    mix_into(out, 0.25 * bell(float(midi_hz(86 + [0, 2][v % 2])), 0.7, decay=0.6, bright=0.4), 0)
    return lowpass(_room(rng, out, 0.6, 0.2), 8000)


def flask_throw(rng, v):
    out = _buf(0.32)
    mix_into(out, 0.7 * _swish(rng, 0.28, 400, 1400, 600, q=1.0, peak_at=0.4), 0)
    # liquid slosh: a few bubble chirps
    for i in range(2):
        bn = n_samples(0.06)
        bt = t_axis(bn)
        bub = sine(rng.uniform(300, 450) * (1 + bt / bt[-1])) * env_exp(bn, 0.05, 0.005)
        mix_into(out, 0.2 * bub, n_samples(0.05 + 0.07 * i))
    return lowpass(out, 6000)


def glass_shatter(rng, v):
    out = _buf(0.6)
    burst = bandpass(noise(rng, n_samples(0.08)), 1800, 6000) * env_exp(n_samples(0.08), 0.06, 0.0005)
    mix_into(out, 0.35 * burst, 0)
    for i in range(22):
        f = rng.uniform(1900, 5200)
        shard = metal_hit(rng, 0.2, [f, f * rng.uniform(1.3, 1.7)], [rng.uniform(0.04, 0.12), 0.04], [1, 0.4])
        mix_into(out, rng.uniform(0.08, 0.25) * shard, n_samples(rng.exponential(0.06)))
    mix_into(out, 0.4 * _thump(rng, 0.12, 400, 200, 0.06, 0.6, 2000), 0)
    return lowpass(out, 7000)


def fire_ignite(rng, v):
    out = _buf(0.95)
    n = n_samples(0.6)
    t = np.linspace(0, 1, n)
    wh = svf(noise(rng, n), 300 + 2500 * t ** 0.7, q=0.8, mode="lp") * env_curve(n, [(0, 0), (0.18, 1), (0.6, 0)])
    mix_into(out, 0.7 * wh / (np.max(np.abs(wh)) + 1e-9), 0)
    cr = _crackle(rng, 0.8, density=60, f_lo=1200, f_hi=6000, decay_curve=lambda x: (1 - x) ** 0.8, grain=0.003)
    mix_into(out, 0.4 * cr / (np.max(np.abs(cr)) + 1e-9), n_samples(0.1))
    mix_into(out, 0.4 * _thump(rng, 0.3, 120, 60, 0.25, 0.4, 300), 0)
    return lowpass(out, 8000)


def blade_spin(rng, v):
    f = [1.0, 1.08][v % 2]
    n = n_samples(0.5)
    t = t_axis(n)
    rate = 16 * f * (1 + 0.15 * t / t[-1])
    am = 0.5 + 0.5 * np.sin(2 * np.pi * np.cumsum(rate) / SR) ** 2
    centre = 1800 * f * (1.1 - 0.2 * t / t[-1])
    x = svf(noise(rng, n), centre, q=2.5, mode="bp") * am
    x *= env_curve(n, [(0, 0), (0.06, 1), (0.35, 0.8), (0.5, 0)])
    return lowpass(x, 7000)


def heal(rng, v):
    out = _buf(1.3)
    n = n_samples(1.1)
    t = t_axis(n)
    for m in (62, 66, 69, 74):     # D major, warm
        f = float(midi_hz(m)) * (1 + 0.003 * np.sin(2 * np.pi * 5 * t + m))
        mix_into(out, 0.15 * additive(f, n, [(1, 1), (2, 0.3), (3, 0.1)]) * env_adsr(n, 0.15, 0.3, 0.6, 0.5), 0)
    for i in range(7):             # rising sparkles
        m = 86 + [0, 2, 4, 7, 9, 12, 14][i]
        mix_into(out, 0.08 * bell(float(midi_hz(m)), 0.5, decay=0.4, bright=0.3), n_samples(0.08 + 0.09 * i))
    return lowpass(_room(rng, out, 0.8, 0.25), 8000)


def enemy_bolt(rng, v):
    out = _buf(0.32)
    mix_into(out, 0.8 * _twang(rng, [52, 53][v % 2], 0.3, bright=0.6, t60=0.25), 0)
    mix_into(out, 0.25 * _swish(rng, 0.12, 1800, 3500, 2500, q=2.0), n_samples(0.02))
    return lowpass(out, 6000)


def enemy_throw(rng, v):
    x = _swish(rng, 0.3, 300, 900, 400, q=1.0, peak_at=0.35)
    return lowpass(x, 4000)


def reaver_throw(rng, v):
    n = n_samples(0.36)
    t = t_axis(n)
    am = 0.4 + 0.6 * np.sin(2 * np.pi * 13 * t) ** 2
    x = svf(noise(rng, n), 1100 * (1 + 0.3 * t / t[-1]), q=2.0, mode="bp") * am
    x *= env_curve(n, [(0, 0), (0.05, 1), (0.36, 0)])
    return lowpass(x, 5000)


def boss_charge(rng, v):
    out = _buf(1.1)
    n = n_samples(1.0)
    t = np.linspace(0, 1, n)
    roar = svf(noise(rng, n), 200 + 1400 * np.sin(np.pi * t ** 0.8), q=3.0, mode="lp")
    roar *= env_curve(n, [(0, 0), (0.25, 1), (0.7, 0.7), (1.0, 0)])
    mix_into(out, 0.7 * roar / (np.max(np.abs(roar)) + 1e-9), 0)
    growl = saw_bl(55 * (1 + 0.3 * t), n, 20) * (0.6 + 0.4 * np.sin(2 * np.pi * 23 * t * 1.0))
    growl = lowpass(growl, 600) * env_curve(n, [(0, 0), (0.2, 1), (0.8, 0.6), (1.0, 0)])
    mix_into(out, 0.4 * growl / (np.max(np.abs(growl)) + 1e-9), 0)
    mix_into(out, 0.6 * war_drum(rng, 0.8), 0)
    return lowpass(out, 5000)


def boss_volley(rng, v):
    out = _buf(0.7)
    for i in range(4):
        mix_into(out, 0.45 * _twang(rng, 41 + i, 0.4, bright=0.7, t60=0.3), n_samples(0.04 * i))
    mix_into(out, 0.5 * _swish(rng, 0.4, 600, 2500, 1200, q=1.0, peak_at=0.3), n_samples(0.03))
    mix_into(out, 0.6 * _thump(rng, 0.3, 110, 50, 0.2, 0.5, 400), 0)
    return lowpass(out, 6500)


def boss_flask(rng, v):
    out = _buf(1.0)
    mix_into(out, 0.8 * glass_shatter(rng, v), 0)
    mix_into(out, 0.9 * _thump(rng, 0.8, 85, 35, 0.6, 0.9, 300), 0)
    return lowpass(_room(rng, out, 0.8, 0.18, 3000), 8000)


# ==============================================================================================
# shared instruments (also used by music.py)

def frame_drum(rng, seconds, tek=False, pitch=1.0):
    """Frame drum: 'doum' (low, open) or 'tek' (rim slap)."""
    n = n_samples(seconds)
    t = t_axis(n)
    if tek:
        slap = bandpass(noise(rng, n), 1500, 5500) * env_exp(n, 0.04, 0.0004)
        ring = sine(420 * pitch, n) * env_exp(n, 0.06, 0.0005)
        return 0.7 * slap / (np.max(np.abs(slap)) + 1e-9) + 0.35 * ring
    f = 62 * pitch + 50 * pitch * np.exp(-t / 0.025)
    body = sine(f) * env_exp(n, 0.45, 0.001) + 0.3 * sine(f * 1.59) * env_exp(n, 0.2, 0.001)
    skin = lowpass(noise(rng, n), 900) * env_exp(n, 0.05, 0.0005)
    return body + 0.5 * skin / (np.max(np.abs(skin)) + 1e-9)


def war_drum(rng, seconds, pitch=1.0):
    """Big low drum (taiko-like) for boss material."""
    n = n_samples(seconds)
    t = t_axis(n)
    f = 46 * pitch + 60 * pitch * np.exp(-t / 0.04)
    body = sine(f) * env_exp(n, seconds * 0.8, 0.002) + 0.25 * sine(f * 2.3) * env_exp(n, 0.25, 0.002)
    skin = lowpass(noise(rng, n), 500) * env_exp(n, 0.09, 0.001)
    return body + 0.6 * skin / (np.max(np.abs(skin)) + 1e-9)


def choir_voice(freq, n, vowel="ah"):
    """Additive 'ah' voice: harmonics weighted by formant peaks. freq: array (n,)."""
    formants = {"ah": [(730, 1.0, 90), (1090, 0.5, 110), (2440, 0.18, 170)],
                "oh": [(570, 1.0, 80), (840, 0.45, 100), (2410, 0.1, 170)]}[vowel]
    f0 = float(np.mean(freq))
    parts = []
    for k in range(1, 40):
        fk = f0 * k
        if fk > 5000:
            break
        a = sum(g * np.exp(-0.5 * ((fk - fc) / bw) ** 2) for fc, g, bw in formants)
        a += 0.25 / k                                  # glottal source tilt
        parts.append((k, a))
    return additive(freq, n, parts)


# name -> (recipe, variants)
SFX = {
    "ui_move": (ui_move, 3),
    "ui_confirm": (ui_confirm, 1),
    "ui_back": (ui_back, 1),
    "ui_denied": (ui_denied, 1),
    "purchase": (purchase, 1),
    "run_start": (run_start, 1),
    "level_up": (level_up, 1),
    "upgrade_select": (upgrade_select, 1),
    "gem_pickup": (gem_pickup, 3),
    "coin_pickup": (coin_pickup, 3),
    "chest_open": (chest_open, 1),
    "consumable_use": (consumable_use, 1),
    "player_hurt": (player_hurt, 3),
    "player_death": (player_death, 1),
    "enemy_hit": (enemy_hit, 3),
    "enemy_death": (enemy_death, 3),
    "boss_arrival": (boss_arrival, 1),
    "boss_death": (boss_death, 1),
    "victory": (victory, 1),
    "defeat": (defeat, 1),
    "sword_thrust": (sword_thrust, 2),
    "dagger_stab": (dagger_stab, 2),
    "mace_swing": (mace_swing, 2),
    "knife_throw": (knife_throw, 3),
    "crossbow_shot": (crossbow_shot, 2),
    "arbalest_shot": (arbalest_shot, 1),
    "explosion": (explosion, 2),
    "book_hum": (book_hum, 2),
    "flask_throw": (flask_throw, 1),
    "glass_shatter": (glass_shatter, 2),
    "fire_ignite": (fire_ignite, 1),
    "blade_spin": (blade_spin, 2),
    "heal": (heal, 1),
    "enemy_bolt": (enemy_bolt, 2),
    "enemy_throw": (enemy_throw, 1),
    "reaver_throw": (reaver_throw, 1),
    "boss_charge": (boss_charge, 1),
    "boss_volley": (boss_volley, 1),
    "boss_flask": (boss_flask, 1),
}

# Per-cue loudness targets (peak dBFS). Frequent, small sounds sit lower so the mix stays calm.
PEAK_DB = {
    "gem_pickup": -9, "coin_pickup": -8, "ui_move": -9, "enemy_hit": -6, "enemy_death": -6,
    "knife_throw": -6, "dagger_stab": -5, "blade_spin": -6, "book_hum": -6, "enemy_bolt": -6,
    "enemy_throw": -6, "reaver_throw": -6,
}
DEFAULT_PEAK_DB = -3.0
