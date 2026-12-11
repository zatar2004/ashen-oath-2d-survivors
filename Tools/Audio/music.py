"""Procedural music for Ashen Oath: three seamless loops built from a tiny sequencer.

Loop technique: every track is rendered into a buffer that is LOOP + TAIL samples long, all
linear processing (filters, reverb) runs on that long buffer, and then everything past LOOP is
added back onto the head (circular wrap). Notes ringing over the loop point therefore continue
seamlessly into the first bar, and the loop length is an exact integer number of samples
(the tempos are chosen so a beat is an integer number of samples).
"""
import numpy as np

from dsp import (SR, n_samples, t_axis, midi_hz, db, mix_into, env_exp, env_adsr, env_curve,
                 sine, additive, saw_bl, noise, lowpass, highpass, bandpass, resonator,
                 karplus_strong, bell, reverb_ir, pan, soft_clip)
from sfx import frame_drum, war_drum, choir_voice, _horn

# chord name -> (root midi in octave 3, intervals)
CHORDS = {
    "Dm": (50, (0, 3, 7)), "C": (48, (0, 4, 7)), "Am": (45, (0, 3, 7)), "F": (53, (0, 4, 7)),
    "G": (55, (0, 4, 7)), "Em": (52, (0, 3, 7)), "E": (52, (0, 4, 7)),
}


class Song:
    def __init__(self, bpm, bars, seed, tail_seconds=6.0, beats_per_bar=4):
        spb = SR * 60.0 / bpm
        assert abs(spb - round(spb)) < 1e-9, "tempo must give an integer samples-per-beat"
        self.spb = int(round(spb))
        self.bpb = beats_per_bar
        self.loop = self.spb * beats_per_bar * bars
        self.length = self.loop + n_samples(tail_seconds)
        self.rng = np.random.default_rng(seed)
        self.tracks = {}   # name -> [stereo buffer, gain, reverb send]

    def track(self, name, gain=1.0, send=0.2):
        if name not in self.tracks:
            self.tracks[name] = [np.zeros((self.length, 2)), gain, send]
        return self.tracks[name][0]

    def place(self, name, beat, mono, pan_pos=0.0, vel=1.0, humanize=0.004):
        buf = self.tracks[name][0]
        jitter = int(self.rng.normal(0, humanize) * SR) if humanize else 0
        start = int(round(beat * self.spb)) + jitter
        start = max(0, start)
        mix_into(buf, pan(mono * vel, pan_pos), start)

    def render(self, reverb_seconds=2.4, damp=4000, master_peak_db=-3.0):
        ir = reverb_ir(self.rng, reverb_seconds, predelay=0.02, damp_hz=damp, stereo=True)
        dry = np.zeros((self.length, 2))
        send = np.zeros((self.length, 2))
        for buf, gain, s in self.tracks.values():
            dry += buf * gain
            send += buf * gain * s
        from scipy.signal import fftconvolve
        wet = np.zeros((self.length + len(ir) - 1, 2))
        for c in range(2):
            wet[:, c] = fftconvolve(send[:, c], ir[:, c])
        full = np.zeros_like(wet)
        full[: self.length] += dry
        full += wet * 0.9
        # gentle master EQ on the long buffer (linear, so it wraps cleanly)
        full = highpass(full, 28, 2)
        full = lowpass(full, 11000, 2)
        # circular wrap of everything past the loop point
        out = full[: self.loop].copy()
        rest = full[self.loop:]
        pos = 0
        while pos < len(rest):
            chunk = rest[pos: pos + self.loop]
            out[: len(chunk)] += chunk
            pos += self.loop
        out = out / (np.max(np.abs(out)) + 1e-12) * db(-1.5)
        out = soft_clip(out, 0.85)
        return out / np.max(np.abs(out)) * db(master_peak_db)


# ==============================================================================================
# instruments (mono renders)

