import { Component, computed, input, output } from '@angular/core';
import { DayData } from '../../core/models';
import { fmt } from '../../shared/format';

interface Row {
  id: number;
  role: string;
  received: number;
  sent: number;
  hoursBase: number; hoursPlan: number;
  lostBase: number; lostPlan: number;
}

/** Stores touched by the plan: what they got or gave and how their day changed. */
@Component({
  selector: 'app-changes-table',
  template: `
    <div class="wrap">
      <table>
        <thead>
          <tr>
            <th>Магазин</th>
            <th>Що зробив план</th>
            <th>Годин без товару<br><small>без плану → з планом</small></th>
            <th>Втрачений попит<br><small>без плану → з планом</small></th>
          </tr>
        </thead>
        <tbody>
          @for (r of rows(); track r.id) {
            <tr [class.selected]="r.id === selected()" (click)="select.emit(r.id)" tabindex="0" (keydown.enter)="select.emit(r.id)">
              <td class="id">{{ r.id }}</td>
              <td>{{ r.role }}</td>
              <td>{{ r.hoursBase }} → <b [class.good]="r.hoursPlan < r.hoursBase" [class.bad]="r.hoursPlan > r.hoursBase">{{ r.hoursPlan }}</b></td>
              <td>{{ f(r.lostBase) }} → <b [class.good]="r.lostPlan < r.lostBase - 0.05" [class.bad]="r.lostPlan > r.lostBase + 0.05">{{ f(r.lostPlan) }}</b></td>
            </tr>
          }
        </tbody>
      </table>
    </div>
  `,
  styles: `
    .wrap { overflow-x: auto; max-height: 640px; overflow-y: auto; }
    table { border-collapse: collapse; width: 100%; font-size: 14px; font-variant-numeric: tabular-nums; }
    th, td { text-align: left; padding: 8px 10px; border-bottom: 1px solid var(--border); }
    th { position: sticky; top: 0; background: var(--surface); color: var(--muted); font-weight: 600; font-size: 13px; }
    th small { font-weight: 400; }
    tbody tr { cursor: pointer; }
    tbody tr:hover { background: var(--bg); }
    tr.selected { background: #e3ece7; }
    .id { font-weight: 600; }
    .good { color: var(--good); } .bad { color: var(--bad); }
  `,
})
export class ChangesTable {
  readonly day = input.required<DayData>();
  readonly selected = input(0);
  readonly select = output<number>();
  protected readonly f = fmt;

  protected readonly rows = computed<Row[]>(() => {
    const d = this.day();
    const byStore = new Map(d.stores.map(s => [s.id, s]));
    const rows = new Map<number, Row>();
    const get = (id: number) => {
      let r = rows.get(id);
      if (!r) {
        const s = byStore.get(id)!;
        const sum = (a: number[]) => a.reduce((x, y) => x + y, 0);
        r = { id, role: '', received: 0, sent: 0,
          hoursBase: sum(s.outOfStockBase), hoursPlan: sum(s.outOfStockPlan),
          lostBase: sum(s.lostBase), lostPlan: sum(s.lostPlan) };
        rows.set(id, r);
      }
      return r;
    };
    const from = new Map<number, number[]>(), to = new Map<number, number[]>();
    for (const t of d.trips.filter(t => t.approved)) {
      get(t.to).received += t.quantity;
      get(t.from).sent += t.quantity;
      to.set(t.from, [...(to.get(t.from) ?? []), t.to]);
      from.set(t.to, [...(from.get(t.to) ?? []), t.from]);
    }
    for (const r of rows.values()) {
      const parts: string[] = [];
      if (r.received) parts.push(`отримав ${fmt(r.received)} од. з ${from.get(r.id)!.join(', ')}`);
      if (r.sent) parts.push(`віддав ${fmt(r.sent)} од. в ${to.get(r.id)!.join(', ')}`);
      r.role = parts.join('; ');
    }
    return [...rows.values()].sort((a, b) => (b.lostBase - b.lostPlan) - (a.lostBase - a.lostPlan));
  });
}
