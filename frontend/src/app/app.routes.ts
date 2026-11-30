import { Routes } from '@angular/router';
import { PlaceholderPage } from './pages/placeholder-page';
import { ProductionTablePage } from './pages/production-table/production-table';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'produkcja' },
  { path: 'produkcja', component: ProductionTablePage, title: 'Produkcja – UNI-PRO' },
  { path: 'cnc', component: PlaceholderPage, data: { title: 'Detale CNC' }, title: 'Detale CNC – UNI-PRO' },
  { path: 'slowniki', component: PlaceholderPage, data: { title: 'Słowniki' }, title: 'Słowniki – UNI-PRO' },
  { path: 'obecnosc', component: PlaceholderPage, data: { title: 'Obecność' }, title: 'Obecność – UNI-PRO' },
  { path: '**', redirectTo: 'produkcja' },
];
