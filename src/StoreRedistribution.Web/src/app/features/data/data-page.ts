import { HttpClient, HttpErrorResponse, HttpEventType } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AppState } from '../../core/app-state';
import { UploadSummary } from '../../core/models';
import { cityLabel } from '../../shared/format';

interface FileSpec { name: string; required: boolean; what: string; columns: string; }

/** Upload of a new network's data: CSV files are checked on the server and, if valid, become a new network. */
@Component({
  selector: 'app-data-page',
  template: `
    <section class="card">
      <h2>Завантаження даних мережі</h2>
      <p class="hint">Виберіть CSV-файли мережі (можна всі одразу або перетягнути їх сюди). Система перевірить колонки, значення
        і узгодженість файлів між собою, побудує пробний план і додасть мережу до списку «Мережа».</p>
      @if (state.citiesLoaded() && !state.hasData()) {
        <p class="start">У системі ще немає жодної мережі. Почніть із завантаження її даних, після цього стануть доступні план перевезень,
          відтворення дня і порівняння підходів.</p>
      }

      <div class="drop" [class.over]="dragOver()" (dragover)="$event.preventDefault(); dragOver.set(true)"
           (dragleave)="dragOver.set(false)" (drop)="onDrop($event)">
        <input id="files" type="file" accept=".csv" multiple (change)="onPick($event)" />
        <label for="files">
          <strong>Вибрати файли</strong> або перетягнути їх сюди
        </label>
      </div>

      <table class="files">
        <thead><tr><th></th><th>Файл</th><th>Що містить</th><th>Колонки</th><th>Вибрано</th></tr></thead>
        <tbody>
          @for (f of specs; track f.name) {
            <tr [class.ok]="files()[f.name]">
              <td class="mark">{{ files()[f.name] ? '✓' : f.required ? '•' : '○' }}</td>
              <td><code>{{ f.name }}</code>@if (!f.required) { <span class="opt">необов'язковий</span> }</td>
              <td>{{ f.what }}</td>
              <td class="cols">{{ f.columns }}</td>
              <td>{{ files()[f.name] ? size(files()[f.name]!.size) : '—' }}</td>
            </tr>
          }
        </tbody>
      </table>
      @if (ignored().length) { <p class="warn">Пропущено файли з іншими назвами: {{ ignored().join(', ') }}</p> }

      <div class="row">
        <label class="name">Назва мережі
          <input type="text" maxlength="40" placeholder="наприклад, Мережа Південь" [value]="name()" (input)="name.set($any($event.target).value)" />
        </label>
        <button type="button" class="primary" (click)="upload()" [disabled]="!canUpload()">Завантажити і перевірити</button>
        <button type="button" (click)="clear()" [disabled]="busy()">Очистити</button>
      </div>

      @if (busy()) {
        <div class="progress" role="progressbar" [attr.aria-valuenow]="progress()">
          <div class="bar" [style.width.%]="progress()"></div>
        </div>
        <p class="hint">{{ progress() < 100 ? 'Передавання файлів: ' + progress() + ' %' : 'Перевірка даних і пробний розрахунок плану…' }}</p>
      }

      @if (errors().length) {
        <div class="result bad">
          <strong>Дані не прийнято:</strong>
          <ul>@for (e of errors(); track e) { <li>{{ e }}</li> }</ul>
        </div>
      }

      @if (summary(); as s) {
        <div class="result good">
          <strong>Мережу «{{ label(s.name) }}» додано.</strong>
          <div class="facts">
            <div><span>Магазинів</span><b>{{ s.stores }}</b></div>
            <div><span>Товарів</span><b>{{ s.products }}</b></div>
            <div><span>Пар магазин–товар</span><b>{{ s.pairs }}</b></div>
            <div><span>Історія продажів</span><b>{{ s.historyDays }} дн. ({{ s.historyFrom }} – {{ s.historyTo }})</b></div>
            <div><span>Днів для планування</span><b>{{ s.planDays.length }}</b></div>
            <div><span>Відстані</span><b>{{ s.roadDistances ? 'по дорогах' : 'по прямій' }}</b></div>
          </div>
          @if (s.warnings.length) {
            <ul class="warnings">@for (w of s.warnings; track w) { <li>{{ w }}</li> }</ul>
          }
          <div class="row">
            <button type="button" class="primary" (click)="open(s.name, '/plan')">Побудувати план</button>
            <button type="button" (click)="open(s.name, '/day')">Відтворити день на карті</button>
          </div>
        </div>
      }
    </section>

    @if (state.hasData()) {
    <section class="card">
      <h2>Мережі в системі</h2>
      <table class="files">
        <thead><tr><th>Назва</th><th></th></tr></thead>
        <tbody>
          @for (c of state.cities(); track c) {
            <tr>
              <td>{{ label(c) }} @if (c === state.city()) { <span class="opt">вибрана</span> }</td>
              <td class="act">
                <button type="button" (click)="open(c, '/plan')">Відкрити</button>
                <button type="button" class="danger" (click)="remove(c)">Видалити</button>
              </td>
            </tr>
          }
        </tbody>
      </table>
    </section>
    }
  `,
  styles: `
    .card { background: var(--surface); border: 1px solid var(--border); border-radius: 10px; padding: 16px 18px; margin-bottom: 16px; }
    h2 { margin: 0 0 6px; font-size: 18px; }
    .hint { color: var(--muted); font-size: 13px; margin: 4px 0 12px; }
    .drop { position: relative; border: 2px dashed var(--border); border-radius: 10px; padding: 26px; text-align: center; color: var(--muted); transition: background .15s, border-color .15s; }
    .drop.over { border-color: var(--accent); background: rgba(46,125,91,.06); }
    .drop input { position: absolute; inset: 0; opacity: 0; cursor: pointer; }
    .drop strong { color: var(--accent); }
    table.files { width: 100%; border-collapse: collapse; font-size: 14px; margin-top: 12px; }
    .files th, .files td { text-align: left; padding: 7px 8px; border-bottom: 1px solid var(--border); vertical-align: top; }
    .files th { color: var(--muted); font-size: 13px; font-weight: 600; }
    .files tr.ok td { background: rgba(46,125,91,.06); }
    .mark { width: 18px; color: var(--muted); } tr.ok .mark { color: var(--good); font-weight: 700; }
    .cols { font-family: ui-monospace, Consolas, monospace; font-size: 12px; color: var(--muted); }
    .opt { margin-left: 6px; font-size: 12px; color: var(--muted); }
    .row { display: flex; flex-wrap: wrap; gap: 10px; align-items: flex-end; margin-top: 14px; }
    .name { display: flex; flex-direction: column; gap: 4px; font-size: 12px; color: var(--muted); flex: 0 1 320px; }
    input[type=text] { min-height: 36px; padding: 0 10px; border: 1px solid var(--border); border-radius: 8px; font: inherit; font-size: 14px; color: var(--text); }
    button { min-height: 36px; padding: 0 14px; border: 1px solid var(--border); border-radius: 8px; background: var(--surface); color: var(--text); font: inherit; font-size: 14px; cursor: pointer; }
    button.primary { background: var(--accent); border-color: var(--accent); color: #fff; }
    button.danger { color: var(--bad); }
    button:disabled { opacity: .5; cursor: default; }
    .act { text-align: right; white-space: nowrap; } .act button { margin-left: 6px; }
    .progress { height: 8px; background: var(--border); border-radius: 4px; overflow: hidden; margin-top: 14px; }
    .bar { height: 100%; background: var(--accent); transition: width .2s; }
    .result { margin-top: 14px; padding: 12px 14px; border-radius: 10px; }
    .result.bad { background: #fbe3df; color: #8a2a1d; }
    .result.good { background: rgba(46,125,91,.08); border: 1px solid rgba(46,125,91,.35); }
    .result ul { margin: 6px 0 0; padding-left: 20px; }
    .facts { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 8px; margin: 10px 0; }
    .facts div { display: flex; flex-direction: column; gap: 2px; } .facts span { color: var(--muted); font-size: 12px; }
    .warnings { color: #8a5a00; font-size: 13px; }
    .warn { color: #8a5a00; font-size: 13px; }
    .start { margin: 0 0 12px; padding: 10px 12px; border-radius: 8px; background: rgba(46,125,91,.08); font-size: 14px; }
  `,
})
export class DataPage {
  protected readonly state = inject(AppState);
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  protected readonly specs: FileSpec[] = [
    { name: 'stores.csv', required: true, what: 'магазини мережі та їх координати', columns: 'store_id, lat, lon' },
    { name: 'history.csv', required: true, what: 'історія погодинних продажів і годин без товару', columns: 'store_id, product_id, dt, weekday, discount, holiday, s0…s23, o0…o23' },
    { name: 'test.csv', required: true, what: 'дні, для яких будується план (у тому ж форматі)', columns: 'як у history.csv' },
    { name: 'distances.csv', required: false, what: 'відстані між магазинами дорогами', columns: 'from, to, road_km' },
  ];

