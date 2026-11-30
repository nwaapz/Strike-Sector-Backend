"""One-shot: simplify Natural Earth 110m land into Eurasia rings for WorldTerrain."""
from __future__ import annotations

import json
import math
from pathlib import Path

GEOJSON = Path(r"C:\Users\hosein\AppData\Local\Temp\ne_110m_land.geojson")
LON_W, LON_E = -25.0, 180.0
LAT_S, LAT_N = 8.0, 77.0
EPS = 0.55


def dist_point_seg(px, py, ax, ay, bx, by):
    dx, dy = bx - ax, by - ay
    if dx == 0 and dy == 0:
        return math.hypot(px - ax, py - ay)
    t = max(0.0, min(1.0, ((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy)))
    return math.hypot(px - (ax + t * dx), py - (ay + t * dy))


def rdp(points, eps):
    if len(points) < 3:
        return points
    ax, ay = points[0]
    bx, by = points[-1]
    max_d, idx = -1.0, 0
    for i in range(1, len(points) - 1):
        d = dist_point_seg(points[i][0], points[i][1], ax, ay, bx, by)
        if d > max_d:
            max_d, idx = d, i
    if max_d > eps:
        left = rdp(points[: idx + 1], eps)
        right = rdp(points[idx:], eps)
        return left[:-1] + right
    return [points[0], points[-1]]


def clip_rect(ring):
    def clip_edge(poly, keep):
        if not poly:
            return []
        out = []
        prev = poly[-1]
        for cur in poly:
            if keep(cur):
                if not keep(prev):
                    out.append(intersect(prev, cur, keep))
                out.append(cur)
            elif keep(prev):
                out.append(intersect(prev, cur, keep))
            prev = cur
        return out

    def intersect(a, b, keep):
        ax, ay = a
        bx, by = b
        for i in range(8):
            mx, my = (ax + bx) / 2, (ay + by) / 2
            if keep((mx, my)):
                bx, by = mx, my
            else:
                ax, ay = mx, my
        return (ax, ay)

    poly = [(p[0], p[1]) for p in ring]
    poly = clip_edge(poly, lambda p: p[0] >= LON_W)
    poly = clip_edge(poly, lambda p: p[0] <= LON_E)
    poly = clip_edge(poly, lambda p: p[1] >= LAT_S)
    poly = clip_edge(poly, lambda p: p[1] <= LAT_N)
    return poly


def ring_bbox(ring):
    xs = [p[0] for p in ring]
    ys = [p[1] for p in ring]
    return min(xs), min(ys), max(xs), max(ys)


def intersects_window(ring):
    minx, miny, maxx, maxy = ring_bbox(ring)
    return not (maxx < LON_W or minx > LON_E or maxy < LAT_S or miny > LAT_N)


def area(ring):
    a = 0.0
    for i in range(len(ring)):
        x1, y1 = ring[i]
        x2, y2 = ring[(i + 1) % len(ring)]
        a += x1 * y2 - x2 * y1
    return abs(a) * 0.5


def iter_rings(geom):
    t = geom["type"]
    coords = geom["coordinates"]
    if t == "Polygon":
        yield coords[0]
    elif t == "MultiPolygon":
        for poly in coords:
            yield poly[0]


def collect():
    data = json.loads(GEOJSON.read_text(encoding="utf-8"))
    rings = []
    for feat in data["features"]:
        for raw in iter_rings(feat["geometry"]):
            ring = [(float(p[0]), float(p[1])) for p in raw]
            if len(ring) < 4 or not intersects_window(ring):
                continue
            clipped = clip_rect(ring)
            if len(clipped) < 4 or not intersects_window(clipped):
                continue
            if clipped[0] != clipped[-1]:
                clipped.append(clipped[0])
            simple = rdp(clipped, EPS)
            if simple[0] != simple[-1]:
                simple.append(simple[0])
            if len(simple) < 4:
                continue
            if area(simple) < 2.0:
                continue
            rings.append([(round(x, 2), round(y, 2)) for x, y in simple[:-1]])
    rings.sort(key=area, reverse=True)
    return rings


def emit_cs(rings):
    lines = []
    lines.append("        private static readonly float[][] Rings =")
    lines.append("        [")
    for ring in rings:
        nums = ", ".join(f"{v}f" for pt in ring for v in pt)
        lines.append(f"            [{nums}],")
    lines.append("        ];")
    return "\n".join(lines)


def emit_js(rings):
    parts = []
    for ring in rings:
        nums = ", ".join(str(v) for pt in ring for v in pt)
        parts.append(f"        [{nums}]")
    return "    const EURASIA_RINGS = [\n" + ",\n".join(parts) + "\n    ];\n"


if __name__ == "__main__":
    rings = collect()
    pts = sum(len(r) for r in rings)
    print(f"rings={len(rings)} points={pts}")
    out = Path(r"d:\Projects\strike-sector2\Back-End\tools\eurasia_rings_out.txt")
    out.write_text(emit_cs(rings) + "\n\n" + emit_js(rings), encoding="utf-8")
    print("wrote", out)