def lute(rng, midi, seconds=1.6, bright=0.45, t60=1.3):
    x = karplus_strong(rng, float(midi_hz(midi)), seconds, brightness=bright, t60=t60, damping=0.6)
    body = resonator(x, 210, 3) * 0.25 + resonator(x, 470, 4) * 0.15
    x = x + body
    return lowpass(x, 4500) * env_curve(len(x), [(0, 1), (seconds - 0.08, 1), (seconds, 0)])


def harp(rng, midi, seconds=2.4, bright=0.6):
    x = karplus_strong(rng, float(midi_hz(midi)), seconds, brightness=bright, t60=2.2, damping=0.35)
    return lowpass(x, 6000) * env_curve(len(x), [(0, 1), (seconds - 0.1, 1), (seconds, 0)])


def drone(rng, midi, seconds, attack=1.4, release=1.6):
    """Hurdy-gurdy-like drone: soft band-limited saw, slow wheel wobble, formant body."""
    n = n_samples(seconds)
    t = t_axis(n)
    f = float(midi_hz(midi)) * (1 + 0.0015 * np.sin(2 * np.pi * 0.31 * t + rng.uniform(0, 6)))
    x = saw_bl(f, n, max_harm=24, rolloff=1.25)
    x = lowpass(x, 1400, 2) + 0.2 * resonator(x, 900, 3)
    x *= 1 + 0.06 * np.sin(2 * np.pi * 3.1 * t)       # wheel bow pulse
    return x * env_adsr(n, attack, 0.5, 0.9, release)


def pad(rng, midi_list, seconds, vowel="oh", attack=0.9, release=1.3):
    """Low choir: three slightly detuned additive voices per note, slow vibrato."""
    n = n_samples(seconds)
    t = t_axis(n)
    out = np.zeros(n)
    for m in midi_list:
        for d in (-0.006, 0.0, 0.0055):
            vib = 1 + 0.004 * np.sin(2 * np.pi * rng.uniform(4.3, 5.4) * t + rng.uniform(0, 6))
            f = float(midi_hz(m)) * (1 + d) * vib
            out += choir_voice(f, n, vowel) / 3.0
    out = lowpass(out, 3200, 2)
    return out * env_adsr(n, attack, 0.6, 0.85, release)


def recorder(rng, midi, seconds, attack=0.05):
    n = n_samples(seconds + 0.25)
    t = t_axis(n)
    vib = 1 + 0.005 * np.sin(2 * np.pi * 5.0 * t) * np.clip((t - 0.25) / 0.3, 0, 1)
    f0 = float(midi_hz(midi))
    x = additive(f0 * vib, n, [(1, 1.0), (2, 0.18), (3, 0.1), (4, 0.03)])
    breath = bandpass(noise(rng, n), f0 * 1.5, min(f0 * 4, 12000)) * 0.08
    env = env_adsr(n, attack, 0.1, 0.85, 0.2, hold=seconds)
    return lowpass((x + breath) * env, 7000)


def vielle(rng, midi, seconds, attack=0.09):
    """Bowed medieval fiddle: saw through body formants, delayed vibrato."""
    n = n_samples(seconds + 0.3)
    t = t_axis(n)
    vib = 1 + 0.0055 * np.sin(2 * np.pi * 5.4 * t) * np.clip((t - 0.2) / 0.35, 0, 1)
    f0 = float(midi_hz(midi))
    x = saw_bl(f0 * vib, n, max_harm=30, rolloff=1.1)
    x = 0.5 * x + resonator(x, 290, 2.5) * 0.6 + resonator(x, 1050, 3) * 0.5 + resonator(x, 2600, 4) * 0.25
    env = env_adsr(n, attack, 0.15, 0.8, 0.25, hold=seconds)
    return lowpass(x * env, 4200, 2)


def tolling_bell(midi, seconds=3.5, bright=0.5):
    return bell(float(midi_hz(midi)), seconds, decay=seconds * 0.8, bright=bright)


def shaker(rng, seconds=0.09):
    n = n_samples(seconds)
    return highpass(noise(rng, n), 6000, 2) * env_exp(n, seconds * 0.7, 0.004)


