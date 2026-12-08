import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { OrderDto } from '../../models/api.models';
import { ARCHIVE_NOTICE, currentMonth, isArchivedMonth } from '../../shared/date-utils';
import { DICTIONARY, makeOrder, withStageStatus } from '../../testing/fixtures';
import { ProductionTablePage } from './production-table';

describe('ProductionTablePage: miesiące archiwalne i pełny wydruk', () => {
  let http: HttpTestingController;

  const month = currentMonth(new Date());
  const isOrdersList = (request: { url: string }): boolean => request.url === '/api/orders';
  const fresh = (overrides: Partial<OrderDto> = {}): OrderDto => makeOrder({ id: 1, productionMonth: month, ...overrides });

  async function setup(orders: readonly OrderDto[]): Promise<ComponentFixture<ProductionTablePage>> {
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

  async function goTo(fixture: ComponentFixture<ProductionTablePage>, target: string, orders: readonly OrderDto[]): Promise<void> {
    const [year, monthNumber] = target.split('-');
    const pick = (label: string, value: string): void => {
      const select = root(fixture).querySelector<HTMLSelectElement>(`app-month-select select[aria-label="${label}"]`)!;
      select.value = value;
      select.dispatchEvent(new Event('change'));
      fixture.detectChanges();
    };
    pick('Rok', year);
    pick('Miesiąc', String(Number(monthNumber)));
    http.match(isOrdersList).forEach((request) => request.flush(orders));
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const root = (fixture: ComponentFixture<ProductionTablePage>): HTMLElement => fixture.nativeElement as HTMLElement;
  const olderThanTwoMonths = (): string => {
    const date = new Date();
    return currentMonth(new Date(date.getFullYear() - 1, date.getMonth(), 1));
  };
  const monthsBack = (count: number): string => {
    const date = new Date();
    return currentMonth(new Date(date.getFullYear(), date.getMonth() - count, 1));
  };

  afterEach(() => http?.verify());

  it('rozpoznaje miesiące starsze niż 2 miesiące wstecz jako archiwalne', () => {
    const today = new Date(2026, 11, 15);

    expect(isArchivedMonth('2026-12', today)).toBe(false);
    expect(isArchivedMonth('2026-11', today)).toBe(false);
    expect(isArchivedMonth('2026-10', today)).toBe(false);
    expect(isArchivedMonth('2026-09', today)).toBe(true);
    expect(isArchivedMonth('2025-12', today)).toBe(true);
    expect(isArchivedMonth('2026-01', new Date(2026, 0, 5))).toBe(false);
    expect(isArchivedMonth('2025-11', new Date(2026, 0, 5))).toBe(false);
    expect(isArchivedMonth('2025-10', new Date(2026, 0, 5))).toBe(true);
  });

  it('w bieżącym miesiącu nie pokazuje paska archiwum i ma pełną edycję', async () => {
    const fixture = await setup([fresh()]);

    expect(root(fixture).querySelector('.archive-banner')).toBeNull();
    expect(Array.from(root(fixture).querySelectorAll('.filters button')).map((button) => button.textContent?.trim())).toContain('+ Nowe zamówienie');
    expect(Array.from(root(fixture).querySelectorAll('tbody .col-actions button')).map((button) => button.textContent?.trim())).toEqual(['Edytuj', 'Usuń']);
  });

  it('w miesiącu starszym niż 2 miesiące pokazuje pasek archiwum i blokuje wszystkie akcje edycji', async () => {
    const fixture = await setup([]);
    const finished = withStageStatus(fresh({ id: 7, productionMonth: olderThanTwoMonths(), shippingStatus: 'Paid' }), 'GOT', 'Done');

    await goTo(fixture, olderThanTwoMonths(), [fresh({ id: 5, productionMonth: olderThanTwoMonths() }), finished]);

    expect(root(fixture).querySelector('.archive-banner')?.textContent?.trim()).toBe(ARCHIVE_NOTICE);
    expect(Array.from(root(fixture).querySelectorAll('.filters button')).map((button) => button.textContent?.trim())).not.toContain('+ Nowe zamówienie');
    expect(root(fixture).querySelectorAll('tbody .col-actions button')).toHaveLength(0);
    const statusButtons = Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('tbody tr:first-child .col-stage button'));
    expect(statusButtons.length).toBeGreaterThan(0);
    expect(statusButtons.every((button) => button.disabled)).toBe(true);
  });

  it('nie wysyła zmiany statusu po kliknięciu komórki w miesiącu archiwalnym', async () => {
    const fixture = await setup([]);
    await goTo(fixture, olderThanTwoMonths(), [fresh({ id: 5, productionMonth: olderThanTwoMonths() })]);

    root(fixture).querySelector<HTMLButtonElement>('tbody tr:first-child .col-stage button')?.click();
    fixture.detectChanges();

    http.expectNone((request) => request.url.startsWith('/api/orders/5'));
  });

  it('miesiąc -2 jest jeszcze edytowalny, a -3 już nie', async () => {
    const fixture = await setup([]);

    await goTo(fixture, monthsBack(2), [fresh({ id: 5, productionMonth: monthsBack(2) })]);
    expect(root(fixture).querySelector('.archive-banner')).toBeNull();
    expect(root(fixture).querySelectorAll('tbody .col-actions button').length).toBeGreaterThan(0);

    await goTo(fixture, monthsBack(3), [fresh({ id: 5, productionMonth: monthsBack(3) })]);
    expect(root(fixture).querySelector('.archive-banner')).not.toBeNull();
  });

  it('wysyła przy zmianie statusu wysyłki wybrany w tabeli miesiąc', async () => {
    const fixture = await setup([]);
    const selected = monthsBack(1);
    const order = withStageStatus(fresh({ id: 3, productionMonth: selected }), 'GOT', 'Done');
    await goTo(fixture, selected, [order]);

    const button = Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('tbody .col-actions button')).find((item) => item.textContent?.trim() === 'Do wysyłki');
    button?.click();

    const request = http.expectOne('/api/orders/3/shipping');
    expect(request.request.body).toEqual({ status: 'ReadyToShip', month: selected });
    request.flush({ ...order, shippingStatus: 'ReadyToShip' });
  });

  it('do wydruku zostawia wszystkie wiersze miesiąca mimo filtrów, a filtry ukrywają je tylko na ekranie', async () => {
    const fixture = await setup([
      fresh({ id: 1, fanTypeCode: 'WP', company: 'KLIENT-A' }),
      withStageStatus(fresh({ id: 2, fanTypeCode: 'WPM', company: 'KLIENT-E' }), 'GOT', 'Done'),
      fresh({ id: 3, fanTypeCode: 'WP', company: 'KLIENT-D' }),
    ]);
    const checkbox = root(fixture).querySelector<HTMLInputElement>('.filters input[type="checkbox"]')!;
    checkbox.checked = true;
    checkbox.dispatchEvent(new Event('change'));
    const typeSelect = root(fixture).querySelector('.filters select:not([aria-label])') as HTMLSelectElement;
    typeSelect.value = 'WP';
    typeSelect.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    const rows = Array.from(root(fixture).querySelectorAll('tbody tr:not(.print-filler)'));
    expect(rows).toHaveLength(3);
    expect(rows.map((row) => row.classList.contains('filtered-out'))).toEqual([false, true, false]);
    http.expectNone(isOrdersList);
  });

  it('dopełnia wydruk pustymi wierszami do 30, a na ekranie ich nie pokazuje', async () => {
    const fixture = await setup([fresh({ id: 1 }), fresh({ id: 2 }), fresh({ id: 3 })]);

    const fillers = Array.from(root(fixture).querySelectorAll('tbody tr.print-filler'));
    const headerCells = root(fixture).querySelectorAll('thead th').length;

    expect(root(fixture).querySelectorAll('tbody tr:not(.print-filler)')).toHaveLength(3);
    expect(fillers).toHaveLength(27);
    expect(fillers.every((row) => row.querySelectorAll('td').length === headerCells && row.textContent?.trim() === '')).toBe(true);
    expect(getComputedStyle(fillers[0]).display).toBe('none');
  });

  it('nie dodaje pustych wierszy, gdy zamówień jest co najmniej 30', async () => {
    const orders = Array.from({ length: 31 }, (_, index) => fresh({ id: index + 1, orderNumber: index + 1 }));
    const fixture = await setup(orders);

    expect(root(fixture).querySelectorAll('tr.print-filler')).toHaveLength(0);
  });

  it('daje kolumnie Sil specjalną klasę, żeby była szersza niż pozostałe etapy', async () => {
    const fixture = await setup([fresh({ motorNote: 'GAL' })]);

    const motorHeaders = Array.from(root(fixture).querySelectorAll('th.col-motor')).map((header) => header.textContent?.trim());
    const motorCells = root(fixture).querySelectorAll('tbody td.col-motor');

    expect(motorHeaders).toEqual(['Sil']);
    expect(motorCells).toHaveLength(1);
    expect(motorCells[0].querySelector('.motor-note')?.textContent?.trim()).toBe('GAL');
  });
});
