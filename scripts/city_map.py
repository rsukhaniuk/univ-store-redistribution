"""Demonstration geo-binding: place the stores of a dataset city onto real supermarket locations of a real city
(OpenStreetMap), and compute road distances between them (OSRM). The dataset itself has no coordinates, so this
binding is for visualisation and realistic trip costs only.

Run: .venv/Scripts/python scripts/city_map.py <dataDir> [areaName]
Reads <dataDir>/history.csv (store ids), writes:
  <dataDir>/stores.csv     store_id, x_km, y_km, lat, lon    (x/y: local projection, km)
  <dataDir>/distances.csv  from, to, road_km, minutes
"""
import json
import math
import sys
import time
import urllib.parse
import urllib.request
from pathlib import Path

import numpy as np
import pandas as pd

data_dir = Path(sys.argv[1])
area = sys.argv[2] if len(sys.argv) > 2 else "Київ"
UA = {"User-Agent": "store-redistribution-study/1.0"}


def get_json(url: str, data: bytes | None = None, timeout: int = 120):
    req = urllib.request.Request(url, data=data, headers=UA)
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return json.loads(resp.read().decode("utf-8"))


cache = data_dir.parent / f"osm_supermarkets_{area}.json"
if cache.exists():
    elements = json.loads(cache.read_text(encoding="utf-8"))
else:
    q = f"""[out:json][timeout:90];
area["name"="{area}"]["boundary"="administrative"]->.a;
(node["shop"="supermarket"](area.a); way["shop"="supermarket"](area.a););
out center;"""
    res = None
    for mirror in ["https://overpass-api.de/api/interpreter", "https://overpass.kumi.systems/api/interpreter",
                   "https://overpass.private.coffee/api/interpreter"]:
        try:
            res = get_json(mirror, urllib.parse.urlencode({"data": q}).encode())
            break
        except Exception as e:  # mirror down: try the next one
            print(f"{mirror}: {e}")
            time.sleep(3)
    if res is None:
        raise SystemExit("all Overpass mirrors failed")
    elements = [{"lat": e.get("lat", e.get("center", {}).get("lat")), "lon": e.get("lon", e.get("center", {}).get("lon"))}
                for e in res["elements"]]
    elements = [e for e in elements if e["lat"] and e["lon"]]
    cache.write_text(json.dumps(elements), encoding="utf-8")
print(f"{area}: {len(elements)} supermarkets in OpenStreetMap")

stores = np.sort(pd.read_csv(data_dir / "history.csv", usecols=["store_id"]).store_id.unique())
pts = np.array([[e["lat"], e["lon"]] for e in elements])
lat0, lon0 = pts[:, 0].mean(), pts[:, 1].mean()
kx, ky = 111.32 * math.cos(math.radians(lat0)), 110.57
xy = np.c_[(pts[:, 1] - lon0) * kx, (pts[:, 0] - lat0) * ky]

# pick len(stores) supermarkets spread over the city: seeded random order, keep points >= min_km apart
rng = np.random.default_rng(len(stores))
order = rng.permutation(len(pts))
chosen, min_km = [], 0.8
while len(chosen) < len(stores):
    chosen = []
    for i in order:
        if all(math.dist(xy[i], xy[j]) >= min_km for j in chosen):
            chosen.append(i)
            if len(chosen) == len(stores):
                break
    min_km *= 0.85
print(f"chose {len(chosen)} points, min spacing {min_km / 0.85:.2f} km")

out = pd.DataFrame({"store_id": stores,
                    "x_km": np.round(xy[chosen, 0], 3), "y_km": np.round(xy[chosen, 1], 3),
                    "lat": np.round(pts[chosen, 0], 6), "lon": np.round(pts[chosen, 1], 6)})
out.to_csv(data_dir / "stores.csv", index=False)

# road distances: OSRM table service, in blocks (public demo server, a few requests only)
coords = ";".join(f"{lon},{lat}" for lat, lon in zip(out.lat, out.lon))
n = len(out)
dist = np.zeros((n, n))
dur = np.zeros((n, n))
block = 25
for s in range(0, n, block):
    src = ";".join(str(i) for i in range(s, min(n, s + block)))
    url = f"https://router.project-osrm.org/table/v1/driving/{coords}?sources={src}&annotations=distance,duration"
    res = get_json(url)
    if res.get("code") != "Ok":
        raise RuntimeError(res)
    rows = range(s, min(n, s + block))
    dist[list(rows), :] = np.array(res["distances"], dtype=float)
    dur[list(rows), :] = np.array(res["durations"], dtype=float)
    time.sleep(1.5)

ids = out.store_id.to_numpy()
pd.DataFrame([(ids[i], ids[j], round(dist[i, j] / 1000, 3), round(dur[i, j] / 60, 1))
              for i in range(n) for j in range(n) if i != j],
             columns=["from", "to", "road_km", "minutes"]).to_csv(data_dir / "distances.csv", index=False)
straight = np.array([[math.dist(xy[chosen[i]], xy[chosen[j]]) for j in range(n)] for i in range(n)])
mask = ~np.eye(n, dtype=bool)
print(f"road km: median {np.median(dist[mask]) / 1000:.1f}, road/straight ratio median {np.median(dist[mask] / 1000 / straight[mask]):.2f}")
