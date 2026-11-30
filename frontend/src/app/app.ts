import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { HealthResponse } from './health.model';

type HealthState = 'loading' | 'ok' | 'error';

@Component({
  selector: 'app-root',
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App {
  private readonly http = inject(HttpClient);

  protected readonly state = signal<HealthState>('loading');
  protected readonly health = signal<HealthResponse | null>(null);
  protected readonly label = computed(() => {
    switch (this.state()) {
      case 'loading':
        return 'Sprawdzam połączenie z API...';
      case 'ok':
        return `API działa, baza danych: ${this.health()?.database ? 'dostępna' : 'niedostępna'}`;
      case 'error':
        return 'Brak połączenia z API';
    }
  });

  constructor() {
    this.http.get<HealthResponse>('/api/health').subscribe({
      next: (response) => {
        this.health.set(response);
        this.state.set('ok');
      },
      error: () => this.state.set('error'),
    });
  }
}
