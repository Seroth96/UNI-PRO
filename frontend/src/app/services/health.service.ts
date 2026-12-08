import { DOCUMENT } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { HealthResponse } from '../health.model';

export type HealthState = 'loading' | 'ok' | 'database-down' | 'error';

@Injectable({ providedIn: 'root' })
export class HealthService {
  private readonly http = inject(HttpClient);

  readonly health = signal<HealthResponse | null>(null);
  private readonly failed = signal(false);

  readonly state = computed<HealthState>(() => {
    if (this.failed()) {
      return 'error';
    }
    const health = this.health();
    if (health === null) {
      return 'loading';
    }
    return health.database ? 'ok' : 'database-down';
  });

  readonly label = computed(() => {
    switch (this.state()) {
      case 'loading':
        return 'Sprawdzam połączenie z API...';
      case 'ok':
        return 'API działa, baza danych dostępna';
      case 'database-down':
        return 'API działa, baza danych niedostępna';
      case 'error':
        return 'Brak połączenia z API';
    }
  });

  constructor() {
    const document = inject(DOCUMENT);
    const checkWhenVisible = () => {
      if (document.visibilityState === 'visible') {
        this.check();
      }
    };

    this.check();
    document.addEventListener('visibilitychange', checkWhenVisible);
    inject(DestroyRef).onDestroy(() => document.removeEventListener('visibilitychange', checkWhenVisible));
  }

  check(): void {
    this.http.get<HealthResponse>('/api/health').subscribe({
      next: (response) => {
        this.health.set(response);
        this.failed.set(false);
      },
      error: () => this.failed.set(true),
    });
  }
}
