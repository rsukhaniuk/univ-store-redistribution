import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { AppState } from './core/app-state';
import { DEFAULT_PARAMS, PlanParams } from './core/models';
import { cityLabel } from './shared/format';

interface ParamField { key: keyof PlanParams; label: string; hint: string; step: number; min: number; max: number; }

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  protected readonly state = inject(AppState);
  protected readonly tripOptions = [5, 10, 20, 40];
  protected readonly cityLabel = cityLabel;

  /** Pages in the order of work: upload data → plan → check the day → compare over the week. */
  protected readonly links = [
    { path: '/plan', label: 'План перевезень' },
    { path: '/day', label: 'Відтворення дня' },
    { path: '/compare', label: 'Порівняння підходів' },
  ];
  private readonly router = inject(Router);
  private readonly url = toSignal(
    this.router.events.pipe(filter(e => e instanceof NavigationEnd), map(e => (e as NavigationEnd).urlAfterRedirects)),
    { initialValue: this.router.url },
  );
  /** Plan, day and comparison pages need a network; until one is uploaded they show a hint instead. */
  protected readonly locked = computed(() => this.state.citiesLoaded() && !this.state.hasData() && !this.url().startsWith('/data'));

  protected readonly showParams = signal(false);
  /** Values being edited; applied to the shared state only on "Застосувати". */
  protected readonly draft = signal<PlanParams>({ ...DEFAULT_PARAMS });
  protected readonly fields: ParamField[] = [
    { key: 'shortageCost', label: 'Штраф за нестачу, за 1 од.', hint: 'утрачений продаж', step: 0.1, min: 0, max: 100 },
    { key: 'leftoverCost', label: 'Штраф за залишок, за 1 од.', hint: 'ризик списання наприкінці дня', step: 0.05, min: 0, max: 100 },
    { key: 'tripFixedCost', label: 'Вартість рейсу', hint: 'фіксована частина', step: 0.1, min: 0, max: 100 },
    { key: 'tripCostPerKm', label: 'Вартість за 1 км', hint: 'залежить від відстані', step: 0.01, min: 0, max: 10 },
    { key: 'maxShare', label: 'Частка запасу відправника', hint: 'скільки найбільше можна забрати', step: 0.05, min: 0.05, max: 1 },
  ];

  protected toggleParams() {
    if (!this.showParams()) this.draft.set({ ...this.state.params() });
    this.showParams.update(v => !v);
  }

  protected setDraft(key: keyof PlanParams, value: string) {
    const v = Number(value);
    if (Number.isFinite(v)) this.draft.update(d => ({ ...d, [key]: v }));
  }

  protected applyParams() {
    const f = this.fields;
    const d = this.draft();
    const clean = { ...d };
    for (const x of f) clean[x.key] = Math.min(x.max, Math.max(x.min, d[x.key]));
    this.draft.set(clean);
    this.state.params.set(clean);
  }

  protected resetParams() {
    this.draft.set({ ...DEFAULT_PARAMS });
    this.state.params.set({ ...DEFAULT_PARAMS });
  }
}
