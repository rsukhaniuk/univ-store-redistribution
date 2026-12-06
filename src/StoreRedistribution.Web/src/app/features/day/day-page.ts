import { Component, OnDestroy, computed, effect, inject, signal } from '@angular/core';
import { AppState } from '../../core/app-state';
import { delta, fmt, pct } from '../../shared/format';
import { ChangesTable } from './changes-table';
import { CityMap } from './city-map';
import { HourlyChart } from './hourly-chart';

@Component({
  selector: 'app-day-page',
  imports: [CityMap, ChangesTable, HourlyChart],
  template: `
    @if (state.day(); as d) {
      <section class="hourbar">
        <button type="button" class="play" (click)="toggle()" [attr.aria-label]="playing() ? 'Пауза' : 'Відтворити день'">{{ playing() ? '❚❚' : '▶' }}</button>
        <label for="hour">Година: <strong>{{ hour() }}:00</strong></label>
        <input id="hour" type="range" min="0" [max]="d.hours.length - 1" [value]="hourIndex()"
               (input)="hourIndex.set(+$any($event.target).value); playing.set(false)" />
        <span class="hint">план складено о 6:00, товар прибуває о {{ d.arrivalHour }}:00</span>
      </section>

      <section class="kpis">
        @for (k of kpis(); track k.label) {
          <div class="kpi">
            <div class="label">{{ k.label }}</div>
            <div class="values"><span class="base">{{ k.base }}</span> → <span class="plan">{{ k.plan }}</span></div>
            <div class="delta" [class.good]="k.good" [class.bad]="k.bad">{{ k.delta }}</div>
          </div>
        }
      </section>

      <section class="main">
        <div class="card map-card">
          <div class="card-head">
            <h2>Карта магазинів о {{ hour() }}:00</h2>
            <div class="toggle" role="group" aria-label="Що показати на карті">
              <button type="button" [class.on]="!showPlan()" (click)="showPlan.set(false)">Без перевезень</button>
              <button type="button" [class.on]="showPlan()" (click)="showPlan.set(true)">З планом ({{ state.approvedTrips().length }} рейсів)</button>
            </div>
          </div>
          <app-city-map [stores]="state.meta()!.stores" [hours]="d.stores" [hourIndex]="hourIndex()" [hour]="hour()"
                        [showPlan]="showPlan()" [trips]="state.approvedTrips()" [arrivalHour]="d.arrivalHour"
                        [selected]="state.selectedStore()" (storeClick)="toggleStore($event)" />
          <p class="legend">
            <span class="sw" style="background: rgb(46,125,91)"></span> усе є
            <span class="sw" style="background: rgb(233,162,59)"></span> бракує частини товарів
            <span class="sw" style="background: rgb(217,79,61)"></span> бракує половини і більше ·
            великі точки з темною обвідкою — магазини, яких торкнувся план; стрілка — рейс, пунктир — товар ще в дорозі.
          </p>
          <p class="note">Демонстраційна прив'язка: магазини з набору даних розміщено на адресах реальних супермаркетів Києва з OpenStreetMap{{ state.meta()!.roadDistances ? ', відстані пораховано по дорогах' : '' }}. Самі дані — продажі іншої мережі.</p>
        </div>

        <div class="card">
          <div class="card-head"><h2>Що змінив план</h2><span class="hint">натисніть рядок, щоб знайти магазин на карті</span></div>
          <app-changes-table [day]="d" [selected]="state.selectedStore()" (select)="toggleStore($event)" />
        </div>
      </section>

      <section class="charts">
        <app-hourly-chart caption="Товарів без наявності по годинах (усі магазини)" [hours]="d.hours"
                          [a]="oosBase()" [b]="oosPlan()" labelA="Без перевезень" [labelB]="d.planner.name"
                          [hourIndex]="hourIndex()" [arrivalHour]="d.arrivalHour" />
        <app-hourly-chart caption="Втрачений попит по годинах, умовні одиниці" [hours]="d.hours"
                          [a]="lostBase()" [b]="lostPlan()" labelA="Без перевезень" [labelB]="d.planner.name"
                          [hourIndex]="hourIndex()" [arrivalHour]="d.arrivalHour" />
      </section>
    } @else {
      <p class="placeholder">{{ state.error() ?? 'Розрахунок дня…' }}</p>
    }
  `,
  styles: `
    .hourbar { display: flex; flex-wrap: wrap; align-items: center; gap: 12px; background: var(--surface); border: 1px solid var(--border); border-radius: 10px; padding: 10px 14px; }
    .hourbar input { flex: 1 1 200px; min-width: 0; accent-color: var(--accent); }
    .play { width: 44px; height: 44px; border-radius: 50%; border: none; background: var(--accent); color: #fff; font-size: 16px; cursor: pointer; }
    .hint { color: var(--muted); font-size: 13px; }
    .kpis { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 160px), 1fr)); gap: 10px; margin: 14px 0; }
    .kpi { background: var(--surface); border: 1px solid var(--border); border-radius: 10px; padding: 10px 12px; }
    .label { color: var(--muted); font-size: 13px; }
    .values { font-size: 18px; margin: 4px 0; font-variant-numeric: tabular-nums; }
    .base { color: var(--muted-strong); } .plan { font-weight: 700; }
    .delta { font-size: 13px; color: var(--muted); } .delta.good { color: var(--good); } .delta.bad { color: var(--bad); }
    .main { display: grid; grid-template-columns: minmax(0, 3fr) minmax(0, 2fr); gap: 14px; }
    @media (max-width: 1000px) { .main { grid-template-columns: minmax(0, 1fr); } }
    .card { background: var(--surface); border: 1px solid var(--border); border-radius: 10px; padding: 12px; min-width: 0; }
    .card-head { display: flex; flex-wrap: wrap; gap: 8px 16px; align-items: center; justify-content: space-between; margin-bottom: 10px; }
    h2 { font-size: 16px; margin: 0; }
    .toggle { display: inline-flex; border: 1px solid var(--border); border-radius: 8px; overflow: hidden; }
    .toggle button { border: none; background: var(--surface); color: var(--text); padding: 8px 12px; cursor: pointer; min-height: 36px; }
    .toggle button.on { background: var(--accent); color: #fff; }
    .legend, .note { color: var(--muted); font-size: 13px; margin: 8px 0 0; }
    .sw { display: inline-block; width: 12px; height: 12px; border-radius: 50%; vertical-align: middle; margin: 0 2px 0 8px; }
    .charts { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 320px), 1fr)); gap: 14px; margin-top: 14px; }
    .charts > * { min-width: 0; }
    .placeholder { color: var(--muted); padding: 40px 0; text-align: center; }
  `,
})
export class DayPage implements OnDestroy {
  protected readonly state = inject(AppState);
  protected readonly hourIndex = signal(4);
  protected readonly playing = signal(false);
  protected readonly showPlan = signal(true);

