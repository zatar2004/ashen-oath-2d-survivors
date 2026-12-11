"""Small DSP toolkit for Ashen Oath's procedural audio (numpy + scipy only).

Everything is deterministic: callers pass an explicit numpy Generator.
All signals are float64 arrays at SR, mono (N,) or stereo (N, 2).
"""
import numpy as np
from scipy import signal

SR = 44100


# ----------------------------------------------------------------------------------------------
# basics

def n_samples(seconds):
    return int(round(seconds * SR))


def t_axis(seconds_or_n):
    n = seconds_or_n if isinstance(seconds_or_n, (int, np.integer)) else n_samples(seconds_or_n)
    return np.arange(n) / SR


def midi_hz(m):
    return 440.0 * 2.0 ** ((np.asarray(m, dtype=float) - 69.0) / 12.0)


def db(x):
    return 10.0 ** (x / 20.0)


def pad_to(x, n):
    if len(x) >= n:
        return x[:n]
    shape = (n - len(x),) + x.shape[1:]
    return np.concatenate([x, np.zeros(shape)])


def mix_into(dst, src, start):
    """Adds src into dst at sample `start` (clipped to dst bounds)."""
    if start >= len(dst):
        return dst
    if start < 0:
        src = src[-start:]
        start = 0
    end = min(len(dst), start + len(src))
    dst[start:end] += src[: end - start]
    return dst


def fade_edges(x, fade_in=0.002, fade_out=0.01):
    """Raised-cosine fades so a clip always starts and ends at exactly zero."""
    x = x.copy()
    a = max(2, n_samples(fade_in))
    b = max(2, n_samples(fade_out))
    a, b = min(a, len(x) // 2), min(b, len(x) // 2)
    win_in = 0.5 - 0.5 * np.cos(np.linspace(0, np.pi, a))
    win_out = 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, b))
    if x.ndim == 2:
        win_in, win_out = win_in[:, None], win_out[:, None]
    x[:a] *= win_in
    x[-b:] *= win_out
    return x


def normalize(x, peak_db=-3.0):
    p = np.max(np.abs(x))
    if p < 1e-12:
        return x
    return x * (db(peak_db) / p)


def soft_clip(x, threshold=0.8):
    """Transparent below threshold, smooth tanh knee above (never exceeds 1)."""
    y = x.copy()
    over = np.abs(y) > threshold
    k = 1.0 - threshold
    y[over] = np.sign(y[over]) * (threshold + k * np.tanh((np.abs(y[over]) - threshold) / k))
    return y


def trim_tail(x, threshold_db=-70.0, min_len=0.05):
    """Cuts trailing near-silence (keeps a short margin) so durations stay tight."""
    mag = np.abs(x) if x.ndim == 1 else np.max(np.abs(x), axis=1)
    thr = np.max(mag) * db(threshold_db)
    idx = np.nonzero(mag > thr)[0]
    if len(idx) == 0:
        return x
    end = min(len(x), idx[-1] + n_samples(0.02))
    return x[: max(end, n_samples(min_len))]


# ----------------------------------------------------------------------------------------------
# envelopes

def env_exp(n, decay, attack=0.002):
    """Linear attack then exponential decay; `decay` is the time to fall by 60 dB."""
    t = np.arange(n) / SR
    a = max(attack, 1e-4)
    e = np.exp(-6.9078 * np.maximum(t - a, 0.0) / max(decay, 1e-4))
    e *= np.clip(t / a, 0.0, 1.0)
    return e


def env_adsr(n, a, d, s, r, hold=None):
    """ADSR over n samples; release starts at `hold` seconds (default: so it ends at n)."""
    total = n / SR
    if hold is None:
        hold = max(a + d, total - r)
    t = np.arange(n) / SR
    e = np.where(t < a, t / max(a, 1e-5), 0.0)
    dm = (t >= a) & (t < a + d)
    e = np.where(dm, 1.0 - (1.0 - s) * (t - a) / max(d, 1e-5), e)
    e = np.where((t >= a + d) & (t < hold), s, e)
    # level at release start
    if hold < a:
        lvl = hold / max(a, 1e-5)
    elif hold < a + d:
        lvl = 1.0 - (1.0 - s) * (hold - a) / max(d, 1e-5)
    else:
        lvl = s
    e = np.where(t >= hold, lvl * np.clip(1.0 - (t - hold) / max(r, 1e-5), 0.0, 1.0), e)
    return e


def env_curve(n, points):
    """Piecewise-linear envelope through (time_seconds, value) points."""
    t = np.arange(n) / SR
    pts = np.array(points, dtype=float)
    return np.interp(t, pts[:, 0], pts[:, 1])


# ----------------------------------------------------------------------------------------------
# oscillators

