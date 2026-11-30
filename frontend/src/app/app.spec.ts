import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';
import { routes } from './app.routes';

describe('App', () => {
  let http: HttpTestingController;

  async function setup(): Promise<ComponentFixture<App>> {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    return fixture;
  }

  const root = (fixture: ComponentFixture<App>): HTMLElement => fixture.nativeElement as HTMLElement;
  const indicator = (fixture: ComponentFixture<App>): HTMLElement => root(fixture).querySelector('.health') as HTMLElement;

  afterEach(() => http.verify());

  it('pokazuje logo UNI-PRO i polskie zakładki nawigacji', async () => {
    const fixture = await setup();
    http.expectOne('/api/health').flush({ status: 'ok', database: true });
    fixture.detectChanges();

    const logo = root(fixture).querySelector('img.logo') as HTMLImageElement;
    expect(logo.getAttribute('src')).toBe('logo.png');
    expect(logo.alt).toBe('UNI-PRO Radom Poland');
    const tabs = Array.from(root(fixture).querySelectorAll('nav a'));
    expect(tabs.map((tab) => tab.textContent?.trim())).toEqual(['Produkcja', 'Detale CNC', 'Słowniki', 'Obecność']);
    expect(tabs.map((tab) => tab.getAttribute('href'))).toEqual(['/produkcja', '/cnc', '/slowniki', '/obecnosc']);
  });

  it('pokazuje zieloną kropkę, gdy API i baza działają', async () => {
    const fixture = await setup();
    http.expectOne('/api/health').flush({ status: 'ok', database: true });
    fixture.detectChanges();

    expect(indicator(fixture).classList.contains('ok')).toBe(true);
    expect(indicator(fixture).title).toBe('API działa, baza danych dostępna');
  });

  it('ostrzega, gdy baza danych jest niedostępna', async () => {
    const fixture = await setup();
    http.expectOne('/api/health').flush({ status: 'ok', database: false });
    fixture.detectChanges();

    expect(indicator(fixture).classList.contains('database-down')).toBe(true);
    expect(indicator(fixture).title).toBe('API działa, baza danych niedostępna');
  });

  it('pokazuje czerwoną kropkę, gdy API nie odpowiada', async () => {
    const fixture = await setup();
    http.expectOne('/api/health').flush(null, { status: 500, statusText: 'Server Error' });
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

  it('nadaje kartom polskie tytuły w stylu UNI-PRO Radom', () => {
    const titles = routes.flatMap((route) => (typeof route.title === 'string' ? [route.title] : []));

    expect(titles).toEqual([
      'Produkcja – UNI-PRO Radom',
      'Detale CNC – UNI-PRO Radom',
      'Słowniki – UNI-PRO Radom',
      'Obecność – UNI-PRO Radom',
    ]);
  });
});
