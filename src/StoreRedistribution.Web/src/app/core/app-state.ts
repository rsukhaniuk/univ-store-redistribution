import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { CompareRow, DayData, DEFAULT_PARAMS, Meta, PlanParams, tripKey } from './models';

/** Shared filters and data loaded from the API. */
@Injectable({ providedIn: 'root' })
export class AppState {
  private readonly http = inject(HttpClient);

  readonly cities = signal<string[]>([]);
  /** True once the list of networks has been received from the server. */
  readonly citiesLoaded = signal(false);
  readonly hasData = computed(() => this.cities().length > 0);
  readonly city = signal<string | null>(null);
  readonly date = signal<string | null>(null);
  readonly planner = signal(3);
  readonly maxTrips = signal(20);
  readonly params = signal<PlanParams>({ ...DEFAULT_PARAMS });
  /** Trips of the proposed plan rejected by the user ("from-to"); kept while parameters change, cleared for another network or day. */
  readonly excluded = signal<ReadonlySet<string>>(new Set());

  readonly meta = signal<Meta | null>(null);
  readonly day = signal<DayData | null>(null);
  readonly compare = signal<CompareRow[] | null>(null);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  readonly storesById = computed(() => new Map((this.meta()?.stores ?? []).map(s => [s.id, s])));
  readonly approvedTrips = computed(() => (this.day()?.trips ?? []).filter(t => t.approved));
  readonly paramsChanged = computed(() => {
    const p = this.params();
    return (Object.keys(DEFAULT_PARAMS) as (keyof PlanParams)[]).some(k => p[k] !== DEFAULT_PARAMS[k]);
  });

  /** Store selected on the map or in the table (0 = none). */
  readonly selectedStore = signal(0);

  private dayRequest = 0;

  constructor() {
    this.loadCities();

    effect(() => {
      const city = this.city();
      if (!city) return;
      this.meta.set(null);
      this.day.set(null);
      this.error.set(null);
      this.http.get<Meta>('/api/meta', { params: { city } }).subscribe({
        next: m => { this.meta.set(m); if (!m.dates.includes(this.date() ?? '')) this.date.set(m.dates[0]); },
        error: () => this.error.set('Не вдалося завантажити дані мережі.'),
      });
    });

    // rejected trips are remembered while the user changes parameters; another network or day starts with every trip approved
    effect(() => {
      this.city(); this.date();
      if (untracked(this.excluded).size) this.excluded.set(new Set());
    });

    effect(() => {
      const city = this.city(), date = this.date(), planner = this.planner(), excluded = this.excluded();
      if (!city || !date || !this.meta()) return;
      const req = ++this.dayRequest;
      this.loading.set(true);
      const params = this.planParams().set('city', city).set('date', date).set('planner', planner)
        .set('exclude', [...excluded].join(','));
      this.http.get<DayData>('/api/day', { params }).subscribe({
        next: d => { if (req !== this.dayRequest) return; this.day.set(d); this.loading.set(false); },
        error: () => { if (req !== this.dayRequest) return; this.loading.set(false); this.error.set('Не вдалося розрахувати день.'); },
      });
    });

    effect(() => {
      const city = this.city();
      if (!city) return;
      const params = this.planParams().set('city', city);
      this.compare.set(null);
      this.http.get<CompareRow[]>('/api/compare', { params }).subscribe({
        next: r => this.compare.set(r),
        error: () => this.error.set('Не вдалося завантажити порівняння.'),
      });
    });
  }

  loadCities(select?: string) {
    this.http.get<string[]>('/api/cities').subscribe({
      next: c => {
        this.cities.set(c);
        this.citiesLoaded.set(true);
        const keep = select ?? this.city();
        this.city.set(keep && c.includes(keep) ? keep : c[c.length - 1] ?? null);
        if (!c.length) { this.meta.set(null); this.day.set(null); this.compare.set(null); }
      },
      error: () => this.error.set('Не вдалося з\'єднатися з сервером (API).'),
    });
  }

  toggleTrip(key: string) {
    const s = new Set(this.excluded());
    if (s.has(key)) s.delete(key); else s.add(key);
    this.excluded.set(s);
  }

  setAllTrips(approved: boolean) {
    this.excluded.set(approved ? new Set() : new Set((this.day()?.trips ?? []).map(tripKey)));
  }

  /** maxTrips and the model parameters as query parameters. */
  private planParams() {
    const p = this.params();
    let hp = new HttpParams().set('maxTrips', this.maxTrips());
    for (const [k, v] of Object.entries(p)) hp = hp.set(k, String(v));
    return hp;
  }
}
