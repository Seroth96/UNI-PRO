import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from '../app';

const allCss = (): string => Array.from(document.querySelectorAll('style')).map((style) => style.textContent ?? '').join('\n');

const printCss = (): string => {
  const css = allCss();
  return css.slice(css.indexOf('@media print'));
};

describe('style wydruku i nawigacji', () => {
  it('zeruje margines strony i wyłącza napisy w czterech rogach wydruku', () => {
    const page = allCss().match(/@page\s*\{[\s\S]*?\n\}/)?.[0] ?? '';

    expect(page).toMatch(/margin:\s*0/);
    for (const box of ['@top-left', '@top-right', '@bottom-left', '@bottom-right']) {
      expect(page).toMatch(new RegExp(`${box}\\s*\\{\\s*content:\\s*none`));
    }
  });

  it('przenosi dawny margines 7 mm na wypełnienie głównego kontenera, powtarzane na każdej stronie', async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne('/api/health').flush({ status: 'ok', database: true });

    const css = printCss();

    expect(css).toMatch(/main[^{]*\{[^}]*padding:\s*7mm/);
    expect(css).toMatch(/main[^{]*\{[^}]*box-decoration-break:\s*clone/);
  });

  it('drukuje tabele z wyższymi wierszami i czcionką 8–9 pt zamiast 6–6,5 pt', () => {
    const css = printCss();

    expect(css).toMatch(/\.data-table\s*\{[^}]*font-size:\s*8pt/);
    expect(css).toMatch(/\.data-table td\s*\{[^}]*height:\s*5\.6mm/);
    expect(css).toMatch(/\.data-table thead th\s*\{[^}]*font-size:\s*9pt/);
    expect(css).toMatch(/\.data-table td\.col-model\s*\{[^}]*font-size:\s*9pt;[^}]*font-weight:\s*700/);
  });

  it('wyrównuje czcionkę terminu i notatki silnika do tekstu głównego tabeli i pogrubia je', () => {
    const css = printCss();
    const rule = css.match(/\.data-table td\.col-company,\s*\.data-table td\.col-deadline,\s*\.motor-note\s*\{[^}]*\}/)?.[0] ?? '';

    expect(rule).toMatch(/font-size:\s*8\.5pt/);
    expect(rule).toMatch(/font-weight:\s*700/);
  });

  it('pogrubia zakładki górnego paska: 600 dla zwykłych i 700 dla aktywnej', async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne('/api/health').flush({ status: 'ok', database: true });

    const styles = allCss();

    expect(styles).toMatch(/nav\[[^\]]+\]\s+a\[[^\]]+\]\s*\{[^}]*font-weight:\s*600/);
    expect(styles).toMatch(/nav\[[^\]]+\]\s+a\.active\[[^\]]+\]\s*\{[^}]*font-weight:\s*700/);
  });
});
