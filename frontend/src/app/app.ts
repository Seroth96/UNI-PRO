import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AppInfoService } from './services/app-info.service';
import { HealthService } from './services/health.service';

interface NavItem {
  readonly path: string;
  readonly label: string;
}

@Component({
  selector: 'app-root',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  protected readonly appInfo = inject(AppInfoService);
  protected readonly healthService = inject(HealthService);

  protected readonly navItems: readonly NavItem[] = [
    { path: '/produkcja', label: 'Produkcja' },
    { path: '/cnc', label: 'Detale CNC' },
    { path: '/slowniki', label: 'Słowniki' },
    { path: '/obecnosc', label: 'Obecność' },
  ];
}
