import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DictionaryDto, OrderDto } from '../../models/api.models';
import { CNC_DICTIONARY, makeCncOrder, makeUnits } from '../../testing/fixtures';
import { CncTablePage } from './cnc-table';

describe('CncTablePage', () => {
  let http: HttpTestingController;

  const isOrdersList = (request: { url: string }): boolean => request.url === '/api/orders';

  const defaultOrders = (): OrderDto[] => [
    makeCncOrder('WP', { id: 1, orderNumber: 1 }),
    makeCncOrder('WPM', { id: 2, orderNumber: 2 }),
    makeCncOrder('WT', { id: 3, orderNumber: 3 }),
  ];

  async function setup(
    orders: readonly OrderDto[] = defaultOrders(),
    dictionary: DictionaryDto = CNC_DICTIONARY,
  ): Promise<ComponentFixture<CncTablePage>> {
    await TestBed.configureTestingModule({
      imports: [CncTablePage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);

    const fixture = TestBed.createComponent(CncTablePage);
    fixture.detectChanges();
    http.expectOne('/api/dictionaries').flush(dictionary);
    http.expectOne(isOrdersList).flush(orders);
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  async function chooseFanType(fixture: ComponentFixture<CncTablePage>, code: string): Promise<void> {
    const select = root(fixture).querySelector('.filters select:not([aria-label])') as HTMLSelectElement;
    select.value = code;
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    await fixture.whenStable();
  }

  const root = (fixture: ComponentFixture<CncTablePage>): HTMLElement => fixture.nativeElement as HTMLElement;

  const headers = (fixture: ComponentFixture<CncTablePage>): string[] =>
    Array.from(root(fixture).querySelectorAll('th.col-part:not(.filtered-out)')).map((header) => header.textContent?.trim() ?? '');

  const allHeaders = (fixture: ComponentFixture<CncTablePage>): string[] =>
    Array.from(root(fixture).querySelectorAll('th.col-part')).map((header) => header.textContent?.trim() ?? '');

  const rowButtons = (fixture: ComponentFixture<CncTablePage>, rowIndex: number): HTMLButtonElement[] =>
    Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.print-filler)')[rowIndex].querySelectorAll<HTMLButtonElement>('app-status-cell button'));

  const statuses = (fixture: ComponentFixture<CncTablePage>, rowIndex: number): (string | undefined)[] =>
    rowButtons(fixture, rowIndex).map((button) => button.dataset['status']);

  afterEach(() => http.verify());

  it('w widoku „Wszystkie” pokazuje osobną kolumnę dla każdej części, bez slashy', async () => {
    const fixture = await setup();

    expect(headers(fixture)).toEqual(['Ł', 'TW', 'TN', 'Kszt', 'S', 'BN', 'TW2', 'PNK']);
    expect(headers(fixture).some((label) => label.includes('/'))).toBe(false);
    expect(root(fixture).querySelectorAll<HTMLElement>('th.col-part')[4].title).toBe('S – Spirala');
  });

  it('pokazuje kolumny bazowe: LP, model, firma, ilość i termin jako dzień i miesiąc', async () => {
    const fixture = await setup([makeCncOrder('WP', { orderNumber: 5, deadline: '2026-12-15', company: 'KLIENT-A', quantity: 3 })]);

    const row = root(fixture).querySelector('tbody tr:not(.print-filler)') as HTMLElement;

    expect(row.querySelector('.col-lp')?.textContent?.trim()).toBe('5');
    expect(row.querySelector('.col-model')?.textContent).toContain('WP-DEMO-100');
    expect(row.querySelector('.col-company')?.textContent?.trim()).toBe('KLIENT-A');
    expect(row.querySelector('.col-qty')?.textContent?.trim()).toBe('3');
    expect(row.querySelector('.col-deadline')?.textContent?.trim()).toBe('15.12');
    expect(row.querySelector<HTMLElement>('.col-deadline')?.title).toBe('15.12.2026');
  });

  it('nie ma osobnej kolumny z typem wentylatora, bo wynika z nazwy', async () => {
    const fixture = await setup();

    const baseHeaders = Array.from(root(fixture).querySelectorAll('thead th:not(.col-part):not(.zone)')).map((header) => header.textContent?.trim());

    expect(baseHeaders).toEqual(['LP', 'Model / Usługa', 'Firma', '#', 'Termin']);
    expect(root(fixture).querySelector('.col-type')).toBeNull();
  });

  it('nazywa pośredni status części „Przygotowane do wycięcia”', async () => {
    const order = makeCncOrder('WP', { id: 1 });
    const prepared = { ...order, cuttingParts: order.cuttingParts.map((part) => (part.code === 'Ł' ? { ...part, status: 'InProgress' as const } : part)) };
    const fixture = await setup([prepared]);

    expect(rowButtons(fixture, 0)[0].title).toBe('Ł – Łopatki: Przygotowane do wycięcia');
    expect(rowButtons(fixture, 0)[0].getAttribute('aria-label')).toBe('Zamówienie 1, detal Ł: Przygotowane do wycięcia');
  });

  it('prosi też o nieukończone zamówienia z poprzednich miesięcy i oznacza przeniesione', async () => {
    await TestBed.configureTestingModule({
      imports: [CncTablePage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(CncTablePage);
    fixture.detectChanges();
    http.expectOne('/api/dictionaries').flush(CNC_DICTIONARY);
    const request = http.expectOne(isOrdersList);

    expect(request.request.params.get('includeCarryOver')).toBe('true');
    request.flush([makeCncOrder('WP', { id: 1, productionMonth: '2000-01' }), makeCncOrder('WP', { id: 2 })]);
    await fixture.whenStable();
    fixture.detectChanges();

    const rows = Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.print-filler)'));
    expect(rows[0].querySelector<HTMLElement>('.carried')?.title).toBe('Przeniesione z miesiąca 2000-01');
  });

  it('nie ma wydruku legendy, bo na długiej liście robiłaby bałagan', async () => {
    const fixture = await setup();

    const rules = Array.from(document.styleSheets).flatMap((sheet) => Array.from(sheet.cssRules));
    const hidesLegend = rules.some((rule) => rule.cssText.includes('print') && rule.cssText.includes('.legend') && rule.cssText.includes('display: none'));

    expect(root(fixture).querySelector('app-cnc-legend')).not.toBeNull();
    expect(hidesLegend).toBe(true);
  });

  it('dla każdego wiersza pokazuje status każdej części, a części niedotyczące typu jako „Nie dotyczy”', async () => {
    const fixture = await setup();

    expect(statuses(fixture, 0)).toEqual(['Todo', 'Todo', 'Todo', 'Todo', 'Todo', 'Todo', 'NotApplicable', 'NotApplicable']);
    expect(statuses(fixture, 1)).toEqual(['Todo', 'Todo', 'Todo', 'Todo', 'NotApplicable', 'NotApplicable', 'Todo', 'Todo']);
    expect(statuses(fixture, 2).every((status) => status === 'NotApplicable')).toBe(true);
  });

  it('w tooltipie komórki podaje nazwę części i status', async () => {
    const fixture = await setup();

    expect(rowButtons(fixture, 0)[4].title).toBe('S – Spirala: Do zrobienia');
    expect(rowButtons(fixture, 1)[6].title).toBe('TW2 – Tarcza wlotowa druga WPM: Do zrobienia');
    expect(rowButtons(fixture, 2)[0].title).toBe('Ł – Łopatki: Nie dotyczy');
  });

  it('po wybraniu typu WP pokazuje na ekranie tylko części przypisane do WP, bez nowego zapytania', async () => {
    const fixture = await setup();

    await chooseFanType(fixture, 'WP');

    expect(headers(fixture)).toEqual(['Ł', 'TW', 'TN', 'Kszt', 'S', 'BN']);
    expect(root(fixture).querySelectorAll('tbody tr:first-child td.col-part:not(.filtered-out)')).toHaveLength(6);
  });

  it('do wydruku zawsze zostawia w tabeli wszystkie kolumny części i wszystkie wiersze mimo filtra typu', async () => {
    const fixture = await setup();

    await chooseFanType(fixture, 'WP');

    expect(allHeaders(fixture)).toEqual(['Ł', 'TW', 'TN', 'Kszt', 'S', 'BN', 'TW2', 'PNK']);
    expect(Array.from(root(fixture).querySelectorAll('th.col-part.filtered-out')).map((header) => header.textContent?.trim())).toEqual(['TW2', 'PNK']);
    expect(root(fixture).querySelectorAll('tbody tr:not(.print-filler)')).toHaveLength(3);
    expect(root(fixture).querySelectorAll('tbody tr:not(.filtered-out):not(.print-filler)')).toHaveLength(1);
    expect(root(fixture).querySelectorAll('tbody tr.filtered-out')).toHaveLength(2);
  });

  it('po wyczyszczeniu filtra typu znów pokazuje wszystkie kolumny i wiersze na ekranie', async () => {
    const fixture = await setup();
    await chooseFanType(fixture, 'WP');

    await chooseFanType(fixture, '');

    expect(headers(fixture)).toHaveLength(8);
    expect(root(fixture).querySelectorAll('tbody tr.filtered-out')).toHaveLength(0);
  });

  it('po wybraniu typu WPM pokazuje części przypisane do WPM', async () => {
    const fixture = await setup();

    await chooseFanType(fixture, 'WPM');

    expect(headers(fixture)).toEqual(['Ł', 'TW', 'TN', 'Kszt', 'TW2', 'PNK']);
  });

  it('dla WT bez przypisań w słowniku pokazuje wszystkie części', async () => {
    const fixture = await setup();

    await chooseFanType(fixture, 'WT');

    expect(headers(fixture)).toEqual(['Ł', 'TW', 'TN', 'Kszt', 'S', 'BN', 'TW2', 'PNK']);
  });

  it('dla WT korzysta z przypisań ze słownika tak samo jak dla pozostałych typów', async () => {
    const dictionary: DictionaryDto = {
      ...CNC_DICTIONARY,
      fanTypeParts: [
        ...CNC_DICTIONARY.fanTypeParts,
        { fanTypeId: 4, fanTypeCode: 'WT', cuttingPartId: 1, cuttingPartCode: 'Ł', isDefault: true },
        { fanTypeId: 4, fanTypeCode: 'WT', cuttingPartId: 5, cuttingPartCode: 'TN', isDefault: true },
      ],
    };
    const fixture = await setup(defaultOrders(), dictionary);

    await chooseFanType(fixture, 'WT');

    expect(headers(fixture)).toEqual(['Ł', 'TN']);
  });

  it('po kliknięciu zmienia status detalu od razu i zapisuje go przez PATCH', async () => {
    const fixture = await setup([makeCncOrder('WP', { id: 1 })]);

    rowButtons(fixture, 0)[0].click();
    fixture.detectChanges();

    expect(statuses(fixture, 0)[0]).toBe('InProgress');
    const request = http.expectOne('/api/orders/1/cutting-parts/1');
    expect(request.request.method).toBe('PATCH');
    expect(request.request.body).toEqual({ status: 'InProgress' });
    request.flush({ cuttingPartId: 1, code: 'Ł', name: 'Łopatki', displayOrder: 1, columnGroup: null, status: 'InProgress' });
    fixture.detectChanges();

    expect(statuses(fixture, 0)[0]).toBe('InProgress');
    expect(root(fixture).querySelector('.error-banner')).toBeNull();
  });

  it('zapisuje status dokładnie tej części, której kolumnę kliknięto', async () => {
    const fixture = await setup([makeCncOrder('WPM', { id: 2 })]);

    rowButtons(fixture, 0)[6].click();
    fixture.detectChanges();

    const request = http.expectOne('/api/orders/2/cutting-parts/4');
    expect(request.request.body).toEqual({ status: 'InProgress' });
    request.flush({ cuttingPartId: 4, code: 'TW2', name: 'Tarcza wlotowa druga WPM', displayOrder: 4, columnGroup: 'S-TW2', status: 'InProgress' });
    fixture.detectChanges();

    expect(statuses(fixture, 0)[6]).toBe('InProgress');
    expect(statuses(fixture, 0)[4]).toBe('NotApplicable');
  });

  it('cofa zmianę i pokazuje komunikat, gdy zapis statusu detalu się nie powiedzie', async () => {
    const fixture = await setup([makeCncOrder('WP', { id: 1 })]);

    rowButtons(fixture, 0)[1].click();
    fixture.detectChanges();
    http.expectOne('/api/orders/1/cutting-parts/2').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(statuses(fixture, 0)[1]).toBe('Todo');
    expect(root(fixture).querySelector('.error-banner')?.textContent).toContain('Nie udało się zapisać statusu detalu TW');
  });

  it('wyróżnia wiersze pilne i po terminie oraz pokazuje znaczek materiału', async () => {
    const fixture = await setup([
      makeCncOrder('WP', { id: 1, isUrgent: true }),
      makeCncOrder('WP', { id: 2, deadline: '2020-01-01' }),
      makeCncOrder('WP', { id: 3, materialId: 3, materialCode: '316', materialName: 'Stal kwasoodporna 316' }),
    ]);

    const rows = Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.print-filler)'));

    expect(rows.map((row) => row.classList.contains('urgent'))).toEqual([true, false, false]);
    expect(rows.map((row) => row.classList.contains('overdue'))).toEqual([false, true, false]);
    expect(rows[2].querySelector('.material')?.textContent?.trim()).toBe('316');
    expect(rows[0].querySelector('.material')).toBeNull();
  });

  it('pokazuje legendę cały czas, bez przycisku, i zostawia ją po zmianie filtra', async () => {
    const fixture = await setup();

    expect(root(fixture).querySelector('app-cnc-legend .legend')).not.toBeNull();
    expect(Array.from(root(fixture).querySelectorAll('.filters button')).map((button) => button.textContent?.trim())).toEqual(['Drukuj']);
    expect(root(fixture).querySelectorAll('app-cnc-legend .parts li')).toHaveLength(8);

    await chooseFanType(fixture, 'WP');

    expect(root(fixture).querySelectorAll('app-cnc-legend .parts li')).toHaveLength(8);
    expect(root(fixture).querySelectorAll('app-cnc-legend .status app-status-icon')).toHaveLength(4);
  });

  it('w miesiącu archiwalnym pokazuje pasek i blokuje zmianę statusów, a przy filtrze nadal zostawia wszystkie kolumny w tabeli', async () => {
    const fixture = await setup();
    const year = root(fixture).querySelector<HTMLSelectElement>('app-month-select select[aria-label="Rok"]')!;
    year.value = String(new Date().getFullYear() - 1);
    year.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    http.match(isOrdersList).forEach((request) => request.flush(defaultOrders()));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(root(fixture).querySelector('.archive-banner')?.textContent).toContain('tylko do odczytu');
    expect(rowButtons(fixture, 0).every((button) => button.disabled)).toBe(true);
    expect(allHeaders(fixture)).toHaveLength(8);
  });

  it('dopełnia wydruk pustymi wierszami do 30 z kolumnami wszystkich części', async () => {
    const fixture = await setup();
    await chooseFanType(fixture, 'WP');

    const fillers = Array.from(root(fixture).querySelectorAll('tbody tr.print-filler'));
    const headerCells = root(fixture).querySelectorAll('thead th:not(.zone)').length;

    expect(fillers).toHaveLength(27);
    expect(fillers.every((row) => row.querySelectorAll('td').length === headerCells)).toBe(true);
  });

  it('ustawia tytuł wydruku dla tabeli detali CNC', async () => {
    const fixture = await setup();

    expect(root(fixture).querySelector('.print-title')?.textContent).toContain(
      'Zbiorcza tabela produkcji wentylatorów – detale CNC –',
    );
  });

  it('pokazuje komunikat, gdy nie ma zamówień', async () => {
    const fixture = await setup([]);

    expect(root(fixture).querySelector('td.empty')?.textContent).toContain('Brak zamówień');
  });


  const zones = (fixture: ComponentFixture<CncTablePage>, kind: 'screen' | 'print'): string[] =>
    Array.from(root(fixture).querySelectorAll<HTMLTableCellElement>(`th.${kind}-zone`)).map((cell) => `${cell.textContent?.trim()}:${cell.colSpan}`);

  const starts = (row: Element, kind: 'screen' | 'print'): number[] =>
    Array.from(row.querySelectorAll('.col-part')).flatMap((cell, index) => (cell.classList.contains(`zone-start-${kind}`) ? [index] : []));

  it('nad kodami części pokazuje nadnagłówek trzech stref, z WPM na końcu', async () => {
    const fixture = await setup();

    expect(zones(fixture, 'screen')).toEqual(['Wspólne:4', 'WP / inne:2', 'WPM:2']);
    expect(zones(fixture, 'print')).toEqual(['Wspólne:4', 'WP / inne:2', 'WPM:2']);
    expect(root(fixture).querySelectorAll('thead tr')).toHaveLength(2);
    expect(root(fixture).querySelectorAll('colgroup col')).toHaveLength(13);
  });

  it('rysuje separator przed każdą kolejną strefą w nagłówku, wierszach, sztukach i pustych wierszach', async () => {
    const fixture = await setup([makeUnits(makeCncOrder('WP', { id: 1, quantity: 2 }))]);

    const rows = Array.from(root(fixture).querySelectorAll('thead .code-row, tbody tr'));

    expect(rows.length).toBeGreaterThan(30);
    expect(rows.every((row) => starts(row, 'print').join() === '4,6')).toBe(true);
    expect(rows.filter((row) => !row.classList.contains('print-filler')).every((row) => starts(row, 'screen').join() === '4,6')).toBe(true);
  });

  it('przy filtrze WP chowa strefę WPM na ekranie, a nadnagłówek wydruku zostaje pełny', async () => {
    const fixture = await setup();

    await chooseFanType(fixture, 'WP');

    expect(zones(fixture, 'screen')).toEqual(['Wspólne:4', 'WP / inne:2']);
    expect(zones(fixture, 'print')).toEqual(['Wspólne:4', 'WP / inne:2', 'WPM:2']);
    expect(starts(root(fixture).querySelector('.code-row')!, 'screen')).toEqual([4]);
    expect(starts(root(fixture).querySelector('.code-row')!, 'print')).toEqual([4, 6]);
  });

  it('przy filtrze WPM separator stoi przed pierwszą widoczną kolumną strefy WPM', async () => {
    const fixture = await setup();

    await chooseFanType(fixture, 'WPM');

    expect(zones(fixture, 'screen')).toEqual(['Wspólne:4', 'WPM:2']);
    expect(starts(root(fixture).querySelector('.code-row')!, 'screen')).toEqual([6]);
  });

  it('przykleja drugi wiersz nagłówka pod wierszem stref', async () => {
    const fixture = await setup();

    const zone = getComputedStyle(root(fixture).querySelector<HTMLElement>('th.screen-zone')!);
    const code = getComputedStyle(root(fixture).querySelector<HTMLElement>('.code-row th')!);

    expect(zone.position).toBe('sticky');
    expect(code.position).toBe('sticky');
    expect(code.top).not.toBe(zone.top);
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

  it('podświetla na zielono wiersze, w których nie ma już nic do wycięcia', async () => {
    const done = (order: OrderDto): OrderDto => ({
      ...order,
      cuttingParts: order.cuttingParts.map((part) => (part.status === 'NotApplicable' ? part : { ...part, status: 'Done' as const })),
    });
    const fixture = await setup([
      done(makeCncOrder('WP', { id: 1, quantity: 1 })),
      makeCncOrder('WP', { id: 2, quantity: 1 }),
      makeCncOrder('WT', { id: 3, quantity: 1 }),
      makeUnits(done(makeCncOrder('WPM', { id: 4, quantity: 2 }))),
    ]);

    const rows = Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.unit-row):not(.print-filler)'));

    expect(rows.map((row) => row.classList.contains('ready'))).toEqual([true, false, true, true]);
    expect(root(fixture).querySelectorAll('tr.unit-row.ready')).toHaveLength(0);
  });

  it('włącza i wyłącza zielone podświetlenie od razu po kliknięciu statusu', async () => {
    const order = makeCncOrder('WT', { id: 1, quantity: 1 });
    const fixture = await setup([
      { ...order, cuttingParts: order.cuttingParts.map((part) => (part.code === 'TW' ? { ...part, status: 'InProgress' as const } : part)) },
    ]);
    const row = (): HTMLElement => root(fixture).querySelector('tbody tr:not(.print-filler)') as HTMLElement;
    expect(row().classList.contains('ready')).toBe(false);

    rowButtons(fixture, 0)[1].click();
    fixture.detectChanges();
    expect(row().classList.contains('ready')).toBe(true);
    http.expectOne('/api/orders/1/cutting-parts/2').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(row().classList.contains('ready')).toBe(false);
  });

  const late = { quantity: 1, deadline: '2020-01-01' } as const;
  const allDone = (order: OrderDto): OrderDto => ({
    ...order,
    cuttingParts: order.cuttingParts.map((part) => (part.status === 'NotApplicable' ? part : { ...part, status: 'Done' as const })),
  });
  const alertState = (fixture: ComponentFixture<CncTablePage>): (readonly [boolean, boolean, boolean, string | null])[] =>
    Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.unit-row):not(.print-filler)')).map(
      (row) => [row.classList.contains('urgent'), row.classList.contains('overdue'), row.classList.contains('ready'), row.getAttribute('title')] as const,
    );

  const lateRows = (fixture: ComponentFixture<CncTablePage>): boolean[] =>
    Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.unit-row):not(.print-filler)')).map((row) =>
      row.classList.contains('late'),
    );

  it('nie alarmuje o terminie ani pilności, gdy wszystkie wymagane części są gotowe', async () => {
    const fixture = await setup([
      allDone(makeCncOrder('WP', { id: 1, ...late })),
      allDone(makeCncOrder('WP', { id: 2, ...late, isUrgent: true })),
      makeUnits(allDone(makeCncOrder('WP', { id: 3, ...late, quantity: 2 }))),
    ]);

    expect(alertState(fixture)).toEqual([
      [false, false, true, null],
      [false, false, true, null],
      [false, false, true, null],
    ]);
    expect(lateRows(fixture)).toEqual([true, true, true]);
  });

  it('gasi czerwony termin dopiero po zapłacie lub wysłaniu', async () => {
    const fixture = await setup(
      (['None', 'ReadyToShip', 'Paid', 'Shipped'] as const).map((shippingStatus, index) =>
        allDone(makeCncOrder('WP', { id: index + 1, ...late, shippingStatus })),
      ),
    );

    expect(lateRows(fixture)).toEqual([true, true, false, false]);
  });

  it('barwi na zielono wiersz, w którym wszystkie części to „Nie dotyczy”, i zostawia czerwony termin', async () => {
    const fixture = await setup([
      makeCncOrder('WT', { id: 1, ...late }),
      makeCncOrder('WT', { id: 2, ...late, isUrgent: true }),
    ]);

    expect(alertState(fixture)).toEqual([
      [false, false, true, null],
      [false, false, true, null],
    ]);
    expect(lateRows(fixture)).toEqual([true, true]);
  });

  it('zdejmuje alert po wycięciu ostatniej części i przywraca go, gdy zapis się nie powiedzie', async () => {
    const order = allDone(makeCncOrder('WP', { id: 1, ...late }));
    const fixture = await setup([
      { ...order, cuttingParts: order.cuttingParts.map((part) => (part.code === 'TW' ? { ...part, status: 'InProgress' as const } : part)) },
    ]);
    expect(alertState(fixture)).toEqual([[false, true, false, 'Termin minął']]);

    rowButtons(fixture, 0)[1].click();
    fixture.detectChanges();

    expect(alertState(fixture)).toEqual([[false, false, true, null]]);
    http.expectOne('/api/orders/1/cutting-parts/2').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(alertState(fixture)).toEqual([[false, true, false, 'Termin minął']]);
  });
});
