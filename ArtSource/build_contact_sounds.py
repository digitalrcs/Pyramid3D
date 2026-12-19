"""Offline synthesis of Pyramid 3D impacts. Python 3, NumPy and SciPy.

Run after build_sounds_v3/v4, staging with --out Builds/Contact.
The two gun reports replace the earlier synthesized takes. All samples
are deterministic mono PCM at 44.1 kHz, with no source recordings.
"""
import argparse
from pathlib import Path

import numpy as np
from scipy.io.wavfile import write
from scipy.signal import butter, fftconvolve, sosfilt

RATE = 44100


class Take:
    def __init__(self, width, seed):
        self.rng = np.random.default_rng(seed)
        self.t = np.arange(round(width * RATE)) / RATE
        self.track = self.t * 0

    def envelope(self, delay, duration, attack):
        age = np.maximum(self.t-delay, 0)
        return age, -np.expm1(-age/attack) * np.exp(-age/duration)

    def noise(self, gain, band, decay, delay=0, attack=.0005):
        samples = self.rng.standard_normal(self.t.size)
        signal = sosfilt(butter(2,band,btype="bandpass",fs=RATE,output="sos"),samples)
        self.track += gain * self.envelope(delay,decay,attack)[1] * signal / np.std(signal)

    def mode(self, gain, frequency, decay, delay=0, sweep=0, attack=.0004):
        age, envelope = self.envelope(delay,decay,attack)
        phase = 2 * np.pi * (frequency*age - sweep * .018 * np.expm1(-age/.018))
        self.track += gain * np.sin(phase) * envelope

    def room(self, spread):
        # Short asymmetric early reflections followed by a diffuse,
        # faster-damped high end. No periodic delay train.
        dry = self.track.copy()
        for time, volume in ((.012,.21),(.0221,-.15),(.0373,.11),(.0602,-.08)):
            i = round(time * RATE)
            self.track[i:] += volume * dry[:-i]
        tail = self.rng.standard_normal(len(dry))*np.exp(-self.t/spread)
        tail[:int(.018*RATE)] = 0
        tail = sosfilt(butter(2,3600,fs=RATE,output="sos"),tail)
        tail *= .48 / np.linalg.norm(tail)
        self.track += fftconvolve(dry,tail)[:len(dry)]

    def save(self, directory, name, spread=.068):
        self.room(spread)
        x = sosfilt(butter(2,37,btype="high",fs=RATE,output="sos"),self.track)
        # Leave a little headroom for simultaneous weapon and impact cues.
        x = np.tanh(x*1.65/np.quantile(np.abs(x),.9994))
        x *= .86 * np.clip((self.t[-1]-self.t)/.024,0,1)
        assert np.all(np.isfinite(x)) and np.max(np.abs(x)) <= .861
        print(name, "RMS dB", round(10*np.log10(np.mean(x*x)),1))
        write(directory / (name+".wav"),RATE,np.rint(x*32767).astype("<i2"))


