"""Draw the two dispatch-map prints from the game's bundled OSM extracts."""

import math
from pathlib import Path
from xml.etree import ElementTree

from PIL import Image, ImageDraw


RESOURCES = Path(__file__).resolve().parents[1] / "Game" / "Assets" / "Resources"
CITIES = {"asakusa": (35.71435, 139.79669), "amsterdam": (52.37488, 4.88347)}
ROAD_WIDTH = {"motorway": 4, "trunk": 4, "primary": 3, "secondary": 3, "tertiary": 2, "residential": 2}


def render(name, center):
    width, height, scale = 384, 236, 0.48
    lat, lon = center
    lon_scale = 111320 * math.cos(math.radians(lat))
    osm = ElementTree.parse(RESOURCES / "RealCities" / f"{name}.xml").getroot()
    nodes = {node.get("id"): (width / 2 + (float(node.get("lon")) - lon) * lon_scale * scale,
                             height / 2 - (float(node.get("lat")) - lat) * 111320 * scale)
             for node in osm.findall("node")}
    layers = [[] for _ in range(4)]
    for way in osm.findall("way"):
        tags = {tag.get("k"): tag.get("v") for tag in way.findall("tag")}
        points = [nodes.get(node.get("ref")) for node in way.findall("nd")]
        if len(points) < 2 or any(point is None for point in points):
            continue
        if tags.get("building") or tags.get("building:part"):
            layers[1].append((points, (70, 82, 88), 0))
        elif tags.get("natural") == "water" or tags.get("waterway") == "riverbank":
            layers[0].append((points, (22, 46, 55), 0))
        elif "waterway" in tags:
            layers[0].append((points, (41, 80, 95), 5))
        elif "highway" in tags:
            layers[2].append((points, (175, 190, 187), ROAD_WIDTH.get(tags["highway"], 1)))
        elif tags.get("railway") in {"rail", "tram", "light_rail"} and tags.get("tunnel") != "yes":
            layers[3].append((points, (223, 173, 86), 2))

    factor = 2
    surface = Image.new("RGB", (width * factor, height * factor), (37, 48, 56))
    draw = ImageDraw.Draw(surface)
    for layer in layers:
        for points, color, stroke in layer:
            px = [(x * factor, y * factor) for x, y in points]
            if stroke:
                draw.line(px, color, stroke * factor, joint="curve")
            elif len(px) >= 3:
                draw.polygon(px, fill=color)
    x, y = width, height
    draw.ellipse((x - 11, y - 11, x + 11, y + 11), outline=(245, 195, 77), width=2)
    draw.ellipse((x - 2, y - 2, x + 2, y + 2), fill=(245, 195, 77))
    output = RESOURCES / "Dispatch"
    output.mkdir(exist_ok=True)
    surface.resize((width, height), Image.Resampling.LANCZOS).save(output / f"{name}.png")


if __name__ == "__main__":
    for city, coordinate in CITIES.items():
        render(city, coordinate)
