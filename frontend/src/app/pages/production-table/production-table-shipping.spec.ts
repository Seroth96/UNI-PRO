import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { OrderDto } from '../../models/api.models';
import { currentMonth } from '../../shared/date-utils';
import { DICTIONARY, makeOrder, withStageStatus } from '../../testing/fixtures';
import { ProductionTablePage } from './production-table';

describe('ProductionTablePage: wysyłka i usuwanie', () => {
  let http: HttpTestingController;

  const month = currentMonth(new Date());
  const isOrdersList = (request: { url: string }): boolean => request.url === '/api/orders';
  const fresh = (overrides: Partial<OrderDto> = {}): OrderDto => makeOrder({ id: 1, productionMonth: month, ...overrides });
  const finished = (overrides: Partial<OrderDto> = {}): OrderDto => withStageStatus(fresh(overrides), 'GOT', 'Done');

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

  const root = (fixture: ComponentFixture<ProductionTablePage>): HTMLElement => fixture.nativeElement as HTMLElement;
  const row = (fixture: ComponentFixture<ProductionTablePage>, index = 0): HTMLElement =>
    root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.unit-row)')[index];
  const actions = (fixture: ComponentFixture<ProductionTablePage>, index = 0): string[] =>
    Array.from(row(fixture, index).querySelectorAll('.col-actions button')).map((button) => button.textContent?.trim() ?? '');
  const actionButton = (fixture: ComponentFixture<ProductionTablePage>, label: string, index = 0): HTMLButtonElement | undefined =>
    Array.from(row(fixture, index).querySelectorAll<HTMLButtonElement>('.col-actions button')).find((button) => button.textContent?.trim() === label);

  afterEach(() => http.verify());

  it('świeże zamówienie ma przyciski Edytuj i Usuń, bez przycisku wysyłki', async () => {
    const fixture = await setup([fresh()]);

    expect(actions(fixture)).toEqual(['Edytuj', 'Usuń']);
    expect(row(fixture).classList.contains('ready')).toBe(false);
  });

  it('chowa Usuń, gdy cokolwiek jest już gotowe (canDelete = false), ale zostawia Edytuj', async () => {
    const fixture = await setup([fresh({ canDelete: false })]);

    expect(actions(fixture)).toEqual(['Edytuj']);
  });

  it('chowa Usuń od razu po zaznaczeniu etapu jako gotowego, bez przeładowania listy', async () => {
    const fixture = await setup([fresh()]);
    const stageButton = row(fixture).querySelector<HTMLButtonElement>('.col-stage button');

    stageButton?.click();
    fixture.detectChanges();
    http.expectOne('/api/orders/1/stages/1').flush({ stageId: 1, code: 'W', name: 'Etap W', displayOrder: 1, status: 'InProgress', completedAt: null, doneCount: null });
    expect(actions(fixture)).toEqual(['Edytuj', 'Usuń']);

    row(fixture).querySelector<HTMLButtonElement>('.col-stage button')?.click();
    fixture.detectChanges();
    http.expectOne('/api/orders/1/stages/1').flush({ stageId: 1, code: 'W', name: 'Etap W', displayOrder: 1, status: 'Done', completedAt: null, doneCount: null });
    fixture.detectChanges();

    expect(actions(fixture)).toEqual(['Edytuj']);
  });

  it('po zmianie statusu wysyłki zostawia numer LP z tabeli, mimo że odpowiedź go nie zawiera', async () => {
    const fixture = await setup([finished({ canDelete: false, listNumber: 7 })]);

    actionButton(fixture, 'Do wysyłki')?.click();
    http.expectOne('/api/orders/1/shipping').flush(finished({ canDelete: false, shippingStatus: 'ReadyToShip', listNumber: null }));
    fixture.detectChanges();

    expect(row(fixture).querySelector('.col-lp')?.textContent?.trim()).toBe('7');
  });

  it('chowa Usuń dla zamówienia przeniesionego z poprzedniego miesiąca', async () => {
    const fixture = await setup([fresh({ id: 1, productionMonth: '2000-01' }), fresh({ id: 2 })]);

    expect(actions(fixture, 0)).toEqual(['Edytuj']);
    expect(actions(fixture, 1)).toEqual(['Edytuj', 'Usuń']);
  });

  it('po zaznaczeniu GOT podświetla wiersz i zastępuje Edytuj i Usuń przyciskiem „Do wysyłki”', async () => {
    const fixture = await setup([finished({ canDelete: false })]);

    expect(row(fixture).classList.contains('ready')).toBe(true);
    expect(actions(fixture)).toEqual(['Do wysyłki']);
  });

  it('kliknięcie „Do wysyłki” zapisuje status i pokazuje znaczek, następny krok oraz Cofnij', async () => {
    const fixture = await setup([finished({ canDelete: false })]);

    actionButton(fixture, 'Do wysyłki')?.click();
    const request = http.expectOne('/api/orders/1/shipping');
    expect(request.request.method).toBe('PATCH');
    expect(request.request.body).toEqual({ status: 'ReadyToShip' });
    request.flush(finished({ canDelete: false, shippingStatus: 'ReadyToShip', readyToShipAt: '2026-12-01T08:00:00Z' }));
    fixture.detectChanges();

    expect(row(fixture).querySelector('.shipping-badge')?.textContent?.trim()).toBe('Do wysyłki');
    expect(actions(fixture)).toEqual(['Zapłacone', 'Cofnij']);
  });

  it('prowadzi po kolei: Zapłacone, potem Wysłane, a po wysłaniu zostaje tylko Cofnij', async () => {
    const paid = finished({ canDelete: false, shippingStatus: 'Paid' });
    const fixture = await setup([paid]);

    expect(actions(fixture)).toEqual(['Wysłane', 'Cofnij']);
    expect(row(fixture).querySelector('.shipping-badge')?.textContent?.trim()).toBe('Zapłacone');

    actionButton(fixture, 'Wysłane')?.click();
    http.expectOne('/api/orders/1/shipping').flush({ ...paid, shippingStatus: 'Shipped' });
    fixture.detectChanges();

    expect(actions(fixture)).toEqual(['Cofnij']);
    expect(row(fixture).classList.contains('shipped')).toBe(true);
    expect(row(fixture).querySelector('.shipping-badge')?.textContent?.trim()).toBe('Wysłane');
  });

  it('Cofnij przywraca poprzedni krok wysyłki', async () => {
    const fixture = await setup([finished({ canDelete: false, shippingStatus: 'Paid' })]);

    actionButton(fixture, 'Cofnij')?.click();

    const request = http.expectOne('/api/orders/1/shipping');
    expect(request.request.body).toEqual({ status: 'ReadyToShip' });
    request.flush(finished({ canDelete: false, shippingStatus: 'ReadyToShip' }));
  });

  it('blokuje komórki statusów, gdy zamówienie jest w trakcie wysyłki', async () => {
    const fixture = await setup([finished({ canDelete: false, shippingStatus: 'ReadyToShip' }), finished({ id: 2, canDelete: false })]);

    const disabled = (index: number): boolean[] =>
      Array.from(row(fixture, index).querySelectorAll<HTMLButtonElement>('.col-stage button')).map((button) => button.disabled);

    expect(disabled(0).every(Boolean)).toBe(true);
    expect(disabled(1).some(Boolean)).toBe(false);
  });

  it('pokazuje komunikat serwera, gdy zmiana statusu wysyłki się nie powiedzie', async () => {
    const fixture = await setup([finished({ canDelete: false })]);

    actionButton(fixture, 'Do wysyłki')?.click();
    http.expectOne('/api/orders/1/shipping').flush({ detail: 'Najpierw oznacz etap GOT jako gotowy.' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();

    expect(root(fixture).querySelector('.error-banner')?.textContent).toContain('Najpierw oznacz etap GOT jako gotowy.');
  });

  it('pokazuje komunikat serwera, gdy usunięcie zostanie odrzucone, i odświeża listę', async () => {
    const fixture = await setup([fresh()]);

    actionButton(fixture, 'Usuń')?.click();
    fixture.detectChanges();
    root(fixture).querySelector<HTMLButtonElement>('app-confirm-dialog .danger-button')?.click();
    http.expectOne('/api/orders/1').flush({ detail: 'Zamówienie ma już wykonane etapy lub detale, więc nie można go usunąć.' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();

    expect(root(fixture).querySelector('.error-banner')?.textContent).toContain('wykonane etapy');
    http.expectOne(isOrdersList).flush([fresh({ canDelete: false })]);
    fixture.detectChanges();
  });
});
