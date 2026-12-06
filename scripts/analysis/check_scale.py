"""Is the scaling global or per series? Look at per-series maxima and value grids.

Run: .venv/Scripts/python scripts/analysis/check_scale.py
"""
from pathlib import Path

import numpy as np
import pandas as pd

ROOT = Path(__file__).resolve().parents[2]
df = pd.read_parquet(ROOT / "data" / "raw" / "train.parquet",
                     columns=["city_id", "store_id", "product_id", "sale_amount", "hours_sale",
                              "hours_stock_status", "stock_hour6_22_cnt"])
hs = np.stack(df.hours_sale.to_numpy())
st = np.stack(df.hours_stock_status.to_numpy())
lines = []
p = lines.append

for a, b in [(6, 22), (6, 23), (7, 23), (6, 21)]:
    p(f"stock_hour6_22_cnt == sum(status[{a}:{b}]): {(st[:, a:b].sum(axis=1) == df.stock_hour6_22_cnt.to_numpy()).mean():.3f}")

df["hmax"] = hs.max(axis=1)
smax = df.groupby(["store_id", "product_id"]).agg(hmax=("hmax", "max"), dmax=("sale_amount", "max"), dmean=("sale_amount", "mean"))
p(f"\nper-series max hourly value: share == 1.0: {(np.isclose(smax.hmax, 1.0)).mean():.3f}; quantiles:\n{smax.hmax.quantile([.05, .25, .5, .75, .95, .99]).to_string()}")
p(f"per-series max daily sale: share == 1.0: {(np.isclose(smax.dmax, 1.0)).mean():.3f}; quantiles:\n{smax.dmax.quantile([.05, .25, .5, .75, .95, .99]).to_string()}")
p(f"per-series mean daily sale quantiles:\n{smax.dmean.quantile([.05, .25, .5, .75, .95]).to_string()}")

# same product in different stores of one city: how different are the scales?
c = df[df.city_id == 16].groupby(["product_id", "store_id"]).sale_amount.mean().reset_index()
spread = c.groupby("product_id").sale_amount.agg(["count", "min", "median", "max"])
spread = spread[spread["count"] >= 10]
p(f"\ncity 16, products in >=10 stores: {len(spread)}; ratio max/median of mean daily sales across stores (quantiles):\n"
  f"{(spread['max'] / spread['median']).quantile([.25, .5, .75, .95]).to_string()}")

text = "\n".join(lines)
(ROOT / "data" / "reports" / "check_scale.txt").write_text(text, encoding="utf-8")
print(text)
