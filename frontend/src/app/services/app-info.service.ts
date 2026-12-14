import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { AppInfo } from '../app-info.model';

@Injectable({ providedIn: 'root' })
export class AppInfoService {
  private readonly current = signal<AppInfo | null>(null);

  readonly info = this.current.asReadonly();
  readonly isStaging = computed(() => this.current()?.environment === 'Staging');
  readonly versionLine = computed(() => {
    const info = this.current();
    if (info === null) {
      return null;
    }
    const build = `${info.version} · ${info.commitSha}`;
    return info.environment === 'Production' ? build : `${info.environment.toUpperCase()} · ${build}`;
  });

  constructor() {
    inject(HttpClient)
      .get<AppInfo>('/api/app-info')
      .subscribe({
        next: (info) => this.current.set(info),
        error: () => this.current.set(null),
      });
  }
}
