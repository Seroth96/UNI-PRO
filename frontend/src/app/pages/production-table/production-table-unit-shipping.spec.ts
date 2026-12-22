import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { OrderDto, OrderUnitDto, ShippingStatus } from '../../models/api.models';
import { currentMonth } from '../../shared/date-utils';
import { DICTIONARY, makeOrder, makeUnits, withStageStatus } from '../../testing/fixtures';
import { ProductionTablePage } from './production-table';

describe('ProductionTablePage: wysyłka pojedynczych sztuk', () => {
  let http: HttpTestingController;

  const month = currentMonth(new Date());
  const isOrdersList = (request: { url: string }): boolean => request.url === '/api/orders';
  const withShipping = (order: OrderDto, statuses: readonly ShippingStatus[]): OrderDto => ({
    ...order,
    units: order.units.map((unit, index): OrderUnitDto => ({ ...unit, shippingStatus: statuses[index] ?? 'None' })),
  });
  const multi = (statuses: readonly ShippingStatus[] = []): OrderDto =>
    withShipping(makeUnits(withStageStatus(makeOrder({ id: 1, productionMonth: month, quantity: 3 }), 'GOT', 'Done')), statuses);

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
  const mainRow = (fixture: ComponentFixture<ProductionTablePage>): HTMLElement =>
    root(fixture).querySelector<HTMLElement>('tbody tr:not(.unit-row):not(.print-filler)')!;
  const unitRow = (fixture: ComponentFixture<ProductionTablePage>, index: number): HTMLElement =>
    root(fixture).querySelectorAll<HTMLElement>('tr.unit-row')[index];
  const labels = (row: HTMLElement): string[] => Array.from(row.querySelectorAll('.col-actions button')).map((button) => button.textContent?.trim() ?? '');
  const badges = (row: HTMLElement): string[] => Array.from(row.querySelectorAll('.shipping-badge')).map((badge) => badge.textContent?.trim() ?? '');

  afterEach(() => http.verify());

  it('sztuka z GOT = Done ma przycisk „Do wysyłki”, a po kliknięciu znaczek, kolejny krok i Cofnij', async () => {
    const fixture = await setup([multi()]);
    expect(labels(unitRow(fixture, 1))).toEqual(['Do wysyłki']);

    unitRow(fixture, 1).querySelector<HTMLButtonElement>('.col-actions button')?.click();
    const request = http.expectOne('/api/orders/1/units/2/shipping');
    expect(request.request.body).toEqual({ status: 'ReadyToShip', month });
    request.flush(multi(['None', 'ReadyToShip']));
    fixture.detectChanges();

    expect(badges(unitRow(fixture, 1))).toEqual(['Do wysyłki']);
    expect(labels(unitRow(fixture, 1))).toEqual(['Zapłacone', 'Cofnij']);
    expect(labels(unitRow(fixture, 0))).toEqual(['Do wysyłki']);
    expect(unitRow(fixture, 1).querySelector('app-status-cell button')?.hasAttribute('disabled')).toBe(true);
    expect(unitRow(fixture, 0).querySelector('app-status-cell button')?.hasAttribute('disabled')).toBe(false);
  });

  it('sztuka bez GOT = Done nie ma przycisku wysyłki', async () => {
    const order = multi();
    const fixture = await setup([{ ...order, units: order.units.map((unit) => ({ ...unit, stages: unit.stages.map((stage) => ({ ...stage, status: 'Todo' as const })) })) }]);

    expect(labels(unitRow(fixture, 0))).toEqual([]);
  });

  it('przy stanach mieszanych wiersz główny pokazuje znaczki k/M, bez przycisku wysyłki, z Edytuj', async () => {
    const fixture = await setup([multi(['Shipped', 'ReadyToShip', 'None'])]);

    expect(badges(mainRow(fixture))).toEqual(['Wysłane 1/3', 'Do wysyłki 1/3']);
    expect(labels(mainRow(fixture))).toEqual(['Edytuj']);
    expect(unitRow(fixture, 0).classList.contains('shipped')).toBe(true);
    expect(unitRow(fixture, 1).classList.contains('shipped')).toBe(false);
    expect(mainRow(fixture).querySelector('app-status-cell button')?.hasAttribute('disabled')).toBe(true);
  });

  it('w widoku archiwalnym nie pokazuje przycisków wysyłki sztuk', async () => {
    const fixture = await setup([multi()]);
    const date = new Date();
    const old = currentMonth(new Date(date.getFullYear() - 1, date.getMonth(), 1));
    const [year, monthNumber] = old.split('-');
    const pick = (label: string, value: string): void => {
      const select = root(fixture).querySelector<HTMLSelectElement>(`app-month-select select[aria-label="${label}"]`)!;
      select.value = value;
      select.dispatchEvent(new Event('change'));
      fixture.detectChanges();
    };
    pick('Rok', year);
    pick('Miesiąc', String(Number(monthNumber)));
    http.match(isOrdersList).forEach((request) => request.flush([multi()]));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(labels(unitRow(fixture, 0))).toEqual([]);
  });
});
