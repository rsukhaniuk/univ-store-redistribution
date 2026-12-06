"""Export one city of FreshRetailNet-50K into compact CSV files for the .NET simulator.

Run: .venv/Scripts/python scripts/prepare_city.py [city_id] [min_stores]
Outputs (data/city<id>/):
  history.csv  - train split (90 days), only products sold in >= min_stores stores of the city
  test.csv     - eval split (the following 7 days), same products/stores
  stores.csv   - store_id, x_km, y_km  (synthetic coordinates: the dataset has none; seeded, reproducible)
Each row: store_id, product_id, dt, weekday, discount, holiday, s0..s23 (hourly sales), o0..o23 (1 = out of stock)
"""
import sys
from pathlib import Path

import numpy as np
import pandas as pd

ROOT = Path(__file__).resolve().parents[1]
city = int(sys.argv[1]) if len(sys.argv) > 1 else 16
min_stores = int(sys.argv[2]) if len(sys.argv) > 2 else 5
out = ROOT / "data" / f"city{city}"
out.mkdir(parents=True, exist_ok=True)

cols = ["city_id", "store_id", "product_id", "dt", "hours_sale", "hours_stock_status", "discount", "holiday_flag"]
train = pd.read_parquet(ROOT / "data" / "raw" / "train.parquet", columns=cols)
test = pd.read_parquet(ROOT / "data" / "raw" / "eval.parquet", columns=cols)
train, test = train[train.city_id == city], test[test.city_id == city]

n_stores = train.groupby("product_id").store_id.nunique()
products = n_stores[n_stores >= min_stores].index
train, test = train[train.product_id.isin(products)], test[test.product_id.isin(products)]


def flatten(df: pd.DataFrame) -> pd.DataFrame:
    s = np.round(np.stack(df.hours_sale.to_numpy()), 4)
    o = np.stack(df.hours_stock_status.to_numpy()).astype(int)
    base = pd.DataFrame({
        "store_id": df.store_id.to_numpy(),
        "product_id": df.product_id.to_numpy(),
        "dt": df.dt.to_numpy(),
        "weekday": pd.to_datetime(df.dt).dt.day_of_week.to_numpy(),
        "discount": df.discount.round(4).to_numpy(),
        "holiday": df.holiday_flag.to_numpy(),
    })
    sales = pd.DataFrame(s, columns=[f"s{h}" for h in range(24)])
    oos = pd.DataFrame(o, columns=[f"o{h}" for h in range(24)])
    return pd.concat([base, sales, oos], axis=1).sort_values(["dt", "store_id", "product_id"])


flatten(train).to_csv(out / "history.csv", index=False)
flatten(test).to_csv(out / "test.csv", index=False)

stores = np.sort(train.store_id.unique())
rng = np.random.default_rng(city)
r = 12 * np.sqrt(rng.random(len(stores)))      # uniform inside a 12 km radius
phi = 2 * np.pi * rng.random(len(stores))
pd.DataFrame({"store_id": stores, "x_km": np.round(r * np.cos(phi), 3), "y_km": np.round(r * np.sin(phi), 3)}) \
    .to_csv(out / "stores.csv", index=False)

print(f"city {city}: stores {len(stores)}, products {len(products)}, "
      f"history rows {len(train):,} ({train.dt.min()}..{train.dt.max()}), test rows {len(test):,} ({test.dt.min()}..{test.dt.max()})")
