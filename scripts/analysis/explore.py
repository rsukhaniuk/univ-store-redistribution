"""First look at FreshRetailNet-50K: structure per city, stock-status meaning, normalization check.

Run: .venv/Scripts/python scripts/analysis/explore.py
Writes a text report to data/reports/explore.txt
"""
from pathlib import Path

import numpy as np
import pandas as pd

ROOT = Path(__file__).resolve().parents[2]
RAW = ROOT / "data" / "raw"
OUT = ROOT / "data" / "reports"
OUT.mkdir(parents=True, exist_ok=True)

df = pd.read_parquet(RAW / "train.parquet")
lines = []
p = lines.append

p(f"rows: {len(df):,}")
p(f"dates: {df.dt.min()} .. {df.dt.max()}  ({df.dt.nunique()} days)")
p(f"cities: {df.city_id.nunique()}, stores: {df.store_id.nunique()}, products: {df.product_id.nunique()}")
p(f"store-product series: {df.groupby(['store_id', 'product_id']).ngroups:,}")

# --- per city structure
g = df.groupby("city_id").agg(stores=("store_id", "nunique"), products=("product_id", "nunique"),
                               series=("store_id", lambda s: 0))
series = df.groupby(["city_id", "store_id", "product_id"]).size().reset_index().groupby("city_id").size()
g["series"] = series
# products that appear in >= 5 stores of the same city: candidates for redistribution
pc = df.groupby(["city_id", "product_id"]).store_id.nunique().reset_index(name="n_stores")
g["products_in_5plus_stores"] = pc[pc.n_stores >= 5].groupby("city_id").size()
g["max_stores_per_product"] = pc.groupby("city_id").n_stores.max()
p("\nper city:\n" + g.sort_values("stores", ascending=False).to_string())

# --- stock status meaning: sales in hours flagged 1 vs 0
hs = np.stack(df.hours_sale.to_numpy())
st = np.stack(df.hours_stock_status.to_numpy())
p(f"\nhourly arrays shape: {hs.shape}")
p(f"share of hours with status=1: {st.mean():.3f}")
p(f"mean hourly sale when status=1: {hs[st == 1].mean():.4f}; when status=0: {hs[st == 0].mean():.4f}")
p(f"share of zero sales when status=1: {(hs[st == 1] == 0).mean():.3f}; when status=0: {(hs[st == 0] == 0).mean():.3f}")
cnt = st[:, 6:23].sum(axis=1)
p(f"stock_hour6_22_cnt equals sum(status[6..22]): {(cnt == df.stock_hour6_22_cnt.to_numpy()).mean():.3f}")
p(f"hourly sales sum equals sale_amount (abs diff < 1e-6): {(np.abs(hs.sum(axis=1) - df.sale_amount.to_numpy()) < 1e-6).mean():.3f}")

# --- normalization: is there a common quantization step?
pos = hs[hs > 0]
p(f"\npositive hourly values: {pos.size:,}; smallest: {np.unique(pos)[:10]}")
dec = pd.Series(pos).map(lambda v: len(f"{v:.10f}".rstrip('0').split('.')[1]) if '.' in f"{v:.10f}".rstrip('0') else 0)
p("decimal places of positive hourly values:\n" + dec.value_counts().sort_index().to_string())
step = np.unique(pos).min()
ratio = pos / step
p(f"global smallest step: {step}; share of values that are integer multiples of it: {(np.abs(ratio - np.round(ratio)) < 1e-6).mean():.4f}")

# per product: smallest positive value per store; are they equal across stores of the product?
d = pd.DataFrame({"product_id": np.repeat(df.product_id.to_numpy(), 24), "store_id": np.repeat(df.store_id.to_numpy(), 24),
                  "v": hs.ravel()})
d = d[d.v > 0]
mins = d.groupby(["product_id", "store_id"]).v.min().reset_index()
per_prod = mins.groupby("product_id").v.agg(["min", "max", "nunique", "count"])
multi = per_prod[per_prod["count"] >= 5]
p(f"\nproducts sold in >=5 stores: {len(multi)}")
p(f"share where every store's smallest positive value is a multiple of the product's smallest: "
  f"{np.mean([np.all(np.abs(r/ m - np.round(r/m)) < 1e-6) for m, r in ((row['min'], mins[mins.product_id == pid].v.to_numpy()) for pid, row in multi.head(300).iterrows())]):.3f} (first 300 products)")
p(f"distinct smallest-step values across products (top 10):\n{per_prod['min'].round(6).value_counts().head(10).to_string()}")

(OUT / "explore.txt").write_text("\n".join(lines), encoding="utf-8")
print("\n".join(lines))
