import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from '../app';
import { CncTablePage } from '../pages/cnc-table/cnc-table';
import { ProductionTablePage } from '../pages/production-table/production-table';
import { CNC_DICTIONARY, makeCncOrder } from '../testing/fixtures';
import { printPageRule } from './print-page';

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

  it('buduje regułę @page dla orientacji pionowej z zerowym marginesem', () => {
    const rule = printPageRule('portrait');

    expect(rule).toContain('size: A4 portrait');
    expect(rule).toContain('margin: 0');
    expect(rule).toContain('@bottom-right { content: none; }');
  });

  it('drukuje Produkcję w pionie tylko wtedy, gdy strona jest otwarta, a Detale CNC zostają poziomo', async () => {
    await TestBed.configureTestingModule({
      imports: [ProductionTablePage, CncTablePage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    const portrait = (): boolean => allCss().includes('size: A4 portrait');

    const cnc = TestBed.createComponent(CncTablePage);
    expect(portrait()).toBe(false);
    expect(allCss()).toMatch(/size:\s*A4 landscape/);
    cnc.destroy();

    const production = TestBed.createComponent(ProductionTablePage);
    expect(portrait()).toBe(true);
    production.destroy();
    expect(portrait()).toBe(false);
    TestBed.inject(HttpTestingController).match(() => true);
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

  it('nie zostawia kolorowego tła za ikoną statusu na wydruku', async () => {
    await TestBed.configureTestingModule({
      imports: [CncTablePage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    TestBed.createComponent(CncTablePage).detectChanges();
    TestBed.inject(HttpTestingController).expectOne('/api/dictionaries').flush(CNC_DICTIONARY);
    TestBed.inject(HttpTestingController).expectOne((request) => request.url === '/api/orders').flush([makeCncOrder('WP')]);
    await new Promise((resolve) => setTimeout(resolve));

    expect(printCss()).toMatch(/\.cell\[[^\]]+\]\s+app-status-icon\[[^\]]+\]\s*\{\s*background:\s*none/);
  });

  it('drukuje wiersze nagłówka obu tabel na szarym tle, także bez grafik tła', () => {
    TestBed.configureTestingModule({
      imports: [CncTablePage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    TestBed.createComponent(CncTablePage);
    TestBed.inject(HttpTestingController).match(() => true);

    const rule = printCss().match(/\.data-table thead th\s*\{[^}]*#d9d9d9[^}]*\}/)?.[0] ?? '';

    expect(rule).toMatch(/background:\s*#d9d9d9 !important/);
    expect(rule).toMatch(/font-weight:\s*700/);
    expect(rule).toMatch(/print-color-adjust:\s*exact/);
  });

  it('nie barwi teł wierszy na wydruku żadnej tabeli, a na ekranie zostawia zielone i różowe podświetlenie', async () => {
    await TestBed.configureTestingModule({
      imports: [ProductionTablePage, CncTablePage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    TestBed.createComponent(ProductionTablePage);
    TestBed.createComponent(CncTablePage);
    TestBed.inject(HttpTestingController).match(() => true);

    const rules = Array.from(document.styleSheets).flatMap((sheet) => Array.from(sheet.cssRules));
    const media = (name: string): CSSStyleRule[] =>
      rules
        .filter((rule): rule is CSSMediaRule => rule instanceof CSSMediaRule && rule.media.mediaText === name)
        .flatMap((rule) => Array.from(rule.cssRules))
        .filter((rule): rule is CSSStyleRule => rule instanceof CSSStyleRule);
    const tinted = (rule: CSSStyleRule): boolean => /--status-done-bg|--alert-bg/.test(rule.cssText);

    expect(media('print').filter((rule) => /tr\.(ready|urgent|overdue)/.test(rule.selectorText) && tinted(rule))).toEqual([]);
    expect(media('print').find((rule) => /^\.data-table th, \.data-table td$/.test(rule.selectorText))?.cssText).toMatch(
      /background: (#fff|rgb\(255, 255, 255\)) !important/,
    );
    expect(media('screen').some((rule) => rule.selectorText === '.data-table tr.ready td' && tinted(rule))).toBe(true);
    expect(allCss()).toMatch(/\.data-table tr\.urgent td[^{]*\{[^}]*--alert-bg/);
  });
});