  protected readonly files = signal<Record<string, File | undefined>>({});
  protected readonly ignored = signal<string[]>([]);
  protected readonly name = signal('');
  protected readonly dragOver = signal(false);
  protected readonly busy = signal(false);
  protected readonly progress = signal(0);
  protected readonly errors = signal<string[]>([]);
  protected readonly summary = signal<UploadSummary | null>(null);

  protected readonly canUpload = computed(() =>
    !this.busy() && this.name().trim().length > 0 && this.specs.every(s => !s.required || this.files()[s.name]));

  protected readonly label = cityLabel;
  protected size = (b: number) => (b > 1e6 ? `${(b / 1e6).toFixed(1)} МБ` : `${Math.max(1, Math.round(b / 1e3))} КБ`);

  protected onPick(e: Event) {
    const input = e.target as HTMLInputElement;
    this.addFiles(input.files);
    input.value = '';
  }

  protected onDrop(e: DragEvent) {
    e.preventDefault();
    this.dragOver.set(false);
    this.addFiles(e.dataTransfer?.files ?? null);
  }

  private addFiles(list: FileList | null) {
    if (!list) return;
    const next = { ...this.files() };
    const ignored: string[] = [];
    for (const f of Array.from(list)) {
      const n = f.name.toLowerCase();
      if (this.specs.some(s => s.name === n)) next[n] = f; else ignored.push(f.name);
    }
    this.files.set(next);
    this.ignored.set(ignored);
    this.errors.set([]);
    this.summary.set(null);
  }

