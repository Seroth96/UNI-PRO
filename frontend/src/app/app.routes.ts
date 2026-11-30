import { Routes } from '@angular/router';
import { CncTablePage } from './pages/cnc-table/cnc-table';
import { DictionariesAdminPage } from './pages/dictionaries-admin/dictionaries-admin';
import { PlaceholderPage } from './pages/placeholder-page';
import { ProductionTablePage } from './pages/production-table/production-table';

const SITE_NAME = 'UNI-PRO';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'produkcja' },
  { path: 'produkcja', component: ProductionTablePage, title: `Produkcja – ${SITE_NAME}` },
  { path: 'cnc', component: CncTablePage, title: `Detale CNC – ${SITE_NAME}` },
  { path: 'slowniki', component: DictionariesAdminPage, title: `Słowniki – ${SITE_NAME}` },
  { path: 'obecnosc', component: PlaceholderPage, data: { title: 'Obecność' }, title: `Obecność – ${SITE_NAME}` },
  { path: '**', redirectTo: 'produkcja' },
];
