"""Generate the neutronium radar sounds into Sounds/: a sonar ping, a found chime and a lost buzz.

Run from the mod root: python Scripts/neutro_sounds.py
"""
import os
import wave

import numpy as np

RATE = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Sounds")


def t(seconds):
    return np.arange(int(RATE * seconds)) / RATE


def envelope(n, attack, tau):
    x = np.arange(n) / RATE
    env = np.exp(-x / tau)
    a = int(RATE * attack)
    if a > 0:
        env[:a] *= np.linspace(0.0, 1.0, a)
    return env


def blip(freq, seconds, attack, tau):
    x = t(seconds)
    return np.sin(2 * np.pi * freq * x) * envelope(len(x), attack, tau)


def ping():
    total = np.zeros(int(RATE * 0.7))
    base = blip(1400, 0.7, 0.005, 0.12) + 0.25 * blip(2800, 0.7, 0.005, 0.06)
    for delay, gain in ((0.0, 1.0), (0.18, 0.35), (0.36, 0.15)):
        start = int(RATE * delay)
        total[start:] += gain * base[: len(total) - start]
    return total


def found():
    total = np.zeros(int(RATE * 0.5))
    for start, freq in ((0.0, 880), (0.14, 1320)):
        note = blip(freq, 0.36, 0.004, 0.11) + 0.3 * blip(freq * 2, 0.36, 0.004, 0.06)
        s = int(RATE * start)
        end = min(len(total), s + len(note))
        total[s:end] += note[: end - s]
    return total


def lost():
    x = t(0.35)
    freq = np.linspace(300, 140, len(x))
    phase = 2 * np.pi * np.cumsum(freq) / RATE
    square = np.sign(np.sin(phase))
    # One-pole low-pass to take the edge off the square wave.
    smooth = np.zeros_like(square)
    alpha = 0.18
    for i in range(1, len(square)):
        smooth[i] = smooth[i - 1] + alpha * (square[i] - smooth[i - 1])
    env = np.ones(len(x))
    attack = int(RATE * 0.005)
    env[:attack] = np.linspace(0.0, 1.0, attack)
    fade = int(RATE * 0.03)
    env[-fade:] = np.linspace(1.0, 0.0, fade)
    return smooth * env


def write(name, samples):
    peak = np.max(np.abs(samples))
    samples = samples / peak * (10 ** (-3 / 20))
    data = (samples * 32767).astype("<i2").tobytes()
    path = os.path.join(OUT, name + ".wav")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data)
    print(f"{path}: {os.path.getsize(path)} bytes")


if __name__ == "__main__":
    write("BOR_NeutroPing", ping())
    write("BOR_NeutroFound", found())
    write("BOR_NeutroLost", lost())
