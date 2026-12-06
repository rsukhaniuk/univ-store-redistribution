import { Component, computed, inject, signal } from '@angular/core';
import { AppState } from '../../core/app-state';
import { Trip, tripKey } from '../../core/models';
import { cityLabel, delta, fmt, pct } from '../../shared/format';

@Component({
  selector: 'app-plan-page',
  template: `
    @if (state.day(); as d) {
      <section class="summary">
        <div><span class="label">Підхід</span><strong>{{ d.planner.name }}</strong></div>
        <div><span class="label">Дата</span><strong>{{ d.date }}</strong></div>
        <div><span class="label">Затверджено рейсів</span><strong>{{ approvedCount() }} з {{ d.trips.length }}</strong></div>
        <div><span class="label">Перевезено, од.</span><strong>{{ f(d.result.movedQuantity) }}</strong></div>
        <div><span class="label">Вартість рейсів</span><strong>{{ f(d.result.transportCost) }}</strong></div>
        <div class="effect">
          <span class="label">Втрачений попит за день</span>
          <strong>{{ f(d.baseline.lostDemand) }} → {{ f(d.result.lostDemand) }}</strong>
          <span class="delta" [class.good]="d.result.lostDemand < d.baseline.lostDemand">{{ change(d.baseline.lostDemand, d.result.lostDemand) }}</span>
        </div>
        <div class="effect">
          <span class="label">Загальні витрати</span>
          <strong>{{ f(d.baseline.totalCost) }} → {{ f(d.result.totalCost) }}</strong>
          <span class="delta" [class.good]="d.result.totalCost < d.baseline.totalCost">{{ change(d.baseline.totalCost, d.result.totalCost) }}</span>
        </div>
      </section>
      <p class="hint">«До» — день без перевезень, «після» — день лише із затвердженими рейсами (перевірка на фактичних продажах).
        @if (state.loading()) { <strong>Перерахунок…</strong> }</p>

      <div class="toolbar">
        <label for="store">Магазин:</label>
        <select id="store" [value]="storeFilter()" (change)="storeFilter.set(+$any($event.target).value)">
          <option [value]="0">усі</option>
          @for (id of storesInPlan(); track id) { <option [value]="id">{{ id }}</option> }
        </select>
        <span class="spacer"></span>
        <button type="button" (click)="state.setAllTrips(true)" [disabled]="approvedCount() === d.trips.length">Затвердити всі</button>
        <button type="button" (click)="state.setAllTrips(false)" [disabled]="approvedCount() === 0">Відхилити всі</button>
        <button type="button" class="primary" (click)="exportCsv()" [disabled]="approvedCount() === 0">Завантажити план (CSV)</button>
      </div>
      <p class="hint">Галочка — рейс затверджено. Зніміть її, щоб відхилити рейс: результат дня перерахується без нього. Натисніть на рейс, щоб побачити товари і чому їх варто везти.</p>

      @if (trips().length === 0) {
        <p class="placeholder">Для цього підходу перевезень немає.</p>
      }
      @for (t of trips(); track t.from + '-' + t.to; let first = $first) {
        <details class="trip" [open]="first" [class.rejected]="!t.approved">
          <summary>
            <input type="checkbox" [checked]="t.approved" (click)="$event.stopPropagation()" (change)="state.toggleTrip(key(t))"
                   [attr.aria-label]="'Затвердити рейс ' + t.from + ' → ' + t.to" />
            <span class="route">Магазин {{ t.from }} → Магазин {{ t.to }}</span>
            <span class="meta">{{ t.transfers.length }} товарів · {{ f(t.quantity) }} од. · {{ f(t.km) }} км · вартість {{ f(t.cost, 2) }}</span>
            @if (!t.approved) { <span class="tag">відхилено</span> }
          </summary>
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Товар</th><th>Кількість</th>
                  <th>Отримувач: запас / очікуваний попит</th><th>Ризик нестачі в отримувача</th>
                  <th>Відправник: запас / очікуваний попит</th><th>Ризик нестачі у відправника</th>
                </tr>
              </thead>
              <tbody>
                @for (x of t.transfers; track x.productId) {
                  <tr>
                    <td>{{ x.productId }}</td>
                    <td>{{ f(x.quantity) }}</td>
                    <td>{{ f(x.destinationSupply, 2) }} / {{ f(x.destinationExpectedDemand, 2) }}</td>
                    <td><span class="risk">{{ p(x.destinationRiskBefore) }}</span> → <span class="risk after good">{{ p(x.destinationRiskAfter) }}</span></td>
                    <td>{{ f(x.sourceSupply, 2) }} / {{ f(x.sourceExpectedDemand, 2) }}</td>
                    <td><span class="risk">{{ p(x.sourceRiskBefore) }}</span> → <span class="risk after" [class.warn]="x.sourceRiskAfter > x.sourceRiskBefore">{{ p(x.sourceRiskAfter) }}</span></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </details>
      }
      <p class="note">Ризик нестачі — частка сценаріїв попиту (28 минулих днів), у яких попиту до кінця дня більше, ніж товару разом із запланованими поставками. Кількість — в умовних одиницях набору даних.</p>
    } @else {
      <p class="placeholder">{{ state.error() ?? 'Розрахунок плану…' }}</p>
    }
  `,
  styles: `
    .summary { display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); gap: 10px; margin-bottom: 14px; }
    .summary div { background: var(--surface); border: 1px solid var(--border); border-radius: 10px; padding: 10px 12px; display: flex; flex-direction: column; gap: 4px; }
    .label { color: var(--muted); font-size: 13px; }
    .toolbar { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; margin-bottom: 10px; }
    .summary .effect { border-color: var(--accent); }
    .delta { font-size: 13px; color: var(--muted); } .delta.good { color: var(--good); }
    .spacer { flex: 1; }
    .toolbar button { min-height: 36px; padding: 0 12px; border: 1px solid var(--border); border-radius: 8px; background: var(--surface); color: var(--text); font: inherit; font-size: 14px; cursor: pointer; }
    .toolbar button.primary { background: var(--accent); border-color: var(--accent); color: #fff; }
    .toolbar button:disabled { opacity: .5; cursor: default; }
    summary input[type=checkbox] { width: 18px; height: 18px; accent-color: var(--accent); cursor: pointer; align-self: center; }
    .trip.rejected { opacity: .55; }
    .trip.rejected .route { text-decoration: line-through; }
    .tag { font-size: 12px; padding: 2px 8px; border-radius: 999px; background: #fbe3df; color: #8a2a1d; }
    .toolbar select { min-height: 36px; padding: 0 8px; border: 1px solid var(--border); border-radius: 8px; background: var(--surface); color: var(--text); }
    .hint { color: var(--muted); font-size: 13px; margin: 0 0 10px; }
    .trip { background: var(--surface); border: 1px solid var(--border); border-radius: 10px; margin-bottom: 8px; }
    summary { cursor: pointer; padding: 12px 14px; display: flex; flex-wrap: wrap; gap: 6px 16px; align-items: baseline; }
    .route { font-weight: 600; }
    .meta { color: var(--muted); font-size: 14px; }
    .table-wrap { overflow-x: auto; padding: 0 14px 12px; }
    table { border-collapse: collapse; width: 100%; font-size: 14px; font-variant-numeric: tabular-nums; }
    th, td { text-align: left; padding: 6px 8px; border-bottom: 1px solid var(--border); white-space: nowrap; }
    th { color: var(--muted); font-weight: 600; font-size: 13px; }
    .risk.after { font-weight: 700; } .good { color: var(--good); } .warn { color: var(--bad); }
    .note { color: var(--muted); font-size: 13px; margin-top: 12px; }
    .placeholder { color: var(--muted); padding: 40px 0; text-align: center; }
  `,
})
export class PlanPage {
  protected readonly state = inject(AppState);
  protected readonly storeFilter = signal(0);
  protected readonly f = fmt;
  protected readonly p = (v: number) => pct(v, 0);

