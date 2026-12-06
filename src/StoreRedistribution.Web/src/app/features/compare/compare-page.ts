import { Component, computed, inject } from '@angular/core';
import { AppState } from '../../core/app-state';
import { CompareRow } from '../../core/models';
import { delta, fmt, pct } from '../../shared/format';

interface Metric { label: string; pick: (r: CompareRow) => number; digits: number; lowerIsBetter: boolean; outcome?: boolean; points?: boolean; }

@Component({
  selector: 'app-compare-page',
  template: `
    @if (state.compare(); as rows) {
      <p class="intro">Сума за тестовий тиждень ({{ state.meta()?.dates?.length }} днів), ліміт {{ state.maxTrips() }} рейсів на день.
        Усі підходи працюють на тих самих запасах, поставках і попиті.</p>

      <div class="table-wrap">
        <table>
          <thead>
            <tr><th>Показник</th>@for (r of rows; track r.id) { <th>{{ r.name }}</th> }</tr>
          </thead>
          <tbody>
            @for (m of metrics; track m.label) {
              <tr>
                <td>{{ m.label }}</td>
                @for (r of rows; track r.id) {
                  <td [class.best]="isBest(rows, m, r)">
                    {{ f(m.pick(r), m.digits) }}
                    @if (r.id !== rows[0].id && m.outcome) {
                      <small>{{ m.points ? pp(m.pick(rows[0]), m.pick(r)) : d(m.pick(rows[0]), m.pick(r)) }}</small>
                    }
                  </td>
                }
              </tr>
            }
          </tbody>
        </table>
      </div>

      <section class="bars">
        @for (m of barMetrics; track m.label) {
          <figure>
            <figcaption>{{ m.label }}</figcaption>
            @for (r of rows; track r.id) {
              <div class="bar-row">
                <span class="name">{{ r.name }}</span>
                <span class="bar"><span class="fill" [style.width.%]="width(rows, m, r)"></span></span>
                <span class="val">{{ f(m.pick(r), m.digits) }}</span>
              </div>
            }
            <p class="axis">шкала від {{ f(axisMin(rows, m), m.digits) }}</p>
          </figure>
        }
      </section>
    } @else {
      <p class="placeholder">{{ state.error() ?? 'Прогін тижня для всіх підходів…' }}</p>
    }
  `,
  styles: `
    .intro { color: var(--muted); }
    .table-wrap { overflow-x: auto; background: var(--surface); border: 1px solid var(--border); border-radius: 10px; }
    table { border-collapse: collapse; width: 100%; font-variant-numeric: tabular-nums; }
    th, td { padding: 10px 12px; border-bottom: 1px solid var(--border); text-align: right; white-space: nowrap; }
    th:first-child, td:first-child { text-align: left; }
    th { color: var(--muted); font-weight: 600; font-size: 13px; }
    td.best { font-weight: 700; color: var(--good); }
    small { display: block; color: var(--muted); font-weight: 400; font-size: 12px; }
    .bars { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 300px), 1fr)); gap: 14px; margin-top: 14px; }
    figure { margin: 0; background: var(--surface); border: 1px solid var(--border); border-radius: 10px; padding: 12px; }
    figcaption { font-weight: 600; margin-bottom: 8px; }
    .bar-row { display: grid; grid-template-columns: 170px 1fr 80px; gap: 8px; align-items: center; margin: 6px 0; font-size: 13px; }
    .bar { background: var(--bg); border-radius: 4px; height: 14px; overflow: hidden; }
    .fill { display: block; height: 100%; background: var(--accent); border-radius: 4px; }
    .val { text-align: right; font-variant-numeric: tabular-nums; }
    .axis { color: var(--muted); font-size: 12px; margin: 4px 0 0; }
    .placeholder { color: var(--muted); padding: 40px 0; text-align: center; }
    @media (max-width: 520px) { .bar-row { grid-template-columns: 1fr 70px; } .bar-row .bar { grid-column: 1 / -1; grid-row: 2; } }
  `,
})
export class ComparePage {
  protected readonly state = inject(AppState);
  protected readonly f = fmt;
  protected readonly d = (a: number, b: number) => { const x = delta(a, b); return `${x > 0 ? '+' : ''}${pct(x)}`; };
  protected readonly pp = (a: number, b: number) => `${b - a > 0 ? '+' : ''}${fmt(b - a, 2)} в. п.`;

  protected readonly metrics: Metric[] = [
    { label: 'Втрачений попит', pick: r => r.result.lostDemand, digits: 1, lowerIsBetter: true, outcome: true },
    { label: 'Обслужено попиту, %', pick: r => r.servedShare * 100, digits: 2, lowerIsBetter: false, outcome: true, points: true },
    { label: 'Годин без товару', pick: r => r.result.stockoutHours, digits: 0, lowerIsBetter: true, outcome: true },
    { label: 'Залишок на кінець дня', pick: r => r.result.leftover, digits: 1, lowerIsBetter: true, outcome: true },
    { label: 'Рейсів', pick: r => r.result.trips, digits: 0, lowerIsBetter: true },
    { label: 'Перевезено, од.', pick: r => r.result.movedQuantity, digits: 1, lowerIsBetter: true },
    { label: 'Вартість рейсів', pick: r => r.result.transportCost, digits: 1, lowerIsBetter: true },
    { label: 'Загальні втрати', pick: r => r.result.totalCost, digits: 1, lowerIsBetter: true, outcome: true },
    { label: 'Час побудови плану, мс/день', pick: r => r.planMs, digits: 0, lowerIsBetter: true },
  ];
  protected readonly barMetrics = this.metrics.filter(m => ['Загальні втрати', 'Годин без товару', 'Втрачений попит'].includes(m.label));

  protected isBest(rows: CompareRow[], m: Metric, r: CompareRow) {
    if (['Рейсів', 'Перевезено, од.', 'Вартість рейсів', 'Час побудови плану, мс/день'].includes(m.label)) return false;
    const vals = rows.map(m.pick);
    const best = m.lowerIsBetter ? Math.min(...vals) : Math.max(...vals);
    return m.pick(r) === best;
  }
  /** Bars start near the smallest value so that small differences are visible; the axis start is shown. */
  protected axisMin(rows: CompareRow[], m: Metric) { return Math.min(...rows.map(m.pick)) * 0.9; }
  protected width(rows: CompareRow[], m: Metric, r: CompareRow) {
    const min = this.axisMin(rows, m), max = Math.max(...rows.map(m.pick));
    return max === min ? 100 : 5 + 95 * (m.pick(r) - min) / (max - min);
  }
}