def phase_from_freq(freq):
    """Cumulative phase (radians) for an instantaneous frequency array."""
    return 2.0 * np.pi * np.cumsum(freq) / SR


def sine(freq, n=None, phase0=0.0):
    if np.isscalar(freq):
        return np.sin(2 * np.pi * freq * np.arange(n) / SR + phase0)
    return np.sin(phase_from_freq(freq) + phase0)


def additive(freq, n, partials, phases=None):
    """Sum of harmonics: partials = [(ratio, amp), ...]; freq scalar or array. Skips > Nyquist."""
    if np.isscalar(freq):
        base = 2 * np.pi * freq * np.arange(n) / SR
        fmax = freq
    else:
        base = phase_from_freq(freq)
        fmax = np.max(freq)
    out = np.zeros(n)
    for i, (ratio, amp) in enumerate(partials):
        if ratio * fmax >= SR * 0.45:
            continue
        ph = 0.0 if phases is None else phases[i]
        out += amp * np.sin(base * ratio + ph)
    return out


def saw_bl(freq, n, max_harm=40, rolloff=1.0):
    """Band-limited saw-like wave (1/k^rolloff harmonics)."""
    parts = [(k, 1.0 / k ** rolloff) for k in range(1, max_harm + 1)]
    return additive(freq, n, parts)


# ----------------------------------------------------------------------------------------------
# noise and filters

def noise(rng, n):
    return rng.standard_normal(n)


def _sos(kind, freq, order=2):
    nyq = SR / 2
    if kind in ("bandpass", "bandstop"):
        lo, hi = freq
        lo = max(lo, 10.0)
        hi = min(hi, nyq * 0.95)
        return signal.butter(order, [lo / nyq, hi / nyq], btype=kind, output="sos")
    f = min(max(freq, 10.0), nyq * 0.95)
    return signal.butter(order, f / nyq, btype=kind, output="sos")


def lowpass(x, f, order=2):
    return signal.sosfilt(_sos("lowpass", f, order), x, axis=0)


def highpass(x, f, order=2):
    return signal.sosfilt(_sos("highpass", f, order), x, axis=0)


def bandpass(x, lo, hi, order=2):
    return signal.sosfilt(_sos("bandpass", (lo, hi), order), x, axis=0)


def resonator(x, f, q):
    """Two-pole resonant bandpass (peaking) at f with quality q."""
    w = 2 * np.pi * f / SR
    r = np.exp(-w / (2 * q))
    b = [1 - r, 0, -(1 - r)]
    a = [1, -2 * r * np.cos(w), r * r]
    return signal.lfilter(b, a, x)


def svf(x, cutoff, q=0.7, mode="lp"):
    """Time-varying state-variable filter (Chamberlin, 2x oversampled). cutoff: scalar or array."""
    n = len(x)
    fc = np.broadcast_to(np.asarray(cutoff, dtype=float), (n,))
    f = 2.0 * np.sin(np.pi * np.minimum(fc, SR * 0.2) / (2 * SR))
    damp = 1.0 / q
    lp = bp = 0.0
    out = np.empty(n)
    xs = x.tolist()
    fs = f.tolist()
    sel = {"lp": 0, "bp": 1, "hp": 2}[mode]
    for i in range(n):
        fi = fs[i]
        xi = xs[i]
        for _ in range(2):
            hp = xi - lp - damp * bp
            bp += fi * hp
            lp += fi * bp
        out[i] = lp if sel == 0 else (bp if sel == 1 else hp)
    return out


def one_pole_lp(x, coef):
    return signal.lfilter([1 - coef], [1, -coef], x)


# ----------------------------------------------------------------------------------------------
# physical-ish models

def karplus_strong(rng, freq, seconds, brightness=0.6, t60=2.0, pick_pos=0.2, damping=0.5):
    """Plucked string (Karplus-Strong with a one-zero loop filter), vectorised per period.

    The integer loop length is fixed by a final tiny resample so the pitch is exact.
    brightness: 0..1 lowpass of the excitation; t60: seconds to fall 60 dB (before loop-filter
    losses); damping: 0..1 loop-filter strength (1 = classic two-point average).
    """
    n_out = n_samples(seconds)
    period = SR / freq
    N = max(2, int(np.floor(period - damping * 0.5)))
    # excitation: noise burst, lowpassed for softness, with a pick-position comb
    exc = rng.uniform(-1, 1, N)
    if brightness < 1.0:
        exc = lowpass(exc, 600 + 9000 * brightness ** 2, 1)
    k = max(1, int(N * pick_pos))
    exc = exc - np.roll(exc, k)
    exc -= exc.mean()
    true_len = N + damping * 0.5   # the loop filter adds damping/2 samples of delay
    ratio = period / true_len  # >1: need to read slower
    n_gen = int(np.ceil(n_out / ratio)) + N + 2
    y = np.zeros(n_gen)
    y[:N] = exc
    g = 10.0 ** (-3.0 * N / (max(t60, 0.01) * SR))
    a = 1.0 - damping * 0.5
    bcoef = damping * 0.5
    start = N
    while start < n_gen:
        end = min(n_gen, start + N)
        idx = np.arange(start, end)
        y[start:end] = g * (a * y[idx - N] + bcoef * y[idx - N - 1])  # y[-1] is still 0 at start
        start = end
    # exact tuning by linear-interpolated resample
    src_pos = np.arange(n_out) / ratio
    out = np.interp(src_pos, np.arange(n_gen), y)
    return out