  protected readonly storesInPlan = computed(() => {
    const ids = new Set<number>();
    for (const t of this.state.day()?.trips ?? []) { ids.add(t.from); ids.add(t.to); }
    return [...ids].sort((a, b) => a - b);
  });
  protected readonly trips = computed(() => {
    const id = this.storeFilter();
    const trips = this.state.day()?.trips ?? [];
    return id ? trips.filter(t => t.from === id || t.to === id) : trips;
  });
  protected readonly approvedCount = computed(() => this.state.approvedTrips().length);
  protected readonly key = tripKey;
  protected change(before: number, after: number) {
    const d = delta(before, after);
    return `${d <= 0 ? '' : '+'}${fmt(d * 100)} %`;
  }

  /** Approved trips as a CSV file that opens in Excel (semicolons, decimal commas, UTF-8 with BOM). */
  protected exportCsv() {
    const d = this.state.day();
    if (!d) return;
    const num = (v: number, digits = 2) => v.toFixed(digits).replace('.', ',');
    const rows: (string | number)[][] = [[
      'Дата', 'Підхід', 'Відправник', 'Отримувач', 'Відстань, км', 'Вартість рейсу', 'Товар', 'Кількість, од.',
      'Ризик нестачі в отримувача до', 'Ризик нестачі в отримувача після', 'Ризик нестачі у відправника до', 'Ризик нестачі у відправника після',
    ]];
    for (const t of d.trips.filter((t: Trip) => t.approved))
      for (const x of t.transfers)
        rows.push([d.date, d.planner.name, t.from, t.to, num(t.km, 1), num(t.cost), x.productId, num(x.quantity),
          pct(x.destinationRiskBefore, 0), pct(x.destinationRiskAfter, 0), pct(x.sourceRiskBefore, 0), pct(x.sourceRiskAfter, 0)]);
    const csv = '\uFEFF' + rows.map(r => r.map(v => `"${String(v).replace(/"/g, '""')}"`).join(';')).join('\r\n');
    const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
    const a = document.createElement('a');
    a.href = url;
    a.download = `план-${cityLabel(this.state.city() ?? '').replace(/\s+/g, '-')}-${d.date}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  }
}
