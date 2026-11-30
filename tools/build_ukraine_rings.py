"""Extract simplified Ukraine land rings from Natural Earth 50m admin-0."""

from __future__ import annotations

import json
import math
import urllib.request
from pathlib import Path

URL = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/ne_50m_admin_0_countries.geojson"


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
    with urllib.request.urlopen(URL, timeout=120) as resp:
        data = json.loads(resp.read().decode("utf-8"))
    feature = None
    for f in data["features"]:
        p = f.get("properties") or {}
        if p.get("ADM0_A3") == "UKR" or p.get("ISO_A3") == "UKR" or p.get("NAME") == "Ukraine":
            feature = f
            break
    if feature is None:
        raise SystemExit("Ukraine not found")
    rings = rings_of(feature["geometry"])
    flats = [closed_flat(r, 0.08) for r in rings]
    flats = [f for f in flats if len(f) >= 6]
    xs = [flats[i][j] for i in range(len(flats)) for j in range(0, len(flats[i]), 2)]
    ys = [flats[i][j] for i in range(len(flats)) for j in range(1, len(flats[i]), 2)]
    print("rings", len(flats), "pts", sum(len(f) // 2 for f in flats))
    print("bbox", min(xs), max(xs), min(ys), max(ys))
    out = Path(__file__).with_name("ukraine_rings_out.txt")
    lines = ["C#:"]
    for flat in flats:
        lines.append("            [" + ", ".join(f"{v}f" for v in flat) + "],")
    lines.append("JS:")
    for flat in flats:
        lines.append("            [" + ", ".join(str(v) for v in flat) + "],")
    out.write_text("\n".join(lines), encoding="utf-8")
    print("wrote", out)


if __name__ == "__main__":
    main()
