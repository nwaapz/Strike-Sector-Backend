"""Pull Caspian + Eurasia lakes; print compact lon/lat rings for WorldTerrain / admin-hex-map.js."""

from __future__ import annotations

import json
import math
import urllib.request
from pathlib import Path

LON_WEST, LON_EAST = -25.0, 180.0
LAT_SOUTH, LAT_NORTH = 8.0, 77.0
NE = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson"


def fetch(name: str) -> dict:
    with urllib.request.urlopen(f"{NE}/{name}", timeout=60) as resp:
        return json.loads(resp.read().decode("utf-8"))


def rings_of(feature: dict) -> list[list[list[float]]]:
    geom = feature["geometry"]
    if geom["type"] == "Polygon":
        return [geom["coordinates"][0]]
    if geom["type"] == "MultiPolygon":
        return [poly[0] for poly in geom["coordinates"]]
    return []


def name_of(feature: dict) -> str:
    props = feature.get("properties") or {}
    return str(props.get("name") or props.get("NAME") or "")


def in_window(ring: list[list[float]]) -> bool:
    xs = [p[0] for p in ring]
    ys = [p[1] for p in ring]
    if max(xs) < LON_WEST or min(xs) > LON_EAST:
        return False
    if max(ys) < LAT_SOUTH or min(ys) > LAT_NORTH:
        return False
    if max(xs) < 35 and max(ys) < 32:
        return False
    return True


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


def closed_flat(ring: list[list[float]], epsilon: float) -> list[float]:
    pts = [(round(p[0], 2), round(p[1], 2)) for p in ring]
    if len(pts) > 1 and pts[0] == pts[-1]:
        pts = pts[:-1]
    pts = rdp(pts, epsilon)
    if len(pts) > 1 and pts[0] == pts[-1]:
        pts = pts[:-1]
    flat: list[float] = []
    for lon, lat in pts:
        flat.extend((lon, lat))
    return flat


def fmt_cs(flat: list[float]) -> str:
    return ", ".join(f"{v}f" for v in flat)


def fmt_js(flat: list[float]) -> str:
    return ", ".join(str(v) for v in flat)


def main() -> None:
    marine = fetch("ne_110m_geography_marine_polys.geojson")
    lakes110 = fetch("ne_110m_lakes.geojson")
    lakes50 = fetch("ne_50m_lakes.geojson")

    selected: list[tuple[str, list[float]]] = []

    for feature in marine["features"]:
        if name_of(feature) != "Caspian Sea":
            continue
        for ring in rings_of(feature):
            if in_window(ring):
                selected.append(("Caspian Sea", closed_flat(ring, 0.28)))

    skip = {"Lake Tana"}
    for feature in lakes110["features"]:
        name = name_of(feature)
        if name in skip:
            continue
        for ring in rings_of(feature):
            if in_window(ring):
                selected.append((name, closed_flat(ring, 0.12)))

    for feature in lakes50["features"]:
        if "Aral" not in name_of(feature):
            continue
        for ring in rings_of(feature):
            if in_window(ring):
                selected.append((name_of(feature), closed_flat(ring, 0.12)))

    out = Path(__file__).with_name("lake_rings_out.txt")
    lines = [f"// {len(selected)} lakes, {sum(len(f)//2 for _, f in selected)} pts"]
    lines.append("C#:")
    for name, flat in selected:
        lines.append(f"            // {name} ({len(flat)//2} pts)")
        lines.append(f"            [{fmt_cs(flat)}],")
    lines.append("JS:")
    for name, flat in selected:
        lines.append(f"            // {name}")
        lines.append(f"            [{fmt_js(flat)}],")
    out.write_text("\n".join(lines), encoding="utf-8")
    print(out)
    for name, flat in selected:
        print(name, len(flat) // 2)


if __name__ == "__main__":
    main()
