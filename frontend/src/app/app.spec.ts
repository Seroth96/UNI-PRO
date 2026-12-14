import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';
import { AppEnvironment } from './app-info.model';
import { routes } from './app.routes';

describe('App', () => {
  let http: HttpTestingController;
  let appInfoRequest: TestRequest;

  async function setup(): Promise<ComponentFixture<App>> {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    appInfoRequest = http.expectOne('/api/app-info');
    return fixture;
  }

  function answerAppInfo(fixture: ComponentFixture<App>, environment: AppEnvironment, version = 'edge', commitSha = 'a1b2c3d'): void {
    appInfoRequest.flush({ environment, version, commitSha });
    fixture.detectChanges();
  }

  const root = (fixture: ComponentFixture<App>): HTMLElement => fixture.nativeElement as HTMLElement;
  const indicator = (fixture: ComponentFixture<App>): HTMLElement => root(fixture).querySelector('.health') as HTMLElement;

  afterEach(() => http.verify());

  it('pokazuje logo UNI-PRO i polskie zakładki nawigacji', async () => {
    const fixture = await setup();
    http.expectOne('/api/health').flush({ status: 'ok', database: true });
    answerAppInfo(fixture, 'Production');
    fixture.detectChanges();

    const logo = root(fixture).querySelector('img.logo') as HTMLImageElement;
    expect(logo.getAttribute('src')).toBe('logo.png');
    expect(logo.alt).toBe('UNI-PRO');
    const tabs = Array.from(root(fixture).querySelectorAll('nav a'));
    expect(tabs.map((tab) => tab.textContent?.trim())).toEqual(['Produkcja', 'Detale CNC', 'Słowniki', 'Obecność']);
    expect(tabs.map((tab) => tab.getAttribute('href'))).toEqual(['/produkcja', '/cnc', '/slowniki', '/obecnosc']);
  });

  it('pokazuje zieloną kropkę, gdy API i baza działają', async () => {
    const fixture = await setup();
    http.expectOne('/api/health').flush({ status: 'ok', database: true });
    answerAppInfo(fixture, 'Production');
    fixture.detectChanges();

    expect(indicator(fixture).classList.contains('ok')).toBe(true);
    expect(indicator(fixture).title).toBe('API działa, baza danych dostępna');
  });

  it('ostrzega, gdy baza danych jest niedostępna', async () => {
    const fixture = await setup();
    http.expectOne('/api/health').flush({ status: 'ok', database: false });
    answerAppInfo(fixture, 'Production');
    fixture.detectChanges();

    expect(indicator(fixture).classList.contains('database-down')).toBe(true);
    expect(indicator(fixture).title).toBe('API działa, baza danych niedostępna');
  });

  const banner = (fixture: ComponentFixture<App>): HTMLElement | null => root(fixture).querySelector('.staging-banner');
  const footer = (fixture: ComponentFixture<App>): HTMLElement | null => root(fixture).querySelector('footer');
  const answerHealth = (): void => http.expectOne('/api/health').flush({ status: 'ok', database: true });

  it('na Stagingu pokazuje baner nad paskiem, akcent na pasku i stopkę ze środowiskiem', async () => {
    const fixture = await setup();
    answerHealth();
    answerAppInfo(fixture, 'Staging');

    expect(banner(fixture)?.textContent?.trim()).toBe('STAGING – środowisko testowe');
    expect(banner(fixture)?.nextElementSibling?.matches('header.topbar.staging')).toBe(true);
    expect(footer(fixture)?.textContent?.trim()).toBe('STAGING · edge · a1b2c3d');
  });

  it('na produkcji ma tylko stopkę z wersją i commitem, bez banera', async () => {
    const fixture = await setup();
    answerHealth();
    answerAppInfo(fixture, 'Production', 'v1.0.0');

    expect(banner(fixture)).toBeNull();
    expect(root(fixture).querySelector('.topbar')?.classList.contains('staging')).toBe(false);
    expect(footer(fixture)?.textContent?.trim()).toBe('v1.0.0 · a1b2c3d');
  });

  it('lokalnie nie pokazuje banera, a stopka zaczyna się od LOCAL', async () => {
    const fixture = await setup();
    answerHealth();
    answerAppInfo(fixture, 'Local', 'dev', 'local');

    expect(banner(fixture)).toBeNull();
    expect(footer(fixture)?.textContent?.trim()).toBe('LOCAL · dev · local');
  });

  it('działa bez banera i stopki, gdy /api/app-info zwraca błąd', async () => {
    const fixture = await setup();
    answerHealth();
    appInfoRequest.flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(banner(fixture)).toBeNull();
    expect(footer(fixture)).toBeNull();
    expect(root(fixture).querySelectorAll('nav a').length).toBe(4);
    expect(indicator(fixture).classList.contains('ok')).toBe(true);
  });

  it('pokazuje czerwoną kropkę, gdy API nie odpowiada', async () => {
    const fixture = await setup();
    http.expectOne('/api/health').flush(null, { status: 500, statusText: 'Server Error' });
    answerAppInfo(fixture, 'Production');
    fixture.detectChanges();

    expect(indicator(fixture).classList.contains('error')).toBe(true);
    expect(indicator(fixture).title).toBe('Brak połączenia z API');
  });
});

describe('routes', () => {
  it('przekierowuje domyślną ścieżkę na produkcję i definiuje zakładki', () => {
    expect(routes[0]).toMatchObject({ path: '', redirectTo: 'produkcja' });
    expect(routes.map((route) => route.path)).toEqual(['', 'produkcja', 'cnc', 'slowniki', 'obecnosc', '**']);
  });

  it('nadaje kartom polskie tytuły w stylu UNI-PRO', () => {
    const titles = routes.flatMap((route) => (typeof route.title === 'string' ? [route.title] : []));

    expect(titles).toEqual(['Produkcja – UNI-PRO', 'Detale CNC – UNI-PRO', 'Słowniki – UNI-PRO', 'Obecność – UNI-PRO']);
  });
});
