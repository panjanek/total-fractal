"""Measure the pulse and phrase lengths of the local recording."""

import argparse
import json
import subprocess as sp

import numpy as np


def envelope(track):
    raw = sp.check_output(["ffmpeg", "-loglevel", "error", "-i", str(track), "-vn",
                           "-ar", "16000", "-ac", "1", "-f", "f32le", "-"])
    signal = np.frombuffer(raw, "<f4")
    n, hop = 2048, 80
    windows = np.lib.stride_tricks.sliding_window_view(np.pad(signal, n // 2), n)[::hop]
    bands = [(25, 145), (145, 480), (480, 2100), (2100, 7500)]
    freq = np.fft.rfftfreq(n, 1 / 16000)
    flux = []
    for j in range(0, len(windows) - 3, 512):
        bins = np.log1p(5 * np.abs(np.fft.rfft(windows[j:j + 515] * np.hanning(n), axis=1)))
        inc = np.maximum(0, bins[3:] - bins[:-3])
        flux.append([inc[:, (freq >= lo) & (freq < hi)].mean(1) for lo, hi in bands])
    d = np.hstack(flux)
    d /= np.maximum(1e-10, np.quantile(d, .96, axis=1, keepdims=True))
    return d.mean(0), signal


def measure(track):
    d, signal = envelope(track)
    d -= d.mean()
    # 200 envelope samples per second. Search around the expected long pulse.
    freq = np.fft.rfftfreq(2**19, .005)
    fft = np.abs(np.fft.rfft(d, n=2**19))
    primary = freq[np.argmax(fft * ((freq > .75) & (freq < 1.5)))]
    power = np.abs(np.fft.rfft(d, n=2**18)) ** 2
    corr = np.fft.irfft(power)
    scores = {n: round(float(corr[round(n * 200 / primary)] / corr[0]), 4) for n in range(1, 9)}
    blocks = [signal[i:i + 32 * 16000] for i in range(0, len(signal), 32 * 16000)]
    return dict(seconds=len(signal) / 16000, pulse_hz=round(float(primary), 5),
                strongest_hz=round(float(freq[np.argmax(fft)]), 5),
                autocorrelation=scores, group_seconds=max(scores, key=scores.get),
                rms_db_per_32s=[round(float(10 * np.log10(np.mean(x ** 2) + 1e-12)), 2) for x in blocks])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("music")
    print(json.dumps(measure(parser.parse_args().music), indent=2))