  protected clear() {
    this.files.set({});
    this.ignored.set([]);
    this.errors.set([]);
    this.summary.set(null);
  }

  protected upload() {
    const form = new FormData();
    form.append('name', this.name().trim());
    for (const [n, f] of Object.entries(this.files())) if (f) form.append('files', f, n);
    this.busy.set(true);
    this.progress.set(0);
    this.errors.set([]);
    this.summary.set(null);
    this.http.post<UploadSummary>('/api/datasets', form, { reportProgress: true, observe: 'events' }).subscribe({
      next: ev => {
        if (ev.type === HttpEventType.UploadProgress && ev.total) this.progress.set(Math.round((100 * ev.loaded) / ev.total));
        if (ev.type === HttpEventType.Response && ev.body) {
          this.busy.set(false);
          this.summary.set(ev.body);
          this.files.set({});
          this.state.loadCities(ev.body.name);
        }
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        this.errors.set(e.error?.errors ?? [e.status === 413 ? 'Файли завеликі.' : 'Сервер не відповідає або сталася помилка під час перевірки.']);
      },
    });
  }

  protected open(city: string, page: string) {
    this.state.loadCities(city);
    this.router.navigateByUrl(page);
  }

  protected remove(city: string) {
    if (!confirm(`Видалити мережу «${cityLabel(city)}»?`)) return;
    this.http.delete(`/api/datasets/${encodeURIComponent(city)}`).subscribe({
      next: () => {
        if (this.summary()?.name === city) this.summary.set(null);
        this.state.loadCities(this.state.city() === city ? undefined : this.state.city() ?? undefined);
      },
      error: () => this.errors.set(['Не вдалося видалити мережу.']),
    });
  }
}