def bell(freq, seconds, partials=None, decay=1.5, bright=1.0, rng=None):
    """Inharmonic struck bell. partials: [(ratio, amp, decay_scale)]."""
    n = n_samples(seconds)
    if partials is None:
        partials = [(0.5, 0.35, 1.6), (1.0, 1.0, 1.0), (1.19, 0.45, 0.8), (1.5, 0.3, 0.7),
                    (2.0, 0.5, 0.55), (2.52, 0.28 * bright, 0.4), (3.01, 0.2 * bright, 0.3),
                    (4.1, 0.12 * bright, 0.2), (5.43, 0.07 * bright, 0.15)]
    out = np.zeros(n)
    t = np.arange(n) / SR
    for ratio, amp, ds in partials:
        f = freq * ratio
        if f > SR * 0.45:
            continue
        beat = 1.0 + 0.002 * np.sin(2 * np.pi * 0.7 * t * ratio)  # gentle shimmer
        out += amp * np.sin(2 * np.pi * f * t * beat) * env_exp(n, decay * ds, attack=0.001)
    return out


def metal_hit(rng, seconds, freqs, decays, amps=None):
    """Sum of decaying inharmonic modes plus a short noise strike (armour, coins, glass)."""
    n = n_samples(seconds)
    t = np.arange(n) / SR
    out = np.zeros(n)
    if amps is None:
        amps = np.ones(len(freqs))
    for f, d, a in zip(freqs, decays, amps):
        if f > SR * 0.45:
            continue
        out += a * np.sin(2 * np.pi * f * t + rng.uniform(0, 2 * np.pi)) * env_exp(n, d, attack=0.0005)
    strike = highpass(noise(rng, n), 2000) * env_exp(n, 0.012, attack=0.0003)
    return out + 0.25 * strike


# ----------------------------------------------------------------------------------------------
# space

def reverb_ir(rng, seconds=1.6, predelay=0.012, damp_hz=5000, stereo=True, density_early=12):
    """Synthetic exponentially decaying noise IR with early reflections; stereo decorrelated."""
    n = n_samples(seconds)
    t = np.arange(n) / SR
    chans = []
    for c in range(2 if stereo else 1):
        tail = noise(rng, n) * np.exp(-6.9078 * t / seconds)
        tail = lowpass(tail, damp_hz, 1)
        # high frequencies decay faster: blend a darker version toward the end
        dark = lowpass(tail, damp_hz * 0.3, 1)
        mixw = np.clip(t / seconds, 0, 1)
        tail = tail * (1 - mixw) + dark * mixw
        er = np.zeros(n)
        for _ in range(density_early):
            pos = int(rng.uniform(0.004, 0.06) * SR)
            er[pos] += rng.uniform(-1, 1) * 0.6
        ir = er * 0.5 + tail * 0.08
        pd = n_samples(predelay)
        ir = np.concatenate([np.zeros(pd), ir])
        ir /= np.sqrt(np.sum(ir ** 2)) + 1e-12
        chans.append(ir)
    return np.stack(chans, axis=1) if stereo else chans[0]


def convolve_reverb(x, ir, wet=0.25):
    """Mono or stereo x with mono/stereo IR. Returns len(x)+len(ir)-1 samples."""
    if x.ndim == 1 and ir.ndim == 1:
        w = signal.fftconvolve(x, ir)
        return np.concatenate([x, np.zeros(len(ir) - 1)]) * (1 - wet) + w * wet
    if x.ndim == 1:
        x = np.stack([x, x], axis=1)
    if ir.ndim == 1:
        ir = np.stack([ir, ir], axis=1)
    out = np.zeros((len(x) + len(ir) - 1, 2))
    for c in range(2):
        out[:, c] = signal.fftconvolve(x[:, c], ir[:, c])
    dry = np.concatenate([x, np.zeros((len(ir) - 1, 2))])
    return dry * (1 - wet) + out * wet


def pan(x, p):
    """Equal-power pan of mono x; p in [-1, 1]."""
    a = (p + 1) * np.pi / 4
    return np.stack([x * np.cos(a), x * np.sin(a)], axis=1)
