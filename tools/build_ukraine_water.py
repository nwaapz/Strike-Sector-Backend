"""Ukraine lakes, rivers, and city-crossing bridges from Natural Earth 10m."""

from __future__ import annotations

import json
import math
import urllib.request
from pathlib import Path

NE = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson"
LON_WEST, LON_EAST = 22.132, 40.109
LAT_SOUTH, LAT_NORTH = 45.234, 52.345
PAD = 0.4


def fetch(name: str) -> dict:
    print("download", name)
    with urllib.request.urlopen(f"{NE}/{name}", timeout=180) as resp:
        return json.loads(resp.read().decode("utf-8"))


def name_of(feature: dict) -> str:
    props = feature.get("properties") or {}
    return str(props.get("name") or props.get("NAME") or props.get("Name") or "")


def in_bbox(lon: float, lat: float) -> bool:
    return LON_WEST - PAD <= lon <= LON_EAST + PAD and LAT_SOUTH - PAD <= lat <= LAT_NORTH + PAD


def ring_hits(ring: list[list[float]]) -> bool:
    return any(in_bbox(p[0], p[1]) for p in ring)


def rings_of(geom: dict) -> list[list[list[float]]]:
    if geom["type"] == "Polygon":
        return [geom["coordinates"][0]]
    if geom["type"] == "MultiPolygon":
        return [poly[0] for poly in geom["coordinates"]]
    return []


def lines_of(geom: dict) -> list[list[list[float]]]:
    if geom["type"] == "LineString":
        return [geom["coordinates"]]
    if geom["type"] == "MultiLineString":
        return geom["coordinates"]
    return []


def perp_dist(p, a, b) -> float:
    (px, py), (ax, ay), (bx, by) = p, a, b
    dx, dy = bx - ax, by - ay
    if dx == 0 and dy == 0:
        return math.hypot(px - ax, py - ay)
    t = ((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy)
    t = max(0.0, min(1.0, t))
    return math.hypot(px - (ax + t * dx), py - (ay + t * dy))


def rdp(points: list[tuple[float, float]], epsilon: float) -> list[tuple[float, float]]:
    if len(points) < 3:
        return points
    start, end = points[0], points[-1]
    max_d, idx = 0.0, 0
    for i in range(1, len(points) - 1):
        d = perp_dist(points[i], start, end)
        if d > max_d:
            max_d, idx = d, i
    if max_d > epsilon:
        left = rdp(points[: idx + 1], epsilon)
        right = rdp(points[idx:], epsilon)
        return left[:-1] + right
    return [start, end]


def simplify_xy(points: list[list[float]], epsilon: float, closed: bool) -> list[float]:
    pts = [(round(p[0], 3), round(p[1], 3)) for p in points if in_bbox(p[0], p[1]) or True]
    pts = [(p[0], p[1]) for p in points]
    pts = [(round(lon, 3), round(lat, 3)) for lon, lat in pts]
    if closed and len(pts) > 1 and pts[0] == pts[-1]:
        pts = pts[:-1]
    pts = rdp(pts, epsilon)
    if closed and len(pts) > 1 and pts[0] == pts[-1]:
        pts = pts[:-1]
    clipped: list[tuple[float, float]] = []
    for i, p in enumerate(pts):
        prev_ok = i > 0 and in_bbox(*pts[i - 1])
        next_ok = i + 1 < len(pts) and in_bbox(*pts[i + 1])
        if in_bbox(*p) or prev_ok or next_ok:
            clipped.append(p)
    flat: list[float] = []
    for lon, lat in clipped:
        flat.extend((lon, lat))
    return flat


def fmt_cs(flat: list[float]) -> str:
    return ", ".join(f"{v}f" for v in flat)


def fmt_js(flat: list[float]) -> str:
    return ", ".join(str(v) for v in flat)


def dist_point_to_polylines(lon: float, lat: float, lines: list[list[float]]) -> float:
    cos = math.cos(math.radians(lat))
    best = 1e9
    for line in lines:
        for i in range(0, len(line) - 3, 2):
            ax, ay, bx, by = line[i], line[i + 1], line[i + 2], line[i + 3]
            dx, dy = (bx - ax) * cos, by - ay
            px, py = (lon - ax) * cos, lat - ay
            if dx == 0 and dy == 0:
                d = math.hypot(px, py)
            else:
                t = max(0.0, min(1.0, (px * dx + py * dy) / (dx * dx + dy * dy)))
                d = math.hypot(px - t * dx, py - t * dy)
            if d < best:
                best = d
    return best


def main() -> None:
    lakes_fc = fetch("ne_10m_lakes.geojson")
    rivers_fc = fetch("ne_10m_rivers_lake_centerlines.geojson")
    places_fc = fetch("ne_10m_populated_places.geojson")

    lakes: list[list[float]] = []
    lake_names: list[str] = []
    for feature in lakes_fc["features"]:
        for ring in rings_of(feature["geometry"]):
            if not ring_hits(ring):
                continue
            flat = simplify_xy(ring, 0.04, closed=True)
            if len(flat) >= 6:
                lakes.append(flat)
                lake_names.append(name_of(feature) or "lake")

    rivers: list[list[float]] = []
    for feature in rivers_fc["features"]:
        props = feature.get("properties") or {}
        rank = props.get("scalerank")
        try:
            rank_n = float(rank)
        except (TypeError, ValueError):
            rank_n = 9
        if rank_n > 8:
            continue
        for line in lines_of(feature["geometry"]):
            if not any(in_bbox(p[0], p[1]) for p in line):
                continue
            flat = simplify_xy(line, 0.06, closed=False)
            if len(flat) >= 4:
                rivers.append(flat)

    bridges: list[float] = []
    used: list[tuple[float, float]] = []
    for feature in places_fc["features"]:
        geom = feature["geometry"]
        if geom["type"] != "Point":
            continue
        lon, lat = geom["coordinates"][0], geom["coordinates"][1]
        if not in_bbox(lon, lat):
            continue
        props = feature.get("properties") or {}
        try:
            pop_rank = float(props.get("SCALERANK") or props.get("scalerank") or 9)
        except (TypeError, ValueError):
            pop_rank = 9
        if pop_rank > 7:
            continue
        if dist_point_to_polylines(lon, lat, rivers) > 0.12:
            continue
        if any(math.hypot((lon - u[0]) * 0.7, lat - u[1]) < 0.18 for u in used):
            continue
        used.append((lon, lat))
        bridges.extend((round(lon, 3), round(lat, 3)))

    print("lakes", len(lakes), lake_names)
    print("rivers", len(rivers), "pts", sum(len(r) // 2 for r in rivers))
    print("bridges", len(bridges) // 2)

    out = Path(__file__).with_name("ukraine_water_out.txt")
    chunks = ["LAKES C#:"]
    chunks += ["            [" + fmt_cs(r) + "]," for r in lakes]
    chunks.append("LAKES JS:")
    chunks += ["            [" + fmt_js(r) + "]," for r in lakes]
    chunks.append("RIVERS C#:")
    chunks += ["            [" + fmt_cs(r) + "]," for r in rivers]
    chunks.append("RIVERS JS:")
    chunks += ["            [" + fmt_js(r) + "]," for r in rivers]
    chunks.append("BRIDGES C#:")
    chunks.append("            [" + fmt_cs(bridges) + "]")
    chunks.append("BRIDGES JS:")
    chunks.append("            [" + fmt_js(bridges) + "]")
    out.write_text("\n".join(chunks) + "\n", encoding="utf-8")
    print("wrote", out)


if __name__ == "__main__":
    main()
