"""Render the original Wreck Rewind title and four synchronized district scores."""
from dataclasses import dataclass
from pathlib import Path
import argparse
import wave

import numpy as np

RATE = 44100
TAU = 2 * np.pi
STEMS = ("Bed", "Drive", "Chain")
MINOR = (0, 3, 7, 10, 14)
MAJOR = (0, 4, 7, 11, 14)
DOM = (0, 4, 7, 10, 14)
SUS = (0, 5, 7, 10, 14)


@dataclass(frozen=True)
class Score:
    name: str
    bpm: int
    bars: int
    chords: tuple
    bass: tuple
    kick: tuple
    snare: tuple
    lead: tuple
    color: int
    swing: float


# The first four-note figure recurs as an answer in the district scores.
SCORES = (
    Score("title", 104, 24, ((38, MINOR), (34, MAJOR), (41, MAJOR), (36, SUS),
                             (38, MINOR), (45, MINOR), (43, MINOR), (36, DOM)),
          ((0, 0), (2.5, 7)), (0, 2), (3,), ((0, 0), (.75, 1), (1.5, 2), (2.75, 1)), 0, .035),
    Score("kyoto", 118, 28, ((38, MINOR), (38, MINOR), (43, MINOR), (36, DOM),
                             (41, MAJOR), (34, MAJOR), (43, MINOR), (45, SUS)),
          ((0, 0), (.75, 0), (1.5, 7), (2, 0), (2.75, 12), (3.5, 7)),
          (0, 1.5, 2.5), (1, 3), ((0, 0), (.75, 1), (1.5, 2), (2.75, 1), (3.5, 4)), 0, .050),
    Score("matsumoto", 112, 28, ((40, MINOR), (40, MINOR), (41, MAJOR), (38, MINOR),
                                (36, MAJOR), (41, MAJOR), (43, DOM), (40, SUS)),
          ((0, 0), (.5, 0), (1.25, 12), (2, 0), (2.5, 7), (3.25, 0), (3.75, -2)),
          (0, 1, 2, 2.75), (1.5, 3), ((0, 2), (.5, 0), (1.75, 3), (2.5, 2), (3.25, 1)), 1, .013),
    Score("hakodate", 132, 32, ((33, MINOR), (43, MAJOR), (38, DOM), (40, MINOR),
                                (41, MAJOR), (43, MAJOR), (38, DOM), (40, SUS)),
          ((0, 0), (1.0, 7), (1.75, 12), (2.5, 0), (3.25, 10)),
          (0, .75, 2.5, 3.25), (1, 3), ((0, 4), (1.25, 2), (1.75, 1), (2.5, 3), (3.5, 2)), 2, .070),
    Score("onomichi", 126, 30, ((34, MINOR), (37, MAJOR), (42, MAJOR), (44, SUS),
                                (41, MINOR), (42, MAJOR), (46, DOM), (41, SUS)),
          ((0, 0), (.75, 7), (1.5, 12), (2.25, 0), (2.75, 7), (3.5, 10)),
          (0, 1.75, 2.5), (1, 3), ((0, 0), (.5, 1), (1.25, 2), (2, 4), (3.25, 3)), 3, .032),
)


def times(seconds):
    return np.arange(round(seconds * RATE), dtype=np.float64) / RATE


def envelope(t, attack=.005, release=.028):
    return np.clip(np.minimum(t / attack, (t[-1] - t) / release), 0, 1)


def pitched(midi, seconds, voice, color=0):
    t = times(seconds)
    p = TAU * t * 440 * 2 ** ((midi - 69) / 12)
    if voice == "bass":
        return (np.sin(p) + (.28 + color*.07)*np.sin(2*p)*np.exp(-5*t)
                + (.14 + color*.04)*np.sin(3*p)*np.exp(-9*t)) * np.exp(-(2.2 + color*.2)*t) * envelope(t)
    if voice == "pad":
        tone = np.sin(p) + .38*np.sin(p*1.0021) + .22*np.sin(p*.9978) + .13*np.sin(p*2)
        return tone * (.94 + .06*np.sin(TAU*.78*t)) * envelope(t, .19, .30)
    if voice == "stab":
        return (np.sin(p) + .33*np.sin(p*2.001)*np.exp(-8*t)
                + .17*np.sin(p*3.003)*np.exp(-16*t)) * np.exp(-6*t) * envelope(t)
    bright = (1.02, 1.65, .62, 1.38)[color]
    speed = (5.3, 7.7, 3.8, 6.7)[color]
    bent = p + .056*np.sin(TAU*4.8*t)*np.minimum(t*5, 1)
    tone = np.sin(bent + bright*np.exp(-14*t)*np.sin(p*(2.01 if color!=1 else 3.0)))
    return (tone + .24*np.sin(p*2)*np.exp(-7*t)) * np.exp(-speed*t) * envelope(t)


def drum(voice, seed, color):
    durations = {"kick": .33, "snare": .24, "hat": .105, "tom": .28}
    t = times(durations[voice])
    rng = np.random.default_rng(seed)
    white = rng.uniform(-1, 1, len(t))
    air = white.copy()
    air[1:] -= white[:-1] * .81
    if voice == "kick":
        phase = TAU * ((48+color*2)*t + 64*(1-np.exp(-36*t))/36)
        result = np.tanh(1.6*np.sin(phase))*np.exp(-14*t) + .13*air*np.exp(-99*t)
    elif voice == "snare":
        body = np.sin(TAU*(176-color*8)*t)*np.exp(-27*t)
        result = .50*body + .64*air*np.exp(-(20+color*2)*t)
    elif voice == "tom":
        result = np.sin(TAU*(93*t + .95*(1-np.exp(-36*t))))*np.exp(-12*t) + .08*air*np.exp(-70*t)
    else:
        result = (.56*air+.19*np.sin(TAU*7364*t))*np.exp(-46*t)
    return result * envelope(t, .0015, .016)