def chord_notes(name, octave_shift=0):
    root, ivs = CHORDS[name]
    return [root + 12 * octave_shift + i for i in ivs]


# ==============================================================================================
# helpers for patterns

def melody(song, track, inst, notes, start_beat, pan_pos=0.0, vel=1.0, legato=0.95):
    """notes: [(midi or None, beats)], placed consecutively from start_beat."""
    b = start_beat
    sec_per_beat = song.spb / SR
    for m, beats in notes:
        if m is not None:
            dur = beats * sec_per_beat * legato
            song.place(track, b, inst(song.rng, m, dur), pan_pos, vel)
        b += beats
    return b


def drone_span(song, track, midis, bar0, bars, overlap=1.5, pan_pos=0.0, vel=1.0):
    secs = bars * song.bpb * song.spb / SR + overlap
    for i, m in enumerate(midis):
        song.place(track, bar0 * song.bpb - overlap * 0.5 * SR / song.spb if bar0 > 0 else 0,
                   drone(song.rng, m, secs), pan_pos + (0.25 if i % 2 else -0.25), vel, humanize=0)


# ==============================================================================================
# music_menu: ~60 s, calm, D dorian, 72 bpm, 18 bars

def music_menu():
    s = Song(bpm=72, bars=18, seed=101)
    s.track("drone", 0.16, 0.3)
    s.track("harp", 0.42, 0.35)
    s.track("bass", 0.35, 0.2)
    s.track("pad", 0.2, 0.5)
    s.track("lead", 0.33, 0.4)
    s.track("bell", 0.16, 0.6)
    s.track("drum", 0.32, 0.25)
    prog = ["Dm", "C", "Dm", "Am", "F", "C", "G", "Dm"] * 2 + ["Dm", "C"]

    for bar0 in range(0, 18, 4):
        drone_span(s, "drone", [38, 45], bar0, min(4, 18 - bar0))

    arp = [0, 1, 2, 4, 5, 4, 2, 1]   # indices into a two-octave chord-tone ladder
    for bar, ch in enumerate(prog):
        notes = chord_notes(ch)
        ladder = notes + [n + 12 for n in notes] + [notes[0] + 24]
        thin = bar >= 16
        for i, k in enumerate(arp):
            if thin and i % 2:
                continue
            vel = (0.9 if i == 0 else 0.6 + 0.15 * (i % 2 == 0)) * (0.8 if thin else 1.0)
            s.place("harp", bar * 4 + i * 0.5, harp(s.rng, ladder[k] + 12, 2.2), 0.25, vel)
        root = CHORDS[ch][0] - 12
        s.place("bass", bar * 4, lute(s.rng, root, 2.6, bright=0.35, t60=1.8), -0.15, 0.9)
        s.place("bass", bar * 4 + 2, lute(s.rng, root + 7, 2.0, bright=0.35, t60=1.6), -0.15, 0.6)
        if 4 <= bar < 16:
            s.place("drum", bar * 4, frame_drum(s.rng, 0.8, pitch=0.95), -0.1, 0.8)
            s.place("drum", bar * 4 + 2.5, frame_drum(s.rng, 0.3, tek=True), 0.2, 0.35)
            s.place("drum", bar * 4 + 3, frame_drum(s.rng, 0.6, pitch=0.95), -0.1, 0.45)
        if 8 <= bar < 16:
            s.place("pad", bar * 4, pad(s.rng, chord_notes(ch), 4 * 60 / 72 + 1.2), 0.0, 1.0)
        if bar % 4 == 0:
            s.place("bell", bar * 4, tolling_bell(CHORDS[ch][0] + 36, 3.5, 0.4), 0.4, 0.8)

    tune = [(69, 2), (67, 1), (65, 1),
            (64, 1.5), (65, 0.5), (67, 2),
            (69, 1), (72, 1), (74, 2),
            (72, 1), (69, 1), (64, 2),
            (65, 1), (69, 1), (72, 1.5), (69, 0.5),
            (67, 2), (64, 2),
            (71, 1.5), (69, 0.5), (67, 1), (71, 1),
            (69, 1), (64, 1), (62, 2)]
    melody(s, "lead", lambda r, m, d: recorder(r, m + 12, d), tune, 8 * 4, pan_pos=-0.1)
    # bells echo the phrase endings
    for bar, m in [(9, 79), (11, 76), (13, 76), (15, 74)]:
        s.place("bell", bar * 4 + 2, tolling_bell(m + 12, 2.5, 0.3), 0.45, 0.5)
    return s.render(reverb_seconds=2.8, damp=3800)


