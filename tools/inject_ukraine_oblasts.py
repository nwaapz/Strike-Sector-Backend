from __future__ import annotations

import re
from pathlib import Path

raw = Path(__file__).with_name("ukraine_oblasts_out.txt").read_text(encoding="utf-8")
oblasts: list[list[list[float]]] = []
names: list[str] = []
current_name: str | None = None
current_rings: list[list[float]] = []
for line in raw.splitlines():
    if line.startswith("// "):
        if current_name is not None:
            oblasts.append(current_rings)
            names.append(current_name)
        current_name = line[3:].strip()
        current_rings = []
        continue
    match = re.search(r"\[([0-9., -]+)\]", line)
    if match and current_name is not None and line.strip().startswith("["):
        nums = [float(x.strip()) for x in match.group(1).split(",") if x.strip()]
        if len(nums) >= 6:
            current_rings.append(nums)
if current_name is not None:
    oblasts.append(current_rings)
    names.append(current_name)

print("parsed", len(oblasts), names)


def bbox(rings: list[list[float]]) -> tuple[float, float, float, float]:
    xs: list[float] = []
    ys: list[float] = []
    for ring in rings:
        xs += ring[0::2]
        ys += ring[1::2]
    return min(xs), min(ys), max(xs), max(ys)


boxes = [bbox(rings) for rings in oblasts]
count = len(oblasts)
adj = [set() for _ in range(count)]
pad = 0.15
for i in range(count):
    ax0, ay0, ax1, ay1 = boxes[i]
    for j in range(i + 1, count):
        bx0, by0, bx1, by1 = boxes[j]
        if ax0 - pad <= bx1 and bx0 - pad <= ax1 and ay0 - pad <= by1 and by0 - pad <= ay1:
            adj[i].add(j)
            adj[j].add(i)

fills = ["#6b3d1f", "#c49a62", "#4a2c16", "#a36b38", "#d8b47a", "#7e542c", "#8f6a40", "#3d2412"]
strokes = ["#4a2a14", "#8a6a40", "#2e1a0e", "#6f4824", "#a07c50", "#5a3a1c", "#63482c", "#26160c"]
color = [0] * count
for i in range(count):
    used = {color[j] for j in adj[i] if j < i}
    shade = 0
    while shade in used:
        shade += 1
    color[i] = shade % len(fills)
print("colors", color)

js_oblasts = "    const UKRAINE_OBLASTS = [\n"
for rings, name in zip(oblasts, names):
    js_oblasts += f"        // {name}\n        [\n"
    for ring in rings:
        js_oblasts += "            [" + ", ".join(str(v) for v in ring) + "],\n"
    js_oblasts += "        ],\n"
js_oblasts += "    ];\n"
js_fills = "    const UKRAINE_OBLAST_FILL = [" + ", ".join(f'"{fills[c]}"' for c in color) + "];\n"
js_strokes = "    const UKRAINE_OBLAST_STROKE = [" + ", ".join(f'"{strokes[c]}"' for c in color) + "];\n"

js_path = Path(__file__).resolve().parents[1] / "src" / "World.Api" / "wwwroot" / "js" / "admin-hex-map.js"
text = js_path.read_text(encoding="utf-8")
if "UKRAINE_OBLASTS" in text:
    raise SystemExit("already present")

marker = "    const UKRAINE_BRIDGES ="
idx = text.find(marker)
if idx < 0:
    raise SystemExit("bridges missing")
end = text.find("\n", idx)
text = text[: end + 1] + "\n" + js_oblasts + js_fills + js_strokes + "\n" + text[end + 1 :]

old = """            rivers: UKRAINE_RIVERS,
            bridges: UKRAINE_BRIDGES,
            riverWidth: 0.07,
            bridgeRadius: 0.09
        }"""
new = """            rivers: UKRAINE_RIVERS,
            bridges: UKRAINE_BRIDGES,
            oblasts: UKRAINE_OBLASTS,
            oblastFills: UKRAINE_OBLAST_FILL,
            oblastStrokes: UKRAINE_OBLAST_STROKE,
            riverWidth: 0.07,
            bridgeRadius: 0.09
        }"""
if old not in text:
    raise SystemExit("ukraine geo missing")
text = text.replace(old, new, 1)

old_n = """    function isLand(x, y) {
        const key = `${x},${y}`;
        if (paints.has(key))
            return paints.get(key) === true;
        return naturalLand(x, y);
    }"""
new_n = """    function isLand(x, y) {
        const key = `${x},${y}`;
        if (paints.has(key))
            return paints.get(key) === true;
        return naturalLand(x, y);
    }

    function oblastStyle(x, y) {
        const oblasts = geo.oblasts;
        if (!oblasts || oblasts.length === 0)
            return { fill: FILL_LAND, stroke: STROKE_LAND };
        const { lon, lat } = toLonLat(x, y);
        for (let i = 0; i < oblasts.length; i++) {
            for (const ring of oblasts[i]) {
                if (pointInRing(lon, lat, ring))
                    return {
                        fill: geo.oblastFills[i] || FILL_LAND,
                        stroke: geo.oblastStrokes[i] || STROKE_LAND
                    };
            }
        }
        return { fill: FILL_LAND, stroke: STROKE_LAND };
    }"""
if old_n not in text:
    raise SystemExit("isLand missing")
text = text.replace(old_n, new_n, 1)

old_d = """                const land = isLand(col, row);
                let fill = land ? FILL_LAND : FILL_WATER;
                let stroke = land ? STROKE_LAND : STROKE_WATER;"""
new_d = """                const land = isLand(col, row);
                let fill = FILL_WATER;
                let stroke = STROKE_WATER;
                if (land) {
                    const style = oblastStyle(col, row);
                    fill = style.fill;
                    stroke = style.stroke;
                }"""
if old_d not in text:
    raise SystemExit("draw land fill missing")
text = text.replace(old_d, new_d, 1)
js_path.write_text(text, encoding="utf-8")
print("patched", js_path)
