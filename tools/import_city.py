"""Bake OpenStreetMap geometry into a small local stage snapshot."""
import argparse
import json
import math
from pathlib import Path
import re
import time
from urllib.parse import urlencode
from urllib.request import Request, urlopen
from xml.etree import ElementTree

DISTRICTS = {
    "kyoto": (35.0111, 135.7670),
    "matsumoto": (36.2320, 137.9692),
    "hakodate": (41.76556, 140.71266),
    "onomichi": (34.4093, 133.1969),
}
ROADS = {
    "motorway": 13, "trunk": 13, "primary": 11, "secondary": 9,
    "tertiary": 7, "unclassified": 5.5, "residential": 5.5,
    "living_street": 4.5, "service": 3.3, "pedestrian": 4, "footway": 1.6,
    "path": 1.2, "steps": 1.6, "cycleway": 1.6,
}


def first_number(value):
    match = re.match(r"^\s*(\d+(?:\.\d+)?)\s*(?:m)?\s*$", value or "")
    return float(match[1]) if match else None


def stage(center, size, xml):
    lat, lon = center
    lat_scale = 111_195
    lon_scale = lat_scale * math.cos(math.radians(lat))
    root = ElementTree.fromstring(xml)
    nodes = {
        element.attrib["id"]: [
            round((float(element.attrib["lon"]) - lon) * lon_scale, 2),
            round((float(element.attrib["lat"]) - lat) * lat_scale, 2),
        ]
        for element in root.iter("node")
    }
    roads, buildings = [], []
    half = size / 2
    for way in root.iter("way"):
        tags = {tag.attrib["k"]: tag.attrib["v"] for tag in way.findall("tag")}
        if "building" not in tags and tags.get("highway") not in ROADS:
            continue
        points = [nodes[item.attrib["ref"]] for item in way.findall("nd") if item.attrib["ref"] in nodes]
        if len(points) < 2 or any(
            all(sign * point[axis] > half for point in points)
            for axis in range(2) for sign in (-1, 1)
        ):
            continue
        if "building" in tags and tags["building"] not in ("no", "construction") and len(points) > 3 and points[0] == points[-1]:
            height = first_number(tags.get("height"))
            levels = first_number(tags.get("building:levels"))
            if height is None:
                height = 3.0 * levels if levels else 0.0
            buildings.append({"id": way.attrib["id"], "height": min(height, 38),
                              "points": [coordinate for point in points[:-1] for coordinate in point]})
        if tags.get("highway") in ROADS:
            roads.append({"width": ROADS[tags["highway"]],
                          "points": [coordinate for point in points for coordinate in point]})
    return {"size": size, "roads": roads, "buildings": buildings}


def fetch(center, size):
    lat, lon = center
    dy = size / (2 * 111_195)
    dx = dy / math.cos(math.radians(lat))
    bbox = f"{lon-dx:.7f},{lat-dy:.7f},{lon+dx:.7f},{lat+dy:.7f}"
    url = "https://api.openstreetmap.org/api/0.6/map?" + urlencode({"bbox": bbox})
    request = Request(url, headers={"User-Agent": "WreckRewindLocalPrototype/0.1"})
    with urlopen(request, timeout=35) as response:
        return response.read()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--all", action="store_true")
    parser.add_argument("--district", choices=DISTRICTS)
    parser.add_argument("--latitude", type=float)
    parser.add_argument("--longitude", type=float)
    parser.add_argument("--size", type=float, default=500)
    parser.add_argument("--out", type=Path, default=Path("Game/Assets/Resources/Maps"))
    options = parser.parse_args()
    if options.all:
        districts = DISTRICTS
    elif options.district:
        districts = {options.district: DISTRICTS[options.district]}
    elif options.latitude is not None and options.longitude is not None:
        districts = {"custom": (options.latitude, options.longitude)}
    else:
        parser.error("specify --all, --district, or latitude and longitude")
    if not 100 <= options.size <= 800:
        parser.error("--size must be between 100 and 800 metres")
    options.out.mkdir(parents=True, exist_ok=True)
    for i, (district, center) in enumerate(districts.items()):
        if i:
            time.sleep(1.1)
        data = stage(center, options.size, fetch(center, options.size))
        path = options.out / f"{district}.json"
        temp = path.with_suffix(".tmp")
        temp.write_text(json.dumps(data, separators=(",", ":")), encoding="utf-8")
        temp.replace(path)
        print(f"{district}  {len(data['roads'])} roads, {len(data['buildings'])} buildings", flush=True)


if __name__ == "__main__":
    main()
