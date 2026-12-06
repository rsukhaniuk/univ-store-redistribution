import { Component, computed, input } from '@angular/core';

/** Two-series line chart over the hours of the day (SVG, no dependencies). */
@Component({
  selector: 'app-hourly-chart',
  template: `
    <figure class="chart">
      <figcaption>{{ caption() }}</figcaption>
      <svg viewBox="0 0 640 220" role="img" [attr.aria-label]="caption()">
        @for (g of grid(); track g.y) {
          <line x1="44" [attr.y1]="g.y" x2="630" [attr.y2]="g.y" class="grid" />
          <text x="38" [attr.y]="g.y + 4" class="tick" text-anchor="end">{{ g.label }}</text>
        }
        @for (x of xTicks(); track x.h) {
          <text [attr.x]="x.x" y="214" class="tick" text-anchor="middle">{{ x.h }}</text>
        }
        <line [attr.x1]="markerX()" y1="10" [attr.x2]="markerX()" y2="196" class="marker" />
        @if (arrivalX() !== null) {
          <line [attr.x1]="arrivalX()" y1="10" [attr.x2]="arrivalX()" y2="196" class="arrival" />
          <text [attr.x]="arrivalX()! + 4" y="20" class="tick">прибуття</text>
        }
        <polyline [attr.points]="pointsA()" class="a" />
        <polyline [attr.points]="pointsB()" class="b" />
      </svg>
      <div class="legend"><span class="sw a"></span>{{ labelA() }} <span class="sw b"></span>{{ labelB() }}</div>
    </figure>
  `,
  styles: `
    .chart { margin: 0; background: var(--surface); border: 1px solid var(--border); border-radius: 10px; padding: 10px; }
    figcaption { font-weight: 600; margin-bottom: 6px; }
    svg { width: 100%; height: auto; display: block; }
    .grid { stroke: var(--border); stroke-width: 1; }
    .tick { fill: var(--muted); font-size: 11px; }
    polyline { fill: none; stroke-width: 2.5; stroke-linejoin: round; }
    polyline.a { stroke: var(--muted-strong); }
    polyline.b { stroke: var(--accent); }
    .marker { stroke: var(--text); stroke-width: 1; stroke-dasharray: 3 3; }
    .arrival { stroke: var(--accent); stroke-width: 1; opacity: .5; }
    .legend { display: flex; gap: 14px; align-items: center; font-size: 13px; color: var(--muted); margin-top: 4px; }
    .sw { display: inline-block; width: 18px; height: 3px; margin-right: 4px; vertical-align: middle; }
    .sw.a { background: var(--muted-strong); } .sw.b { background: var(--accent); }
  `,
})
export class HourlyChart {
  readonly caption = input.required<string>();
  readonly hours = input.required<number[]>();
  readonly a = input.required<number[]>();
  readonly b = input.required<number[]>();
  readonly labelA = input('A');
  readonly labelB = input('B');
  readonly hourIndex = input(0);
  readonly arrivalHour = input<number | null>(null);

  private readonly max = computed(() => niceMax(Math.max(1, ...this.a(), ...this.b())));
  private x = (i: number) => 44 + (586 * i) / Math.max(1, this.hours().length - 1);
  private y = (v: number) => 196 - (186 * v) / this.max();

  protected readonly grid = computed(() => [0, 0.25, 0.5, 0.75, 1].map(f => ({ y: this.y(f * this.max()), label: Math.round(f * this.max()) })));
  protected readonly xTicks = computed(() => this.hours().map((h, i) => ({ h, x: this.x(i) })).filter((_, i) => i % 2 === 0));
  protected readonly pointsA = computed(() => this.a().map((v, i) => `${this.x(i)},${this.y(v)}`).join(' '));
  protected readonly pointsB = computed(() => this.b().map((v, i) => `${this.x(i)},${this.y(v)}`).join(' '));
  protected readonly markerX = computed(() => this.x(this.hourIndex()));
  protected readonly arrivalX = computed(() => {
    const h = this.arrivalHour();
    const i = h === null ? -1 : this.hours().indexOf(h);
    return i < 0 ? null : this.x(i);
  });
}

function niceMax(v: number): number {
  const p = Math.pow(10, Math.floor(Math.log10(v)));
  for (const m of [1, 2, 2.5, 5, 10]) if (m * p >= v) return m * p;
  return 10 * p;
}
