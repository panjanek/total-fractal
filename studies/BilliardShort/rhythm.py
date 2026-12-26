"""Check the Short's beat grid by measuring spectral flux in six bands."""

import argparse
import subprocess as sp

import numpy as np
from settings import BAR, RECIPE


def onsets(track):
    rate = 12000
    raw = sp.check_output(
        ["ffmpeg", "-v", "error", "-i", track, "-t", "80", "-ac", "1", "-ar", str(rate), "-f", "f32le", "-"]
    )
    samples = np.frombuffer(raw, dtype="f")
    windows = np.lib.stride_tricks.sliding_window_view(samples, 960)[::60]
    bins = [2, 10, 22, 55, 120, 255, 480]
    spectra = []
    for i in range(0, len(windows), 1000):
        spectra.append(np.abs(np.fft.rfft(windows[i : i + 1000] * np.hanning(960), axis=1)))
    magnitude = np.vstack(spectra) ** 0.6
    positive = np.maximum(0, magnitude[3:] - magnitude[:-3])
    bands = np.stack([positive[:, a:b].sum(axis=1) for a, b in zip(bins, bins[1:])], axis=1)
    # Centre of the 80 ms window plus half the interval between spectra.
    times = np.arange(len(bands)) * 0.005 + 0.0475
    return times, (bands / np.maximum(bands.mean(0), 1e-10)).mean(1)


def measure(track):
    t, signal = onsets(track)
    sample = signal[(t > 28) & (t < 80)]
    spectrum = np.abs(np.fft.rfft(sample - sample.mean(), n=256000))
    bpm = np.fft.rfftfreq(256000, 0.005) * 60
    region = (bpm > 90) & (bpm < 145)
    print(f"Strongest pulse between 90 and 145 BPM: {bpm[region][spectrum[region].argmax()]:.2f} BPM")
    for i in range(16):
        time = RECIPE["start"] + i * BAR
        idx = np.flatnonzero(abs(t - time) < 0.08)
        peak = t[idx[signal[idx].argmax()]]
        print(f"Bar {i + 1:2d}   cut {time:.3f} s   attack {peak:.3f} s")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("music")
    measure(parser.parse_args().music)
