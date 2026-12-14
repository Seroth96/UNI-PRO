import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { OrderDto } from '../../models/api.models';
import { currentMonth } from '../../shared/date-utils';
import { DICTIONARY, makeOrder, withStageStatus } from '../../testing/fixtures';
import { ProductionTablePage } from './production-table';

describe('ProductionTablePage', () => {
  let http: HttpTestingController;

  const isOrdersList = (request: { url: string }): boolean => request.url === '/api/orders';

  async function setup(orders: readonly OrderDto[] = [makeOrder()]): Promise<ComponentFixture<ProductionTablePage>> {
    await TestBed.configureTestingModule({
      imports: [ProductionTablePage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);

    const fixture = TestBed.createComponent(ProductionTablePage);
    fixture.detectChanges();
    http.expectOne('/api/dictionaries').flush(DICTIONARY);
    http.expectOne(isOrdersList).flush(orders);
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  const root = (fixture: ComponentFixture<ProductionTablePage>): HTMLElement => fixture.nativeElement as HTMLElement;

  const stageButton = (fixture: ComponentFixture<ProductionTablePage>, index: number): HTMLButtonElement =>
    root(fixture).querySelectorAll<HTMLButtonElement>('tbody app-status-cell button')[index];

  afterEach(() => http.verify());

  it('pobiera zamówienia bieżącego miesiąca', async () => {
    await TestBed.configureTestingModule({
      imports: [ProductionTablePage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    TestBed.createComponent(ProductionTablePage).detectChanges();

    http.expectOne('/api/dictionaries').flush(DICTIONARY);
    const request = http.expectOne(isOrdersList);

    expect(request.request.params.get('month')).toBe(currentMonth(new Date()));
    request.flush([]);
  });

  it('nie pozwala wybrać miesiąca późniejszego niż bieżący', async () => {
    const fixture = await setup([]);

    const [year, month] = currentMonth(new Date()).split('-').map(Number);
    const years = Array.from(root(fixture).querySelectorAll<HTMLOptionElement>('app-month-select select[aria-label="Rok"] option')).map((option) => Number(option.value));
    const months = Array.from(root(fixture).querySelectorAll<HTMLOptionElement>('app-month-select select[aria-label="Miesiąc"] option'));

    expect(Math.max(...years)).toBe(year);
    expect(months.filter((option) => !option.disabled)).toHaveLength(month);
  });

  it('prosi też o nieukończone zamówienia z poprzednich miesięcy', async () => {
    await TestBed.configureTestingModule({
      imports: [ProductionTablePage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    TestBed.createComponent(ProductionTablePage).detectChanges();

    http.expectOne('/api/dictionaries').flush(DICTIONARY);
    const request = http.expectOne(isOrdersList);

    expect(request.request.params.get('includeCarryOver')).toBe('true');
    request.flush([]);
  });

  it('oznacza zamówienia przeniesione z wcześniejszego miesiąca i nie oznacza zamówień z bieżącego', async () => {
    const fixture = await setup([
      makeOrder({ id: 1, productionMonth: '2000-01' }),
      makeOrder({ id: 2, productionMonth: currentMonth(new Date()) }),
    ]);

    const rows = Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.print-filler)'));
    const badge = rows[0].querySelector<HTMLElement>('.carried');

    expect(badge?.textContent).toContain('↪');
    expect(badge?.title).toBe('Przeniesione z miesiąca 2000-01');
    expect(rows[1].querySelector('.carried')).toBeNull();
  });

  it('pokazuje nagłówki etapów ze słownika z pełną nazwą w tooltipie', async () => {
    const fixture = await setup();

    const headers = Array.from(root(fixture).querySelectorAll<HTMLElement>('th.col-stage'));

    expect(headers.map((header) => header.textContent?.trim())).toEqual(['W', 'Pst', 'Sp', 'Mal/Śr', 'Wy', 'Sil', 'M', 'GOT']);
    expect(headers[3].title).toBe('Etap Mal/Śr');
  });

  it('pokazuje dane zamówienia z polskim formatem terminu i notatką przy silniku', async () => {
    const fixture = await setup([makeOrder({ deadline: '2026-12-15', motorNote: 'D', orderNumber: 7 })]);

    const row = root(fixture).querySelector('tbody tr:not(.print-filler)') as HTMLElement;

    expect(row.querySelector('.col-lp')?.textContent?.trim()).toBe('7');
    expect(row.querySelector('.col-model')?.textContent).toContain('WP-DEMO-100');
    expect(row.querySelector('.col-company')?.textContent?.trim()).toBe('KLIENT-A');
    expect(row.querySelector('.col-deadline')?.textContent?.trim()).toBe('15.12');
    expect(row.querySelector<HTMLElement>('.col-deadline')?.title).toBe('15.12.2026');
    expect(row.querySelectorAll('.col-stage app-status-cell')).toHaveLength(8);
    expect(row.querySelector('.motor-note')?.textContent?.trim()).toBe('D');
  });

  it('pokazuje znaczek materiału przy modelu tylko dla stali innej niż czarna', async () => {
    const fixture = await setup([
      makeOrder({ id: 1, materialId: 1, materialCode: 'CZ', materialName: 'Stal czarna' }),
      makeOrder({ id: 2, materialId: 2, materialCode: '304', materialName: 'Stal nierdzewna 304' }),
      makeOrder({ id: 3, materialId: 3, materialCode: '316', materialName: 'Stal kwasoodporna 316' }),
    ]);

    const rows = Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.print-filler)'));
    const badges = rows.map((row) => row.querySelector<HTMLElement>('.material'));

    expect(badges[0]).toBeNull();
    expect(badges[1]?.textContent?.trim()).toBe('304');
    expect(badges[1]?.title).toBe('Stal nierdzewna 304');
    expect(badges[2]?.textContent?.trim()).toBe('316');
    expect(badges[2]?.title).toBe('Stal kwasoodporna 316');
  });

  it('oznacza typ i materiał usunięte ze słownika, ale nadal je wyświetla', async () => {
    const fixture = await setup([
      makeOrder({ id: 1 }),
      makeOrder({ id: 2, fanTypeCode: 'STARY', fanTypeRemoved: true, materialId: 9, materialCode: 'X9', materialName: 'Stary materiał', materialRemoved: true }),
    ]);

    const rows = Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.print-filler)'));

    expect(rows[0].querySelector('.removed-mark')).toBeNull();
    expect(rows[1].querySelector('.fan-type')?.textContent?.trim()).toBe('STARY');
    expect(rows[1].querySelector('.material')?.textContent?.trim()).toBe('X9');
    expect(Array.from(rows[1].querySelectorAll('.removed-mark')).map((mark) => mark.textContent?.trim())).toEqual(['usunięty', 'usunięty']);
  });

  it('wyróżnia wiersze pilne i po terminie, ale nie zakończone', async () => {
    const finishedOverdue = withStageStatus(makeOrder({ id: 3, deadline: '2020-01-01' }), 'GOT', 'Done');
    const fixture = await setup([
      makeOrder({ id: 1, isUrgent: true }),
      makeOrder({ id: 2, deadline: '2020-01-01' }),
      finishedOverdue,
      makeOrder({ id: 4 }),
    ]);

    const rows = Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.print-filler)'));

    expect(rows.map((row) => row.classList.contains('urgent'))).toEqual([true, false, false, false]);
    expect(rows.map((row) => row.classList.contains('overdue'))).toEqual([false, true, false, false]);
    expect(rows.map((row) => row.classList.contains('late'))).toEqual([false, true, true, false]);
  });

  it('po kliknięciu zmienia status etapu od razu i zapisuje go przez PATCH', async () => {
    const fixture = await setup();

    stageButton(fixture, 0).click();
    fixture.detectChanges();

    expect(stageButton(fixture, 0).dataset['status']).toBe('InProgress');
    const request = http.expectOne('/api/orders/1/stages/1');
    expect(request.request.method).toBe('PATCH');
    expect(request.request.body).toEqual({ status: 'InProgress' });
    request.flush({ stageId: 1, code: 'W', name: 'Etap W', displayOrder: 1, status: 'InProgress' });
    fixture.detectChanges();

    expect(stageButton(fixture, 0).dataset['status']).toBe('InProgress');
    expect(root(fixture).querySelector('.error-banner')).toBeNull();
  });

  it('cofa zmianę i pokazuje komunikat, gdy zapis statusu się nie powiedzie', async () => {
    const fixture = await setup();

    stageButton(fixture, 2).click();
    fixture.detectChanges();
    http.expectOne('/api/orders/1/stages/3').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(stageButton(fixture, 2).dataset['status']).toBe('Todo');
    expect(root(fixture).querySelector('.error-banner')?.textContent).toContain('Nie udało się zapisać statusu etapu Sp');
  });

  it('ukrywa na ekranie gotowe zamówienia po zaznaczeniu filtra, bez ponownego pobierania listy', async () => {
    const fixture = await setup([withStageStatus(makeOrder({ id: 1 }), 'GOT', 'Done'), makeOrder({ id: 2 })]);
    const checkbox = root(fixture).querySelectorAll<HTMLInputElement>('.filters input[type="checkbox"]')[0];

    checkbox.checked = true;
    checkbox.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    const rows = Array.from(root(fixture).querySelectorAll('tbody tr:not(.print-filler)'));
    expect(rows.map((row) => row.classList.contains('filtered-out'))).toEqual([true, false]);
  });

  it('pokazuje komunikat na ekranie, gdy filtry ukrywają wszystkie wiersze, ale zostawia je do wydruku', async () => {
    const fixture = await setup([makeOrder({ id: 1, company: 'KLIENT-A' })]);
    const search = root(fixture).querySelector<HTMLInputElement>('.filters input[type="search"], .filters input[type="text"]')!;

    search.value = 'zzz';
    search.dispatchEvent(new Event('input'));
    await new Promise((resolve) => setTimeout(resolve, 350));
    fixture.detectChanges();

    const rows = Array.from(root(fixture).querySelectorAll('tbody tr:not(.print-filler)'));
    expect(rows[0].classList.contains('filtered-out')).toBe(true);
    expect(rows[1].classList.contains('no-print')).toBe(true);
    expect(rows[1].textContent).toContain('Brak zamówień dla wybranych filtrów');
  });

  it('filtr typu i wyszukiwarka działają po stronie klienta na pełnej liście miesiąca', async () => {
    const fixture = await setup([
      makeOrder({ id: 1, fanTypeCode: 'WP', company: 'KLIENT-A', modelOrService: 'WP-DEMO-100' }),
      makeOrder({ id: 2, fanTypeCode: 'WPM', company: 'KLIENT-E', modelOrService: 'WPM-DEMO-200', motorNote: 'GAL' }),
    ]);
    const hidden = (): boolean[] => Array.from(root(fixture).querySelectorAll('tbody tr:not(.print-filler)')).map((row) => row.classList.contains('filtered-out'));
    const typeSelect = root(fixture).querySelector('.filters select:not([aria-label])') as HTMLSelectElement;

    typeSelect.value = 'WPM';
    typeSelect.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect(hidden()).toEqual([true, false]);

    typeSelect.value = '';
    typeSelect.dispatchEvent(new Event('change'));
    const search = root(fixture).querySelector<HTMLInputElement>('.filters input[type="search"], .filters input[type="text"]')!;
    search.value = 'gal';
    search.dispatchEvent(new Event('input'));
    await new Promise((resolve) => setTimeout(resolve, 350));
    fixture.detectChanges();
    expect(hidden()).toEqual([true, false]);
  });

  it('usuwa zamówienie dopiero po potwierdzeniu', async () => {
    const fixture = await setup([makeOrder({ productionMonth: currentMonth(new Date()) })]);

    root(fixture).querySelector<HTMLButtonElement>('button.link.danger')?.click();
    fixture.detectChanges();
    expect(root(fixture).querySelector('[role="alertdialog"]')?.textContent).toContain('Usunąć zamówienie?');
    http.expectNone('/api/orders/1');

    root(fixture).querySelector<HTMLButtonElement>('.danger-button')?.click();
    const request = http.expectOne('/api/orders/1');
    expect(request.request.method).toBe('DELETE');
    request.flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();

    http.expectOne(isOrdersList).flush([]);
  });

  it('nie usuwa zamówienia po anulowaniu', async () => {
    const fixture = await setup([makeOrder({ productionMonth: currentMonth(new Date()) })]);

    root(fixture).querySelector<HTMLButtonElement>('button.link.danger')?.click();
    fixture.detectChanges();
    root(fixture).querySelector<HTMLButtonElement>('.dialog .secondary')?.click();
    fixture.detectChanges();

    expect(root(fixture).querySelector('[role="alertdialog"]')).toBeNull();
    http.expectNone('/api/orders/1');
  });

  it('otwiera formularz nowego zamówienia', async () => {
    const fixture = await setup();

    root(fixture).querySelector<HTMLButtonElement>('button.primary')?.click();
    fixture.detectChanges();

    expect(root(fixture).querySelector('app-order-form-modal h2')?.textContent).toContain('Nowe zamówienie');
  });

  it('ustawia tytuł wydruku z nazwą miesiąca', async () => {
    const fixture = await setup();

    expect(root(fixture).querySelector('.print-title')?.textContent).toContain('Zbiorcza tabela produkcji –');
  });


  it('przykleja kolumny LP, model, firma, # i termin po lewej bez nachodzenia', async () => {
    const fixture = await setup();

    const lefts = ['col-lp', 'col-model', 'col-company', 'col-qty', 'col-deadline'].map((name) => {
      const style = getComputedStyle(root(fixture).querySelector<HTMLElement>('th.' + name) as HTMLElement);
      return { position: style.position, left: parseFloat(style.left), width: parseFloat(style.minWidth) };
    });

    expect(lefts.map((item) => item.position)).toEqual(Array(5).fill('sticky'));
    for (let i = 1; i < lefts.length; i++) {
      expect(lefts[i].left).toBeCloseTo(lefts[i - 1].left + lefts[i - 1].width);
    }
  });

  it('pokazuje stałą legendę z etapami ze słownika', async () => {
    const fixture = await setup();

    expect(root(fixture).querySelector('app-production-legend .legend')).not.toBeNull();
    expect(root(fixture).querySelectorAll('app-production-legend .stages li')).toHaveLength(8);
  });
});
