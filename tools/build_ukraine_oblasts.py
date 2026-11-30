"""Simplified Ukraine oblast rings from Natural Earth 50m admin-1."""

from __future__ import annotations

import json
import math
import urllib.request
from pathlib import Path

URL = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/ne_10m_admin_1_states_provinces.geojson"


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
    pts = [(round(p[0], 3), round(p[1], 3)) for p in ring]
    if len(pts) > 1 and pts[0] == pts[-1]:
        pts = pts[:-1]
    pts = rdp(pts, epsilon)
    if len(pts) > 1 and pts[0] == pts[-1]:
        pts = pts[:-1]
    flat: list[float] = []
    for lon, lat in pts:
        flat.extend((lon, lat))
    return flat


def rings_of(geom: dict) -> list[list[list[float]]]:
    if geom["type"] == "Polygon":
        return [geom["coordinates"][0]]
    if geom["type"] == "MultiPolygon":
        return [poly[0] for poly in geom["coordinates"]]
    return []


def main() -> None:
    print("download")
    with urllib.request.urlopen(URL, timeout=180) as resp:
        data = json.loads(resp.read().decode("utf-8"))

    oblasts: list[tuple[str, list[list[float]]]] = []
    for feature in data["features"]:
        props = feature.get("properties") or {}
        iso = str(props.get("iso_3166_2") or "")
        if not iso.startswith("UA-"):
            continue
        name = str(props.get("name") or props.get("name_en") or iso)
        flats = [closed_flat(r, 0.06) for r in rings_of(feature["geometry"])]
        flats = [f for f in flats if len(f) >= 6]
        if flats:
            oblasts.append((name, flats))

    oblasts.sort(key=lambda item: item[0])
    print("oblasts", len(oblasts), [n for n, _ in oblasts])

    lines = []
    for name, flats in oblasts:
        lines.append(f"// {name}")
        lines.append("[")
        for flat in flats:
            lines.append("            [" + ", ".join(str(v) for v in flat) + "],")
        lines.append("        ],")
    out = Path(__file__).with_name("ukraine_oblasts_out.txt")
    out.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("wrote", out, "pts", sum(len(f) // 2 for _, fs in oblasts for f in fs))


if __name__ == "__main__":
    main()
