import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { OrderDto } from '../../models/api.models';
import { CNC_DICTIONARY, makeCncOrder } from '../../testing/fixtures';
import { CncTablePage } from './cnc-table';

describe('CncTablePage', () => {
  let http: HttpTestingController;

  const isOrdersList = (request: { url: string }): boolean => request.url === '/api/orders';

  const defaultOrders = (): OrderDto[] => [
    makeCncOrder('WP', { id: 1, orderNumber: 1 }),
    makeCncOrder('WPM', { id: 2, orderNumber: 2 }),
    makeCncOrder('WT', { id: 3, orderNumber: 3 }),
  ];

  async function setup(orders: readonly OrderDto[] = defaultOrders()): Promise<ComponentFixture<CncTablePage>> {
    await TestBed.configureTestingModule({
      imports: [CncTablePage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);

    const fixture = TestBed.createComponent(CncTablePage);
    fixture.detectChanges();
    http.expectOne('/api/dictionaries').flush(CNC_DICTIONARY);
    http.expectOne(isOrdersList).flush(orders);
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  const root = (fixture: ComponentFixture<CncTablePage>): HTMLElement => fixture.nativeElement as HTMLElement;

  const headers = (fixture: ComponentFixture<CncTablePage>): string[] =>
    Array.from(root(fixture).querySelectorAll('th.col-part')).map((header) => header.textContent?.trim() ?? '');

  const rowButtons = (fixture: ComponentFixture<CncTablePage>, rowIndex: number): HTMLButtonElement[] =>
    Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr')[rowIndex].querySelectorAll<HTMLButtonElement>('app-status-cell button'));

  afterEach(() => http.verify());

  it('w widoku „Wszystkie” pokazuje kolumny zgrupowane z tooltipami z pełnymi nazwami', async () => {
    const fixture = await setup();

    expect(headers(fixture)).toEqual(['Ł', 'TW', 'S / TW2', 'TN', 'BN / PNK', 'Kszt']);
    const grouped = root(fixture).querySelectorAll<HTMLElement>('th.col-part')[2];
    expect(grouped.title).toBe('S – Spirala (CNC) / TW2 – Tarcza wlotowa druga WPM (CNC)');
  });

  it('pokazuje kolumny bazowe: LP, model, typ, firma, ilość i termin', async () => {
    const fixture = await setup([makeCncOrder('WP', { orderNumber: 5, deadline: '2026-12-15', company: 'BECZ', quantity: 3 })]);

    const row = root(fixture).querySelector('tbody tr') as HTMLElement;

    expect(row.querySelector('.col-lp')?.textContent?.trim()).toBe('5');
    expect(row.querySelector('.col-model')?.textContent).toContain('WP256/401RD90');
    expect(row.querySelector('.col-type')?.textContent?.trim()).toBe('WP');
    expect(row.querySelector('.col-company')?.textContent?.trim()).toBe('BECZ');
    expect(row.querySelector('.col-qty')?.textContent?.trim()).toBe('3');
    expect(row.querySelector('.col-deadline')?.textContent?.trim()).toBe('15.12.2026');
  });

  it('w kolumnie zgrupowanej pokazuje dla każdego wiersza właściwą część z tooltipem', async () => {
    const fixture = await setup();

    expect(rowButtons(fixture, 0)[2].title).toBe('S – Spirala (CNC): Do zrobienia');
    expect(rowButtons(fixture, 1)[2].title).toBe('TW2 – Tarcza wlotowa druga WPM (CNC): Do zrobienia');
    expect(rowButtons(fixture, 2)[2].title).toBe('S – Spirala (CNC): Nie dotyczy');
    expect(rowButtons(fixture, 2)[2].textContent?.trim()).toBe('—');
  });

  it('po wybraniu typu WP pokazuje tylko części przypisane do WP i prosi o zamówienia tego typu', async () => {
    const fixture = await setup();
    const select = root(fixture).querySelector('.filters select') as HTMLSelectElement;

    select.value = 'WP';
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    http.expectOne((req) => isOrdersList(req) && req.params.get('fanTypeCode') === 'WP').flush([makeCncOrder('WP')]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(headers(fixture)).toEqual(['Ł', 'TW', 'S', 'TN', 'BN', 'Kszt']);
    expect(rowButtons(fixture, 0)).toHaveLength(6);
  });

  it('po wybraniu typu WPM pokazuje części przypisane do WPM', async () => {
    const fixture = await setup();
    const select = root(fixture).querySelector('.filters select') as HTMLSelectElement;

    select.value = 'WPM';
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    http.expectOne((req) => isOrdersList(req) && req.params.get('fanTypeCode') === 'WPM').flush([makeCncOrder('WPM')]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(headers(fixture)).toEqual(['Ł', 'TW', 'TW2', 'TN', 'PNK', 'Kszt']);
  });

  it('po kliknięciu zmienia status detalu od razu i zapisuje go przez PATCH', async () => {
    const fixture = await setup([makeCncOrder('WP', { id: 1 })]);

    rowButtons(fixture, 0)[0].click();
    fixture.detectChanges();

    expect(rowButtons(fixture, 0)[0].textContent?.trim()).toBe('/');
    const request = http.expectOne('/api/orders/1/cutting-parts/1');
    expect(request.request.method).toBe('PATCH');
    expect(request.request.body).toEqual({ status: 'InProgress' });
    request.flush({ cuttingPartId: 1, code: 'Ł', name: 'Łopatki', isCnc: true, displayOrder: 1, columnGroup: null, status: 'InProgress' });
    fixture.detectChanges();

    expect(rowButtons(fixture, 0)[0].textContent?.trim()).toBe('/');
    expect(root(fixture).querySelector('.error-banner')).toBeNull();
  });

  it('zapisuje status właściwej części kolumny zgrupowanej', async () => {
    const fixture = await setup([makeCncOrder('WPM', { id: 2 })]);

    rowButtons(fixture, 0)[2].click();
    fixture.detectChanges();

    const request = http.expectOne('/api/orders/2/cutting-parts/4');
    expect(request.request.body).toEqual({ status: 'InProgress' });
    request.flush({ cuttingPartId: 4, code: 'TW2', name: 'Tarcza wlotowa druga WPM', isCnc: true, displayOrder: 4, columnGroup: 'S-TW2', status: 'InProgress' });
  });

  it('cofa zmianę i pokazuje komunikat, gdy zapis statusu detalu się nie powiedzie', async () => {
    const fixture = await setup([makeCncOrder('WP', { id: 1 })]);

    rowButtons(fixture, 0)[1].click();
    fixture.detectChanges();
    http.expectOne('/api/orders/1/cutting-parts/2').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(rowButtons(fixture, 0)[1].textContent?.trim()).toBe('☐');
    expect(root(fixture).querySelector('.error-banner')?.textContent).toContain('Nie udało się zapisać statusu detalu TW');
  });

  it('wyróżnia wiersze pilne i po terminie oraz pokazuje znaczek materiału', async () => {
    const fixture = await setup([
      makeCncOrder('WP', { id: 1, isUrgent: true }),
      makeCncOrder('WP', { id: 2, deadline: '2020-01-01' }),
      makeCncOrder('WP', { id: 3, materialId: 3, materialCode: '316', materialName: 'Stal kwasoodporna 316' }),
    ]);

    const rows = Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr'));

    expect(rows.map((row) => row.classList.contains('urgent'))).toEqual([true, false, false]);
    expect(rows.map((row) => row.classList.contains('overdue'))).toEqual([false, true, false]);
    expect(rows[2].querySelector('.material')?.textContent?.trim()).toBe('316');
    expect(rows[0].querySelector('.material')).toBeNull();
  });

  it('otwiera i zamyka legendę skrótów', async () => {
    const fixture = await setup();

    Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('.filters button'))
      .find((button) => button.textContent?.trim() === 'Legenda')
      ?.click();
    fixture.detectChanges();

    expect(root(fixture).querySelector('app-cnc-legend-modal h2')?.textContent).toContain('Legenda skrótów');

    root(fixture).querySelector<HTMLButtonElement>('app-cnc-legend-modal header button')?.click();
    fixture.detectChanges();

    expect(root(fixture).querySelector('app-cnc-legend-modal')).toBeNull();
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
});
