import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { OrderDto, RemovedOrderDto } from '../../models/api.models';
import { makeOrder } from '../../testing/fixtures';
import { RemovedOrders } from './removed-orders';

describe('RemovedOrders', () => {
  let http: HttpTestingController;

  const removed = (id: number, overrides: Partial<RemovedOrderDto> = {}): RemovedOrderDto => ({
    id,
    orderNumber: id,
    modelOrService: `Model ${id}`,
    fanTypeCode: 'WP',
    company: 'KLIENT-A',
    quantity: 1,
    deadline: '2026-12-15',
    productionMonth: '2026-12',
    removedAt: '2026-12-01T08:30:00Z',
    ...overrides,
  });

  async function setup(list: readonly RemovedOrderDto[] | 'error'): Promise<ComponentFixture<RemovedOrders>> {
    await TestBed.configureTestingModule({
      imports: [RemovedOrders],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);

    const fixture = TestBed.createComponent(RemovedOrders);
    fixture.detectChanges();
    const request = http.expectOne('/api/orders/removed');
    if (list === 'error') {
      request.flush(null, { status: 500, statusText: 'Server Error' });
    } else {
      request.flush(list);
    }
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  const root = (fixture: ComponentFixture<RemovedOrders>): HTMLElement => fixture.nativeElement as HTMLElement;
  const rows = (fixture: ComponentFixture<RemovedOrders>): HTMLElement[] => Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr'));

  afterEach(() => http.verify());

  it('pokazuje usunięte zamówienia z modelem, firmą, miesiącem i datą usunięcia', async () => {
    const fixture = await setup([removed(3, { quantity: 4 }), removed(2, { productionMonth: '2026-11' })]);

    expect(rows(fixture)).toHaveLength(2);
    expect(rows(fixture)[0].textContent).toContain('Model 3');
    expect(rows(fixture)[0].textContent).toContain('(4 szt.)');
    expect(rows(fixture)[0].textContent).toContain('KLIENT-A');
    expect(rows(fixture)[0].textContent).toContain('grudzień 2026');
    expect(rows(fixture)[0].textContent).toMatch(/01\.12\.2026 \d{2}:\d{2}/);
    expect(rows(fixture)[1].textContent).toContain('listopad 2026');
  });

  it('pokazuje komunikat, gdy kosz jest pusty', async () => {
    const fixture = await setup([]);

    expect(root(fixture).querySelector('.empty')?.textContent).toContain('Kosz jest pusty.');
    expect(rows(fixture)).toHaveLength(0);
  });

  it('pokazuje komunikat błędu, gdy nie uda się wczytać listy', async () => {
    const fixture = await setup('error');

    expect(root(fixture).querySelector('.error-banner')?.textContent).toContain('Nie udało się wczytać usuniętych zamówień.');
  });

  it('przywraca zamówienie przez POST, usuwa je z listy i emituje przywrócone dane', async () => {
    const fixture = await setup([removed(5), removed(6)]);
    const restored: OrderDto[] = [];
    fixture.componentInstance.restored.subscribe((order) => restored.push(order));

    rows(fixture)[0].querySelector<HTMLButtonElement>('button.primary')?.click();
    const request = http.expectOne('/api/orders/5/restore');
    expect(request.request.method).toBe('POST');
    request.flush(makeOrder({ id: 5, orderNumber: 5 }));
    fixture.detectChanges();

    expect(restored.map((order) => order.id)).toEqual([5]);
    expect(rows(fixture)).toHaveLength(1);
    expect(rows(fixture)[0].textContent).toContain('Model 6');
  });

  it('pokazuje błąd i zostawia zamówienie na liście, gdy przywrócenie się nie powiedzie', async () => {
    const fixture = await setup([removed(5)]);

    rows(fixture)[0].querySelector<HTMLButtonElement>('button.primary')?.click();
    http.expectOne('/api/orders/5/restore').flush(null, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();

    expect(root(fixture).querySelector('.error-banner')?.textContent).toContain('Nie udało się przywrócić zamówienia Model 5.');
    expect(rows(fixture)).toHaveLength(1);
  });

  it('emituje zamknięcie przyciskiem i klawiszem Escape', async () => {
    const fixture = await setup([]);
    let closed = 0;
    fixture.componentInstance.closed.subscribe(() => closed++);

    root(fixture).querySelector<HTMLButtonElement>('.actions button')?.click();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));

    expect(closed).toBe(2);
  });
});