# ==============================================================================================
# music_arena: ~90 s, driving, A aeolian, 120 bpm, 45 bars

def music_arena():
    s = Song(bpm=120, bars=45, seed=202)
    s.track("drone", 0.12, 0.25)
    s.track("lute", 0.34, 0.2)
    s.track("drum", 0.5, 0.15)
    s.track("shaker", 0.07, 0.1)
    s.track("pad", 0.17, 0.45)
    s.track("lead", 0.3, 0.3)
    s.track("bell", 0.13, 0.5)

    prog = (["Am"] * 4
            + ["Am", "Am", "G", "G", "F", "F", "Em", "Em", "Am", "Am", "G", "G", "F", "F", "E", "E"]
            + ["F", "F", "G", "G", "Am", "Am", "Em", "Em", "F", "F", "G", "G", "Am", "Am", "Am", "Am"]
            + ["Dm", "Dm", "Am", "Am", "Dm", "Dm", "E", "E"]
            + ["E"])
    assert len(prog) == 45

    for bar0 in range(0, 36, 4):
        drone_span(s, "drone", [33, 40], bar0, 4)
    drone_span(s, "drone", [38, 45], 36, 8)
    drone_span(s, "drone", [40, 47], 44, 1, overlap=1.0)

    maqsum = [(0, "D", 1.0), (0.5, "T", 0.55), (1.5, "T", 0.6), (2, "D", 0.8), (3, "T", 0.65)]
    for bar, ch in enumerate(prog):
        b0 = bar * 4
        root = CHORDS[ch][0] - 12           # octave 2
        third = CHORDS[ch][1][1]
        section_b = 20 <= bar < 36
        bridge = 36 <= bar < 44
        fill = bar == 44
        # lute ostinato (8ths)
        if bridge:
            offs = [0, 7, 12, 7]
            for i, o in enumerate(offs):
                s.place("lute", b0 + i, lute(s.rng, root + 12 + o, 1.4, bright=0.4), -0.2, 0.7)
        else:
            offs = [0, 12, 7, 12, 0, 12, 7, 12] if not section_b else [0, 7, 12, 7, 12, 7, 12 + third, 7]
            for i, o in enumerate(offs):
                vel = 1.0 if i in (0, 4) else 0.7
                s.place("lute", b0 + i * 0.5, lute(s.rng, root + o, 0.9, bright=0.42, t60=0.9), -0.2, vel)
        # drums
        if bridge:
            s.place("drum", b0, frame_drum(s.rng, 0.8), 0.0, 0.8)
            s.place("drum", b0 + 2, frame_drum(s.rng, 0.6), 0.0, 0.5)
            s.place("drum", b0 + 3, frame_drum(s.rng, 0.3, tek=True), 0.25, 0.35)
        elif fill:
            s.place("drum", b0, frame_drum(s.rng, 0.8), 0.0, 1.0)
            s.place("drum", b0 + 1.5, frame_drum(s.rng, 0.8), 0.0, 0.8)
            for i in range(8):
                s.place("drum", b0 + 2 + i * 0.25, frame_drum(s.rng, 0.25, tek=True), 0.25, 0.35 + 0.07 * i)
        else:
            phrase_end = (bar % 4 == 3) and bar >= 4
            for pos, kind, vel in maqsum:
                if phrase_end and pos >= 2:
                    continue
                if kind == "D":
                    s.place("drum", b0 + pos, frame_drum(s.rng, 0.7), 0.0, vel)
                else:
                    s.place("drum", b0 + pos, frame_drum(s.rng, 0.3, tek=True), 0.25, vel * 0.8)
            if phrase_end:
                s.place("drum", b0 + 2, frame_drum(s.rng, 0.7), 0.0, 0.8)
                for i in range(6):
                    s.place("drum", b0 + 2.5 + i * 0.25, frame_drum(s.rng, 0.25, tek=True), 0.25, 0.3 + 0.06 * i)
            if bar >= 4:
                for i in range(8):
                    s.place("shaker", b0 + i * 0.5 + 0.25, shaker(s.rng), 0.5, 0.6 + 0.4 * (i % 2))
        # pads in B and bridge
        if (section_b or bridge) and bar % 2 == 0:
            s.place("pad", b0, pad(s.rng, chord_notes(ch), 8 * 0.5 + 1.3, vowel="ah"), 0.0, 1.0)
        if bar % 4 == 0 and bar >= 20:
            s.place("bell", b0, tolling_bell(CHORDS[ch][0] + 24, 3.0, 0.45), 0.4, 0.7)

    phrase_a = [(76, 2), (74, 1), (72, 1), (71, 1), (72, 1), (69, 2),
                (71, 1.5), (72, 0.5), (74, 1), (71, 1), (67, 1), (69, 1), (71, 2),
                (72, 2), (69, 1), (72, 1), (77, 2), (76, 1), (74, 1),
                (76, 1.5), (74, 0.5), (72, 1), (71, 1)]
    end1 = [(71, 3), (None, 1)]
    end2 = [(76, 1), (74, 1), (72, 1), (71, 1), (71, 1), (69, 1), (68, 2)]
    b = melody(s, "lead", vielle, phrase_a + end1, 4 * 4, pan_pos=0.1, vel=0.9)
    melody(s, "lead", vielle, phrase_a[:-4] + end2, b, pan_pos=0.1, vel=0.9)

    phrase_b = [(72, 2), (77, 2), (76, 2), (74, 2),
                (74, 2), (79, 2), (77, 1), (76, 1), (74, 2),
                (76, 3), (72, 1), (69, 4),
                (71, 2), (76, 2), (79, 2), (76, 2),
                (77, 2), (81, 2), (79, 1), (77, 1), (76, 2),
                (74, 2), (79, 2), (74, 1), (72, 1), (71, 2),
                (72, 2), (76, 2), (74, 1), (72, 1), (71, 2),
                (69, 4), (None, 4)]
    melody(s, "lead", recorder, phrase_b, 20 * 4, pan_pos=-0.1, vel=0.85)

    bridge_line = [(74, 4), (77, 2), (76, 2), (72, 4), (76, 2), (69, 2),
                   (74, 4), (77, 2), (81, 2), (80, 4), (76, 4)]
    melody(s, "lead", lambda r, m, d: vielle(r, m - 12, d, attack=0.2), bridge_line, 36 * 4, pan_pos=0.1, vel=0.8)
    return s.render(reverb_seconds=2.2, damp=4200)


