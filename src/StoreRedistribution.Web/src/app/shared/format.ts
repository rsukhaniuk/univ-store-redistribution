/** Label for a network: the name typed on upload ("Мережа-Південь" → "Мережа Південь"). */
export const cityLabel = (c: string) => c.replace(/-/g, ' ');

export const fmt = (v: number, digits = 1) =>
  v.toLocaleString('uk-UA', { minimumFractionDigits: digits, maximumFractionDigits: digits });
export const pct = (v: number, digits = 1) => `${fmt(v * 100, digits)} %`;
export const delta = (before: number, after: number) => (before === 0 ? 0 : (after - before) / before);