  protected readonly hour = computed(() => this.state.day()?.hours[this.hourIndex()] ?? 6);
  private readonly sum = (pick: (s: NonNullable<ReturnType<AppState['day']>>['stores'][number]) => number[]) =>
    computed(() => {
      const d = this.state.day();
      if (!d) return [];
      return d.hours.map((_, i) => d.stores.reduce((acc, s) => acc + pick(s)[i], 0));
    });
  protected readonly oosBase = this.sum(s => s.outOfStockBase);
  protected readonly oosPlan = this.sum(s => s.outOfStockPlan);
  protected readonly lostBase = this.sum(s => s.lostBase);
  protected readonly lostPlan = this.sum(s => s.lostPlan);

  protected readonly kpis = computed(() => {
    const d = this.state.day();
    if (!d) return [];
    const b = d.baseline, r = d.result;
    const row = (label: string, x: number, y: number, digits = 1, lowerIsBetter = true, points = false) => {
      const dl = points ? y - x : delta(x, y);
      return {
        label, base: fmt(x, digits), plan: fmt(y, digits),
        delta: x === y ? 'без змін' : points ? `${dl > 0 ? '+' : ''}${fmt(dl, 2)} в. п.` : `${dl > 0 ? '+' : ''}${pct(dl)}`,
        good: lowerIsBetter ? y < x : y > x, bad: lowerIsBetter ? y > x : y < x,
      };
    };
    return [
      row('Втрачений попит', b.lostDemand, r.lostDemand),
      row('Обслужено попиту, %', (1 - b.lostDemand / b.demand) * 100, (1 - r.lostDemand / r.demand) * 100, 2, false, true),
      row('Годин без товару', b.stockoutHours, r.stockoutHours, 0),
      row('Залишок на кінець дня', b.leftover, r.leftover),
      { label: 'Рейсів / вартість', base: '0', plan: `${r.trips} / ${fmt(r.transportCost)}`, delta: `перевезено ${fmt(r.movedQuantity)} од.`, good: false, bad: false },
      row('Загальні втрати', b.totalCost, r.totalCost),
    ];
  });

  constructor() {
    effect(() => { this.state.day(); this.hourIndex.set(4); });
  }

  protected toggleStore(id: number) { this.state.selectedStore.update(s => (s === id ? 0 : id)); }

  protected toggle() {
    if (this.playing()) { this.playing.set(false); return; }
    const d = this.state.day();
    if (!d) return;
    if (this.hourIndex() >= d.hours.length - 1) this.hourIndex.set(0);
    this.playing.set(true);
  }

  private readonly ticker = effect(onCleanup => {
    if (!this.playing()) return;
    const id = setInterval(() => {
      const d = this.state.day();
      if (!d || this.hourIndex() >= d.hours.length - 1) { this.playing.set(false); return; }
      this.hourIndex.update(i => i + 1);
    }, 700);
    onCleanup(() => clearInterval(id));
  });

  ngOnDestroy() { this.playing.set(false); }
}