# ==============================================================================================
# music_boss: ~60 s, faster and darker, E phrygian, 140 bpm, 35 bars

def music_boss():
    s = Song(bpm=140, bars=35, seed=303)
    s.track("drone", 0.15, 0.25)
    s.track("ostinato", 0.33, 0.15)
    s.track("war", 0.62, 0.2)
    s.track("drum", 0.36, 0.12)
    s.track("pad", 0.2, 0.45)
    s.track("lead", 0.3, 0.3)
    s.track("bell", 0.16, 0.5)

    prog = (["Em"] * 4
            + ["Em", "Em", "F", "F", "Em", "Em", "Dm", "Dm", "Em", "Em", "F", "F", "G", "G", "F", "F"]
            + ["Am", "Am", "F", "F", "Dm", "Dm", "Em", "Em", "F", "F", "Em", "Em"]
            + ["Em", "F", "Em"])
    assert len(prog) == 35

    for bar0 in range(0, 35, 4):
        drone_span(s, "drone", [28, 40], bar0, min(4, 35 - bar0), overlap=1.0)   # E1+E2: a B drone would put F# (its 3rd harmonic) against phrygian F

    for bar, ch in enumerate(prog):
        b0 = bar * 4
        root = CHORDS[ch][0] - 12
        intro = bar < 4
        section_b = 20 <= bar < 32
        fill = bar >= 32
        # menacing low ostinato with the phrygian half step
        offs = [0, 0, 12, 0, 1, 0, 12, 7]
        for i, o in enumerate(offs):
            vel = 1.0 if i in (0, 4) else 0.65
            s.place("ostinato", b0 + i * 0.5, lute(s.rng, root + o, 0.7, bright=0.5, t60=0.6), -0.15, vel)
        # war drums: DUM . . da DUM . (da)
        s.place("war", b0, war_drum(s.rng, 1.0), 0.0, 1.0)
        s.place("war", b0 + 1.5, war_drum(s.rng, 0.6, pitch=1.15), -0.2, 0.55)
        s.place("war", b0 + 2, war_drum(s.rng, 1.0), 0.0, 0.85)
        if not intro:
            s.place("war", b0 + 3.5, war_drum(s.rng, 0.5, pitch=1.15), 0.2, 0.5)
            for i in range(8):
                if i % 2:
                    s.place("drum", b0 + i * 0.5, frame_drum(s.rng, 0.25, tek=True), 0.3, 0.55)
            if section_b or fill:
                for i in range(16):
                    if i % 4 == 1 or i % 4 == 3:
                        s.place("drum", b0 + i * 0.25, frame_drum(s.rng, 0.2, tek=True), -0.3, 0.3)
        if fill and bar == 34:
            for i in range(8):
                s.place("war", b0 + 2 + i * 0.25, war_drum(s.rng, 0.4, pitch=1.2), 0.0, 0.4 + 0.07 * i)
        # choir pads
        if not intro and bar % 2 == 0:
            s.place("pad", b0, pad(s.rng, chord_notes(ch, -1) + [CHORDS[ch][0]], 8 * 60 / 140 + 1.2,
                                   vowel="ah", attack=0.6), 0.0, 1.0)
        if bar % 4 == 0 and (intro or fill or bar % 8 == 0):
            s.place("bell", b0, tolling_bell(40, 4.0, 0.35), 0.35, 0.9)

    counter = [(76, 4), (77, 4), (76, 2), (74, 2), (72, 4), (71, 4), (72, 4), (74, 2), (72, 2), (71, 4)]
    melody(s, "lead", lambda r, m, d: vielle(r, m, d, attack=0.15), counter, 12 * 4, pan_pos=0.15, vel=0.7)
    horn_line = [(64, 2), (69, 2), (72, 3), (71, 1),
                 (69, 2), (65, 2), (69, 1), (67, 1), (65, 2),
                 (62, 2), (65, 2), (69, 3), (67, 1),
                 (65, 2), (64, 2), (64, 4),
                 (72, 2), (69, 2), (77, 2), (76, 2),
                 (74, 1), (72, 1), (71, 2), (67, 1), (65, 1), (64, 2)]
    melody(s, "lead", lambda r, m, d: _horn(r, m, d + 0.25, a=0.06, r=0.25, bright=0.8),
           horn_line, 20 * 4, pan_pos=-0.05, vel=0.8, legato=0.92)
    return s.render(reverb_seconds=2.0, damp=3500)


# id -> (bpm, scale pitch classes) used by the analysis in make_audio.py
INFO = {
    "music_menu": (72, {2, 4, 5, 7, 9, 11, 0}),     # D dorian
    "music_arena": (120, {9, 11, 0, 2, 4, 5, 7}),   # A aeolian (+G# in the E chords)
    "music_boss": (140, {4, 5, 7, 9, 11, 0, 2}),    # E phrygian
}

MUSIC = {
    "music_menu": music_menu,
    "music_arena": music_arena,
    "music_boss": music_boss,
}
