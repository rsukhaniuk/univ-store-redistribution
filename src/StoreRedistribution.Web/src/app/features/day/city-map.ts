import { AfterViewInit, Component, ElementRef, OnDestroy, effect, input, output, viewChild } from '@angular/core';
import * as L from 'leaflet';
import { StoreHours, StorePoint, Trip } from '../../core/models';

/**
 * Real city map (OpenStreetMap tiles). Store colour = share of products out of stock at the selected hour;
 * stores touched by the plan have a dark outline; trips are drawn as arrows (dashed while the goods are on the way).
 */
@Component({
  selector: 'app-city-map',
  template: `<div #host class="host" role="region" aria-label="Карта магазинів"></div>`,
  styles: `
    :host { display: block; }
    .host { height: 520px; border-radius: 8px; overflow: hidden; }
    @media (max-width: 600px) { .host { height: 380px; } }
  `,
})
export class CityMap implements AfterViewInit, OnDestroy {
  readonly stores = input.required<StorePoint[]>();
  readonly hours = input.required<StoreHours[]>();
  readonly hourIndex = input.required<number>();
  readonly hour = input.required<number>();
  readonly showPlan = input(true);
  readonly trips = input<Trip[]>([]);
  readonly arrivalHour = input(10);
  readonly selected = input(0);
  readonly storeClick = output<number>();

  private readonly host = viewChild.required<ElementRef<HTMLDivElement>>('host');
  private map?: L.Map;
  private readonly storeLayer = L.layerGroup();
  private readonly tripLayer = L.layerGroup();
  private fittedFor = '';
  private lastSelected = 0;

  constructor() {
    effect(() => this.draw());
  }

  ngAfterViewInit() {
    this.map = L.map(this.host().nativeElement, { zoomControl: true, preferCanvas: false });
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 18,
      attribution: '&copy; учасники OpenStreetMap',
    }).addTo(this.map);
    this.tripLayer.addTo(this.map);
    this.storeLayer.addTo(this.map);
    this.draw();
  }

  ngOnDestroy() { this.map?.remove(); }

  private draw() {
    const stores = this.stores(), hours = this.hours(), i = this.hourIndex(), plan = this.showPlan();
    const trips = plan ? this.trips() : [];
    const hour = this.hour(), arrival = this.arrivalHour(), selected = this.selected();
    if (!this.map || !stores.length) return;

    const byId = new Map(stores.map(s => [s.id, s]));
    const key = stores.map(s => s.id).join(',');
    if (this.fittedFor !== key) {
      this.map.fitBounds(L.latLngBounds(stores.map(s => [s.lat, s.lon] as L.LatLngTuple)), { padding: [20, 20] });
      this.fittedFor = key;
    }
    if (selected && selected !== this.lastSelected && byId.has(selected)) {
      const s = byId.get(selected)!;
      this.map.panTo([s.lat, s.lon]);
    }
    this.lastSelected = selected;

    const involved = new Set<number>();
    for (const t of this.trips()) { involved.add(t.from); involved.add(t.to); }

    this.tripLayer.clearLayers();
    const maxQ = Math.max(1, ...trips.map(t => t.quantity));
    for (const t of trips) {
      const a = byId.get(t.from)!, b = byId.get(t.to)!;
      const arrived = hour >= arrival;
      const highlight = selected === t.from || selected === t.to;
      L.polyline([[a.lat, a.lon], [b.lat, b.lon]], {
        color: highlight ? '#1f3a2e' : '#2e7d5b', weight: 2 + 4 * (t.quantity / maxQ),
        opacity: arrived ? 0.9 : 0.6, dashArray: arrived ? undefined : '6 6',
      }).bindTooltip(`Магазин ${t.from} → Магазин ${t.to}<br>${t.transfers.length} товарів, ${t.quantity.toFixed(1)} од.<br>${t.km.toFixed(1)} км`)
        .addTo(this.tripLayer);
      // arrow head at 70 % of the way, rotated along the line (good enough at city scale)
      const f = 0.7, lat = a.lat + (b.lat - a.lat) * f, lon = a.lon + (b.lon - a.lon) * f;
      const angle = Math.atan2(-(b.lat - a.lat), (b.lon - a.lon) * Math.cos((a.lat * Math.PI) / 180)) * 180 / Math.PI;
      L.marker([lat, lon], {
        interactive: false,
        icon: L.divIcon({
          className: '', iconSize: [18, 18], iconAnchor: [9, 9],
          html: `<div style="transform: rotate(${angle}deg); color: ${highlight ? '#1f3a2e' : '#2e7d5b'}; font-size: 18px; line-height: 18px;">➤</div>`,
        }),
      }).addTo(this.tripLayer);
    }

    this.storeLayer.clearLayers();
    for (const h of hours) {
      const s = byId.get(h.id);
      if (!s) continue;
      const out = (plan ? h.outOfStockPlan : h.outOfStockBase)[i];
      const share = h.products ? out / h.products : 0;
      const isInvolved = plan && involved.has(h.id);
      const isSelected = selected === h.id;
      L.circleMarker([s.lat, s.lon], {
        radius: isSelected ? 11 : isInvolved ? 9 : 6,
        fillColor: color(share), fillOpacity: isInvolved || !plan ? 0.95 : 0.7,
        color: isSelected ? '#000' : isInvolved ? '#1f3a2e' : '#ffffff', weight: isSelected ? 3 : isInvolved ? 2.5 : 1,
      }).bindTooltip(`Магазин ${h.id}<br>о ${hour}:00 немає ${out} з ${h.products} товарів`)
        .on('click', () => this.storeClick.emit(h.id))
        .addTo(this.storeLayer);
    }
  }
}

/** Green (all in stock) → amber → red (half or more of the products missing). */
export function color(share: number): string {
  const t = Math.min(1, share / 0.5);
  const stops = [[46, 125, 91], [233, 162, 59], [217, 79, 61]];
  const [a, b, u] = t < 0.5 ? [stops[0], stops[1], t / 0.5] : [stops[1], stops[2], (t - 0.5) / 0.5];
  const c = a.map((v, k) => Math.round(v + (b[k] - v) * u));
  return `rgb(${c[0]},${c[1]},${c[2]})`;
}
