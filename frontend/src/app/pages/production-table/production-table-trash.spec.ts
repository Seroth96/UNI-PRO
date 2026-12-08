import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { OrderDto } from '../../models/api.models';
import { currentMonth } from '../../shared/date-utils';
import { DICTIONARY, makeOrder } from '../../testing/fixtures';
import { ProductionTablePage } from './production-table';

describe('ProductionTablePage: usunięte zamówienia', () => {
  let http: HttpTestingController;

  const isOrdersList = (request: { url: string }): boolean => request.url === '/api/orders';
  const fresh = (overrides: Partial<OrderDto> = {}): OrderDto =>
    makeOrder({ id: 1, orderNumber: 4, modelOrService: 'WP-DEMO-100', productionMonth: currentMonth(new Date()), ...overrides });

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
  const button = (fixture: ComponentFixture<ProductionTablePage>, label: string): HTMLButtonElement | undefined =>
    Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('button')).find((candidate) => candidate.textContent?.trim() === label);

  async function deleteOrder(fixture: ComponentFixture<ProductionTablePage>): Promise<void> {
    button(fixture, 'Usuń')?.click();
    fixture.detectChanges();
    root(fixture).querySelector<HTMLButtonElement>('app-confirm-dialog .danger-button')?.click();
    http.expectOne('/api/orders/1').flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    http.expectOne(isOrdersList).flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
  }

  afterEach(() => http.verify());

  it('po usunięciu pokazuje komunikat z opcją „Cofnij usunięcie”', async () => {
    const fixture = await setup([fresh()]);

    await deleteOrder(fixture);

    const notice = root(fixture).querySelector('.notice');
    expect(notice?.textContent).toContain('Usunięto zamówienie WP-DEMO-100 (KLIENT-A).');
    expect(button(fixture, 'Cofnij usunięcie')).toBeDefined();
  });

  it('„Cofnij usunięcie” przywraca zamówienie i odświeża listę', async () => {
    const fixture = await setup([fresh()]);
    await deleteOrder(fixture);

    button(fixture, 'Cofnij usunięcie')?.click();
    const request = http.expectOne('/api/orders/1/restore');
    expect(request.request.method).toBe('POST');
    request.flush(fresh());
    fixture.detectChanges();
    http.expectOne(isOrdersList).flush([fresh()]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(root(fixture).querySelector('.notice')?.textContent).toContain('Przywrócono zamówienie WP-DEMO-100 (KLIENT-A).');
    expect(button(fixture, 'Cofnij usunięcie')).toBeUndefined();
    expect(root(fixture).querySelectorAll('tbody tr:not(.print-filler)')).toHaveLength(1);
  });

  it('pozwala zamknąć komunikat', async () => {
    const fixture = await setup([fresh()]);
    await deleteOrder(fixture);

    button(fixture, '✕')?.click();
    fixture.detectChanges();

    expect(root(fixture).querySelector('.notice')).toBeNull();
  });

  it('pokazuje błąd, gdy cofnięcie usunięcia się nie powiedzie', async () => {
    const fixture = await setup([fresh()]);
    await deleteOrder(fixture);

    button(fixture, 'Cofnij usunięcie')?.click();
    http.expectOne('/api/orders/1/restore').flush(null, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();

    expect(root(fixture).querySelector('.error-banner')?.textContent).toContain('Nie udało się przywrócić zamówienia.');
  });

  it('otwiera kosz przyciskiem „Usunięte”, a przywrócenie z kosza odświeża tabelę i pokazuje komunikat', async () => {
    const fixture = await setup([]);

    button(fixture, 'Usunięte')?.click();
    fixture.detectChanges();
    http.expectOne('/api/orders/removed').flush([
      { id: 9, orderNumber: 2, modelOrService: 'Stare', fanTypeCode: 'WP', company: 'KLIENT-A', quantity: 1, deadline: '2026-12-01', productionMonth: '2026-12', removedAt: '2026-12-01T08:00:00Z' },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    root(fixture).querySelector<HTMLButtonElement>('app-removed-orders button.primary')?.click();
    http.expectOne('/api/orders/9/restore').flush(fresh({ id: 9, orderNumber: 2, modelOrService: 'Stare' }));
    fixture.detectChanges();
    http.expectOne(isOrdersList).flush([fresh({ id: 9, orderNumber: 2, modelOrService: 'Stare' })]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(root(fixture).querySelector('.notice')?.textContent).toContain('Przywrócono zamówienie Stare (KLIENT-A).');
    expect(root(fixture).querySelectorAll('tbody tr:not(.print-filler)')).toHaveLength(1);

    root(fixture).querySelector<HTMLButtonElement>('app-removed-orders .actions button')?.click();
    fixture.detectChanges();
    expect(root(fixture).querySelector('app-removed-orders')).toBeNull();
  });
});
