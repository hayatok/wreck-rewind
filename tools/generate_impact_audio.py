"""Render Wreck Rewind's impact layers with a local ComfyUI Stable Audio 3 server."""

import argparse
import json
from pathlib import Path
import time
from urllib.error import HTTPError
from urllib.parse import urlencode
from urllib.request import Request, urlopen


CHECKPOINT = "stable_audio_3_small_sfx.safetensors"
ENCODER = "t5gemma_b_b_ul2.safetensors"
PROMPTS = {
    "sign": ("A single dry close-miked hit on a thin galvanized road sign. Immediate bright CLANG "
             "and one little rattling metal flap, quiet by the end. Isolated foley. Length: 1 second.", 1.3, 0.45),
    "vendor": ("One immediate heavy sheet metal CRUNCH of a thick steel vending machine cabinet, "
               "followed by brittle glass shards dropping in two little rattles. Close dry foley. Length: 2 seconds.", 2.0, 0.78),
    "car": ("One isolated close-miked heavy automobile chassis impact, crumpled sheet steel, dense "
            "mechanical buckling, sharp hubcap rattle and a short low thump. Dry game foley. Length: 2 seconds.", 2.0, 0.84),
    "glass": ("Dry close microphone foley of a single pane of automotive safety glass shattering into "
              "bright granules and glass raining onto asphalt. Instant attack and short decay. Length: 2 seconds.", 1.7, 0.64),
    "masonry": ("One short and massive masonry wall collapse, a hard initial crack followed by a "
                "descending rush of stone and close gritty rubble. Single sound design impact. Length: 2 seconds.", 2.3, 1.05),
}


def workflow(prompt, seconds, seed, prefix):
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": CHECKPOINT}},
        "2": {"class_type": "CLIPLoader", "inputs": {"clip_name": ENCODER, "type": "stable_audio"}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["2", 0], "text": prompt}},
        "4": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["2", 0], "text": ""}},
        "5": {"class_type": "EmptyLatentAudio", "inputs": {"seconds": seconds, "batch_size": 1}},
        "6": {"class_type": "KSampler", "inputs": {"model": ["1", 0], "positive": ["3", 0],
              "negative": ["4", 0], "latent_image": ["5", 0], "seed": seed, "steps": 8, "cfg": 1.0,
              "sampler_name": "lcm", "scheduler": "simple", "denoise": 1.0}},
        "7": {"class_type": "VAEDecodeAudio", "inputs": {"samples": ["6", 0], "vae": ["1", 2]}},
        "8": {"class_type": "SaveAudio", "inputs": {"audio": ["7", 0], "filename_prefix": prefix}},
    }


def request(base, path, data=None):
    headers = {"Content-Type": "application/json"} if data is not None else {}
    req = Request(base + path, json.dumps(data).encode() if data is not None else None, headers)
    try:
        with urlopen(req, timeout=12) as response:
            return response.read()
    except HTTPError as error:
        raise RuntimeError(f"ComfyUI rejected {path}: {error.read().decode()}") from error


def generate(base, graph):
    prompt = json.loads(request(base, "/prompt", {"prompt": graph}))["prompt_id"]
    until = time.monotonic() + 180
    while time.monotonic() < until:
        result = json.loads(request(base, "/history/" + prompt)).get(prompt)
        if result is not None:
            if not result["status"]["completed"]:
                raise RuntimeError(result["status"]["messages"])
            audio = result["outputs"]["8"]["audio"][0]
            return request(base, "/view?" + urlencode(audio))
        time.sleep(1)
    raise TimeoutError(prompt)


def edit(source, target, seconds):
    import numpy as np
    from scipy.signal import butter, resample_poly, sosfilt
    import soundfile as sf

    sound, sample_rate = sf.read(source, dtype="float32", always_2d=True)
    mono = sound.mean(axis=1)
    mono = sosfilt(butter(2, 40, "highpass", fs=sample_rate, output="sos"), mono)
    hop = sample_rate // 125
    windows = mono[:len(mono) // hop * hop].reshape(-1, hop)
    envelope = np.sqrt(np.mean(windows**2, axis=1))
    if envelope.size == 0 or max(envelope) < 0.003:
        raise ValueError(f"No usable signal in {source}")
    peak = int(np.argmax(envelope))
    earliest = max(0, peak - 22)
    hit = earliest + int(np.argmax(envelope[earliest:peak + 1] > max(envelope) * .16))
    first = max(0, hit * hop - sample_rate // 200)
    edit = mono[first:first + int(seconds * sample_rate)]
    edge = min(len(edit) // 5, round(sample_rate * .035))
    attack = min(edge, max(1, sample_rate // 400))
    edit[:attack] *= np.linspace(0, 1, attack)
    edit[-edge:] *= np.linspace(1, 0, edge) ** 1.5
    edit *= .85 / max(abs(edit))
    if sample_rate != 44100:
        edit = resample_poly(edit, 44100, sample_rate)
    sf.write(target, np.clip(edit, -.92, .92), 44100, subtype="PCM_16")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--server", default="http://127.0.0.1:8193")
    parser.add_argument("--raw", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--takes", default=2, type=int, choices=(1, 2, 3))
    args = parser.parse_args()
    args.raw.mkdir(parents=True, exist_ok=True)
    args.out.mkdir(parents=True, exist_ok=True)
    for index, (name, (prompt, duration, cut)) in enumerate(PROMPTS.items()):
        for variation in range(args.takes):
            stem = f"{name}-{variation + 1}"
            source = args.raw / (stem + ".flac")
            graph = workflow(prompt, duration, 609871 + index * 301 + variation * 37, "night-demolition/" + stem)
            (args.raw / (stem + ".json")).write_text(json.dumps(graph, indent=2), encoding="utf8")
            if not source.exists():
                source.write_bytes(generate(args.server, graph))
            edit(source, args.out / (stem + ".wav"), cut)
            print(stem, flush=True)


if __name__ == "__main__":
    main()
