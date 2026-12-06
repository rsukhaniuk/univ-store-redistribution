import { Routes } from '@angular/router';
import { ComparePage } from './features/compare/compare-page';
import { DataPage } from './features/data/data-page';
import { DayPage } from './features/day/day-page';
import { PlanPage } from './features/plan/plan-page';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'data' },
  { path: 'day', component: DayPage, title: 'Відтворення дня' },
  { path: 'plan', component: PlanPage, title: 'План перевезень' },
  { path: 'compare', component: ComparePage, title: 'Порівняння підходів' },
  { path: 'data', component: DataPage, title: 'Дані мережі' },
  { path: '**', redirectTo: 'data' },
];