def add(stem, time, signal, level, pan=0):
    start = round(time * RATE) % len(stem)
    levels = level * np.sqrt(((1 - pan) / 2, (1 + pan) / 2))
    mix = signal[:, None] * levels
    end = min(len(stem), start + len(mix))
    stem[start:end] += mix[:end-start]
    extra = len(mix) - end + start
    if extra:
        stem[:extra] += mix[-extra:]


def mix_stems(score):
    beat = 60 / score.bpm
    bar_length = beat * 4
    frames = round(score.bars * bar_length * RATE)
    bed, drive, chain = [np.zeros((frames, 2), dtype=np.float32) for _ in STEMS]
    title = score.name == "title"
    for bar in range(score.bars):
        start = bar * bar_length
        root, chord = score.chords[bar % len(score.chords)]
        color = score.color
        seed = bar * 101 + color * 6301
        bridge = 12 <= bar < 20
        turn = bar % 8 in (3, 7)
        last = bar >= score.bars - 4
        for at, note in score.bass:
            if last and bar % 2 and at > 2:
                continue
            phrase_note = note - 2 if bridge and at > 3 and turn else note
            add(bed, start + at*beat, pitched(root+phrase_note, beat*.64, "bass", color),
                (.135 if title else .185) * (1.13 if at == 0 else .87))
        for i, tone in enumerate(chord[1:]):
            add(bed, start+.026*i, pitched(root+12+tone, bar_length*(.91 if turn else 1.05), "pad", color),
                (.039 if bridge or title else .030), (i-1.5)*.37)
        for at in score.kick:
            if bridge and at not in (0, 2.5):
                continue
            add(bed, start+at*beat, drum("kick", seed+int(at*12), color), .080 if title else .208)
        for i, at in enumerate(score.snare):
            add(bed, start+at*beat+score.swing*.31, drum("snare", seed+20+i, color), .042 if title else .119, -.07)

        if title:
            if bar % 4 in (0,1):
                for at, degree in score.lead:
                    add(bed, start+at*beat, pitched(root+24+chord[degree], beat*1.41, "lead"),
                        .088 if at == 0 else .060, .31 if bar % 2 else -.26)
            continue

        for step in range(8):
            if bridge and step % 2 == 0:
                continue
            at = step * .5
            delayed = start+at*beat+(score.swing if step%2 else 0)
            add(drive, delayed, drum("hat", seed+44+step, color), .088 if step%2 else .054, (-1)**step*.33)
        for at in ((.5, 2.75) if color in (0, 2) else (.75, 2.25, 3.5)):
            for i in (1, 2, 3):
                add(drive, start+at*beat+.004*i, pitched(root+24+chord[i], beat*.76, "stab", color),
                    .035 if bridge else .044, (i-2)*.37)
        if turn:
            for i, at in enumerate((2.75, 3.25, 3.75)):
                add(drive, start+at*beat, drum("tom", seed+80+i, color), .098+i*.026, (i-1)*.36)

        phrase = score.lead if not bridge else tuple((at, (degree+1)%5) for at, degree in score.lead[1:])
        if bar % 4 == 3:
            phrase = tuple((at, degree) for at, degree in phrase if at<2) + ((2.25, 3), (3.25, 0))
        for i, (at, degree) in enumerate(phrase):
            note = root+(36 if color in (1, 3) else 24)+chord[degree]
            if bridge and bar % 2 == 0:
                note += 12
            location = start+at*beat
            voice = pitched(note, beat*(1.40 if last or color==2 else 1.05), "lead", color)
            pan = -.31 + (i % 4)*.21
            add(chain, location, voice, .146 if i==0 else .112, pan)
            add(chain, location+beat*.75, voice, .031 if color!=2 else .051, -pan)
        if 8 <= bar < 12 or last:
            add(chain, start+beat*2, pitched(root+24+chord[2], .95, "pad", color), .077, .08)

    return (bed,) if title else (bed, drive, chain)


def wav(destination, samples):
    destination.parent.mkdir(parents=True, exist_ok=True)
    pcm = np.rint(np.tanh(samples) * 32760).astype("<i2")
    with wave.open(str(destination), "wb") as stream:
        stream.setnchannels(2)
        stream.setsampwidth(2)
        stream.setframerate(RATE)
        stream.writeframes(pcm.tobytes())


def preview(stems):
    if len(stems)==1:
        return stems[0]
    bed, drive, chain = stems
    t = np.arange(len(bed)) / RATE
    move = np.clip((t-6)/1.5, 0, 1)[:, None]
    peak = np.clip(np.minimum((t-14)/2, (len(t)/RATE-t-2)/2), 0, 1)[:, None]
    return bed*.87 + drive*move*.81 + chain*peak*.86


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=Path("Game/Assets/Resources/Audio/Score"))
    parser.add_argument("--preview", type=Path, help="Directory for mixed score previews.")
    args = parser.parse_args()
    for score in SCORES:
        stems = mix_stems(score)
        for name, samples in zip(STEMS, stems):
            wav(args.out / f"{score.name}-{name}.wav", samples)
        if args.preview:
            wav(args.preview / f"{score.name}.wav", preview(stems))
        print(f"{score.name}: {score.bpm} BPM, {len(stems[0])/RATE:.2f}s, {len(stems)} stems", flush=True)


if __name__ == "__main__":
    main()