def strike(directory, source, surface, seed):
    shot, edge = source=="bullet", source=="blade"
    take = Take(.72 if surface=="metal" else .49,seed)
    # Give the report a short head start so the hit can be located in space.
    at = .068 if shot else .001
    if shot:
        take.noise(1.05,(1700,9700),.006,at,.00009)
        take.mode(.88,310,.013,at,430)
        take.noise(.45,(540,2530),.021,at)
    elif source=="arrow":
        # The point snaps against the surface, then the flexible wooden shaft
        # vibrates. Wood holds the tip, other surfaces give a sharper rebound.
        held = surface=="wood"
        take.noise(.43 if held else .71,(1520,6820),.004,at,.00011)
        take.mode(.44,426,.012,at,196)
        take.mode(.40 if held else .24,121,.063,at+.004,56)
        take.mode(.23,312,.047,at+.005,11)
        take.noise(.24,(300,1610),.015,at+.006)
        if not held:
            take.noise(.21,(910,3360),.006,at+.032)
            take.mode(.21,741,.012,at+.032,56)
    elif edge:
        take.noise(.66,(1250,6750),.008,at)
        # Short glancing ring. Let the surface carry the longer decay.
        take.mode(.16,1320,.044,at,.7)
        take.mode(.13,2916,.029,at,.3)
    else:
        take.mode(.65,87,.024,at,116)
        take.noise(.44,(80,245),.032,at,.002)
        take.noise(.28,(500,1570),.01,at)
        take.noise(.40,(1210,3740),.006,at+.0002)
    bright = 1 if shot or edge else .76
    if surface=="stone":
        take.mode(.78,174,.017,at,120)
        take.noise(.52,(370,985),.021,at)
        take.noise(.37,(3190,6890),.010,at+.001)
        take.mode(.29,687,.014,at,106)
        # Small loose grains rebound after the primary knock.
        for t,amp in ((.048,.18),(.091,.13),(.132,.065)):
            take.noise(amp*bright,(1550,4060),.008,at+t)
        for i in range(19 if shot else 8):
            t = at + take.rng.uniform(.004,.129)
            f = take.rng.uniform(1250,6900)
            take.noise(.18*bright*(1-i*.026),(f*.72,f*1.25),.0038,t)
            take.mode(.1*bright,f*.71,.005,t)
        if shot:
            take.mode(.39,1822,.01,at,2900)
            take.noise(.29,(2450,7800),.052,at+.006)
    elif surface=="wood":
        # Two panels of a hollow chest sympathetically resonate.
        for hz,g in ((103,.86),(210,.71),(370,.59),(598,.26),(816,.18)):
            take.mode(g,hz,.078 if hz<400 else .044,at,hz*.023)
        take.noise(.34,(310,655),.037,at)
        take.mode(.33,244,.039,at+.052,31)
        take.noise(.34,(220,550),.029,at+.042)
        for i in range(8 if shot else 3):
            t=at+take.rng.uniform(.003,.085)
            take.noise(.27*bright,(1050,4860),.004,t)
            take.mode(.32*bright,take.rng.uniform(335,610),.012,t,106)
    elif surface=="metal":
        take.noise(.47,(194,676),.038,at)
        take.mode(.51,222,.031,at,26)
        for i,hz in enumerate((349,647,873,1487,1916,3277)):
            take.mode(bright*.31/(1+.19*i),hz,.079-i*.009,at)
            take.mode(bright*.13,hz*1.023,.085-i*.009,at+.0003)
        take.noise(.46*bright,(889,6543),.028,at)
        if shot:
            take.mode(.28,2240,.043,at+.006,1803)
    else:
        # Clay resonance under the existing cascade of broken fragments.
        for f in (461,946,1282,2350):
            take.mode(.49*bright,f,.069,at)
            take.mode(.15*bright,f*.991,.06,at+.003)
        take.noise(.27,(635,5460),.051,at)
    take.save(directory,source+"_"+surface)


def punch(directory):
    # Air and a sleeve, leaving room for the contact about 100 ms in.
    take=Take(.26,3586)
    take.noise(.7,(150,440),.037,.003,.036)
    take.noise(.27,(410,1330),.033,.014,.019)
    take.noise(.16,(1780,4020),.022,.029,.014)
    take.save(directory,"fist_swing",.038)


def report(directory, shotgun):
    take=Take(1.29 if shotgun else 1.05, 713 if shotgun else 123)
    take.noise(.72,(1900,9900),.005,0,.00009)
    take.mode(.56,1241,.008,0,130)
    at=.007
    for i in range(2 if shotgun else 1):
        start=at+.0163*i
        scale=1 if i==0 else .67
        take.noise((1.03 if shotgun else 1.53)*scale,(410,7910),.016,start,.00012)
        if not shotgun:
            take.noise(.81,(890,4220),.023,start+.003)
            take.mode(.38,2261,.014,start+.008,181)
        take.noise(1.02*scale,(114,589),.052 if shotgun else .036,start)
        take.noise((1.19 if shotgun else .6)*scale,(55,178),.118 if shotgun else .039,start,.0017)
        take.mode(1.29*scale,61 if shotgun else 126,.045,start,183)
        take.noise(.28*scale,(205,2310),.089,start+.012,.004)
        take.noise(.25*scale,(129,487),.155 if shotgun else .065,start+.047,.014)
    for start,pitch in ((.128,1279),(.188,924),(.213,1580)):
        take.noise(.17,(1420,5900),.003,start)
        take.mode(.32 if not shotgun else .22,pitch,.009,start)
    take.save(directory,"shotgun_blast" if shotgun else "pistol_shot",.178 if shotgun else .096)


if __name__ == "__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--out",type=Path,required=True)
    out=parser.parse_args().out.resolve()
    out.mkdir(parents=True,exist_ok=True)
    for i,source in enumerate(("fist","blade","bullet","arrow")):
        for j,surface in enumerate(("stone","wood","metal","clay")):
            strike(out,source,surface,737+10*i+j)
    punch(out)
    for shotgun in (False,True):
        report(out,shotgun)
