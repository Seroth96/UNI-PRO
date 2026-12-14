import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { Router, Routes, TitleStrategy, provideRouter } from '@angular/router';
import { AppEnvironment } from '../app-info.model';
import { routes } from '../app.routes';
import { EnvironmentTitleStrategy } from './environment-title-strategy';

@Component({ template: '' })
class EmptyPage {}

const titledRoutes: Routes = routes.flatMap((route) =>
  route.path && route.title ? [{ path: route.path, title: route.title, component: EmptyPage }] : [],
);

describe('EnvironmentTitleStrategy', () => {
  let http: HttpTestingController;

  async function open(path: string): Promise<string> {
    await TestBed.inject(Router).navigateByUrl(path);
    TestBed.tick();
    return TestBed.inject(Title).getTitle();
  }

  function answer(environment: AppEnvironment): string {
    http.expectOne('/api/app-info').flush({ environment, version: 'edge', commitSha: 'a1b2c3d' });
    TestBed.tick();
    return TestBed.inject(Title).getTitle();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter(titledRoutes),
        { provide: TitleStrategy, useExisting: EnvironmentTitleStrategy },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('dodaje prefiks do otwartej trasy po odebraniu danych i utrzymuje go na każdej następnej', async () => {
    expect(await open('/produkcja')).toBe('Produkcja – UNI-PRO');
    expect(answer('Staging')).toBe('[STAGING] Produkcja – UNI-PRO');

    expect(await open('/cnc')).toBe('[STAGING] Detale CNC – UNI-PRO');
    expect(await open('/slowniki')).toBe('[STAGING] Słowniki – UNI-PRO');
    expect(await open('/obecnosc')).toBe('[STAGING] Obecność – UNI-PRO');
    expect(await open('/produkcja')).toBe('[STAGING] Produkcja – UNI-PRO');
  });

  it('lokalnie dodaje prefiks [LOCAL]', async () => {
    await open('/cnc');

    expect(answer('Local')).toBe('[LOCAL] Detale CNC – UNI-PRO');
  });

  it('na produkcji zostawia tytuł bez prefiksu', async () => {
    await open('/cnc');

    expect(answer('Production')).toBe('Detale CNC – UNI-PRO');
  });
});
