"""Bake the selected public street shapes and their arcade connections."""
from hashlib import sha256
from pathlib import Path
import argparse
import json
import math


ROUTES = {
    "kyoto": {
        "name": "曲線の横道",
        "rotation": 0,
        "ways": [(12, 0, 24)],
        "approach": [(36, -4), (48, -4), (56, -3.3)],
        "exit": [(109, 48), (106, 56), (99, 63), (36, 63)],
        "width": 6.8,
    },
    "matsumoto": {
        "name": "北側の角道",
        "rotation": 90,
        "ways": [(11, 0, 2), (3, 0, 3)],
        "approach": [(-41, -2), (-51, 4), (-53, 35)],
        "exit": [(39, 90.18)],
        "width": 6.8,
    },
    "hakodate": {
        "name": "元町の斜め道",
        "rotation": 180,
        "ways": [(1, 6, 8)],
        "slice": (.36, .86),
        "approach": [(-44, 0), (-61, 0), (-73, 4.5)],
        "exit": [(-48, 52), (-44, 63)],
        "width": 7.2,
    },
    "onomichi": {
        "name": "山手の路地",
        "rotation": -90,
        "ways": [(39, 0, 7)],
        "approach": [(45, 9)],
        "exit": [(58.4, 71), (45, 71)],
        "width": 6.0,
    },
}


def transform(x, z, rotation):
    angle = math.radians(-rotation)
    return (round(x * math.cos(angle) - z * math.sin(angle), 2),
            round(x * math.sin(angle) + z * math.cos(angle), 2))


def bake(city, source, config):
    raw = source.read_bytes()
    roads = json.loads(raw)["roads"]
    street = []
    for index, first, end in config["ways"]:
        points = roads[index]["points"]
        selected = list(zip(points[::2], points[1::2]))[first:end]
        if len(selected) < 2:
            raise ValueError(f"{city}: source road has changed, inspect selection {index}")
        next_points = [transform(x, z, config["rotation"]) for x, z in selected]
        if street and street[-1] != next_points[0]:
            raise ValueError(f"{city}: source ways no longer join")
        street.extend(next_points[1:] if street else next_points)
    if "slice" in config:
        a, b = street[::-1]
        street = [tuple(round(x+(y-x)*amount, 2) for x,y in zip(a,b)) for amount in config["slice"]]
    points = config["approach"] + street + config["exit"]
    lengths = [math.dist(a,b) for a,b in zip(points,points[1:])]
    if min(lengths) < .4 or max(lengths) > 80 or any(max(abs(x),abs(z))>180 for x,z in points):
        raise ValueError(f"{city}: route connections are out of range")
    return {
        "name": config["name"],
        "width": config["width"],
        "sourceSha256": sha256(raw).hexdigest(),
        "sourceWays": [way[0] for way in config["ways"]],
        "streetFirst": len(config["approach"]),
        "streetLast": len(config["approach"])+len(street)-1,
        "points": [value for point in points for value in point],
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--maps", type=Path, default=Path("Game/Assets/Resources/Maps"))
    args = parser.parse_args()
    for city, config in ROUTES.items():
        data = bake(city, args.maps / f"{city}.json", config)
        destination = args.maps / f"{city}-street.json"
        destination.write_text(json.dumps(data, ensure_ascii=False, separators=(",", ":"))+"\n", encoding="utf-8")
        p = data["points"]
        street = list(zip(p[::2],p[1::2]))[data["streetFirst"]:data["streetLast"]+1]
        print(f"{city}: {sum(math.dist(a,b) for a,b in zip(street,street[1:])):.1f} m of surveyed road")


if __name__ == "__main__":
    main()
