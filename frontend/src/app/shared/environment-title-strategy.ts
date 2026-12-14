import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { AppEnvironment } from '../app-info.model';
import { AppInfoService } from '../services/app-info.service';

const DEFAULT_TITLE = 'UNI-PRO – system produkcji';

const PREFIXES: Record<AppEnvironment, string> = {
  Staging: '[STAGING] ',
  Local: '[LOCAL] ',
  Production: '',
};

@Injectable({ providedIn: 'root' })
export class EnvironmentTitleStrategy extends TitleStrategy {
  private readonly appInfo = inject(AppInfoService);
  private readonly pageTitle = signal(DEFAULT_TITLE);
  private readonly prefix = computed(() => {
    const environment = this.appInfo.info()?.environment;
    return environment ? PREFIXES[environment] : '';
  });

  constructor() {
    super();
    const title = inject(Title);
    effect(() => title.setTitle(this.prefix() + this.pageTitle()));
  }

  override updateTitle(snapshot: RouterStateSnapshot): void {
    this.pageTitle.set(this.buildTitle(snapshot) ?? DEFAULT_TITLE);
  }
}
