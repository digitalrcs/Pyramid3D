"""Make four boot splashes from Joseph Sardin's CC0 field recording.
Source and licence https://bigsoundbank.com/shoes-in-the-water-s0690.html
python ArtSource/build_shallows.py path/to/0690.wav --out Builds/Shallows
Add --spring path/to/0913.wav for the looping wall springs (CC0, Olivier du Japon)
https://bigsoundbank.com/fountain-of-a-japanese-temple-s0913.html
Full recordings stay outside Assets. Requires NumPy and SciPy.
"""
import argparse
import hashlib
from pathlib import Path
import numpy as np
from scipy.io.wavfile import read, write
from scipy.signal import butter, resample_poly, sosfilt

SHA256 = "69b9672d3d4a62d930c404383c41112310be461b4ec0ee58fc1550a79ac2239b"


def spring(source, out):
    expected = "59fb578c0dc589b6813239991d5747916caafa0ef7d84be993df834cb3def266"
    if hashlib.sha256(source.read_bytes()).hexdigest() != expected:
        raise ValueError("Expected the stereo BWF recording 0913.wav")
    rate, field = read(source)
    part = field[12*rate:26*rate].astype(float).mean(axis=1)
    # Leave the heavier splashes to the player's boots. Fold the first two
    # seconds over the end at constant power, keeping the seam sample-continuous.
    band = butter(3, [173, 6880], btype="bandpass", fs=rate, output="sos")
    x = resample_poly(sosfilt(band, part), 147, 160)
    overlap = 2*44100
    angle = np.linspace(0, np.pi/2, overlap)
    x[-overlap:] = np.sin(angle)*x[:overlap] + np.cos(angle)*x[-overlap:]
    x = x[overlap:]
    x *= min(.73/np.max(abs(x)), .077/np.sqrt(np.mean(x*x)))
    print("spring peak", round(max(abs(x)), 3), "rms", round(np.sqrt(np.mean(x*x)), 3))
    write(out/"spring.wav", 44100, np.rint(x*32767).astype("<i2"))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("source",type=Path)
    parser.add_argument("--out",required=True,type=Path)
    parser.add_argument("--spring",type=Path)
    args = parser.parse_args()
    if hashlib.sha256(args.source.read_bytes()).hexdigest()!=SHA256:
        raise ValueError("Expected the 48 kHz mono BWF recording 0690.wav")
    rate, field = read(args.source)
    args.out.mkdir(parents=True,exist_ok=False)
    if args.spring:
        spring(args.spring, args.out)
    filt = butter(2,[90,9600],btype="bandpass",fs=rate,output="sos")
    for variant, start in enumerate((5.285,8.052,9.9,10.844)):
        x = field[round(start*rate):round((start+.71)*rate)].astype(float)
        x = resample_poly(sosfilt(filt,x),147,160)
        age = np.arange(len(x))/44100
        # Keep the small returning droplets, lose the background bed before
        # the next footfall. Retain the transient without hard clipping.
        x *= np.clip(age/.014,0,1)*np.clip((age[-1]-age)/.39,0,1)**1.6
        x *= min(.88/np.max(abs(x)),.105/np.sqrt(np.mean(x*x)))
        print("wade",variant, "peak",round(max(abs(x)),3),"rms", round(np.sqrt(np.mean(x*x)),3))
        write(args.out/("wade%d.wav"%variant),44100,np.rint(x*32767).astype("<i2"))


if __name__=="__main__":
    main()
