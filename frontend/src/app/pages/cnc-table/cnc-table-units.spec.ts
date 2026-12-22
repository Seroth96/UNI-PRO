import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { OrderDto } from '../../models/api.models';
import { setUnitPartStatus } from '../../shared/order-units';
import { CNC_DICTIONARY, makeCncOrder, makeUnits } from '../../testing/fixtures';
import { CncTablePage } from './cnc-table';

describe('CncTablePage: sztuki zamówienia', () => {
  let http: HttpTestingController;

  const isOrdersList = (request: { url: string }): boolean => request.url === '/api/orders';
  const multi = (overrides: Partial<OrderDto> = {}): OrderDto => makeUnits(makeCncOrder('WP', { id: 7, orderNumber: 7, quantity: 4, ...overrides }));

  async function setup(orders: readonly OrderDto[]): Promise<ComponentFixture<CncTablePage>> {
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
  const mainRows = (fixture: ComponentFixture<CncTablePage>): HTMLElement[] =>
    Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.unit-row):not(.print-filler)'));
  const toggle = (fixture: ComponentFixture<CncTablePage>, row = 0): HTMLButtonElement | null =>
    mainRows(fixture)[row].querySelector<HTMLButtonElement>('.unit-toggle');
  const unitRows = (fixture: ComponentFixture<CncTablePage>): HTMLElement[] =>
    Array.from(root(fixture).querySelectorAll<HTMLElement>('tr.unit-row:not(.collapsed)'));
  const mainButton = (fixture: ComponentFixture<CncTablePage>, part = 0, row = 0): HTMLButtonElement =>
    mainRows(fixture)[row].querySelectorAll<HTMLButtonElement>('.col-part button')[part];
  const unitButton = (fixture: ComponentFixture<CncTablePage>, unit: number, part = 0): HTMLButtonElement =>
    unitRows(fixture)[unit].querySelectorAll<HTMLButtonElement>('.col-part button')[part];
  const expand = (fixture: ComponentFixture<CncTablePage>): void => {
    toggle(fixture)?.click();
    fixture.detectChanges();
  };

  afterEach(() => http.verify());

  it('pokazuje przycisk rozwijania tylko dla zamówień wielosztukowych', async () => {
    const fixture = await setup([makeCncOrder('WP', { id: 1, quantity: 1 }), multi({ id: 2 })]);

    expect(toggle(fixture, 0)).toBeNull();
    expect(toggle(fixture, 1)).not.toBeNull();
    expect(unitRows(fixture)).toHaveLength(0);
  });

  it('rozwija podwiersze z komórkami dla każdej części i zwija je ponownie', async () => {
    const fixture = await setup([multi()]);

    expand(fixture);

    expect(unitRows(fixture)).toHaveLength(4);
    expect(unitRows(fixture)[3].querySelector('.unit-label')?.textContent?.trim()).toBe('Sztuka 4 z 4');
    expect(unitRows(fixture)[0].querySelectorAll('.col-part')).toHaveLength(8);
    expect(unitRows(fixture)[0].querySelectorAll('.col-part app-status-cell')).toHaveLength(8);
    expect(unitRows(fixture)[0].querySelectorAll('.col-part button[data-status="NotApplicable"]')).toHaveLength(2);

    toggle(fixture)?.click();
    fixture.detectChanges();

    expect(unitRows(fixture)).toHaveLength(0);
  });

  it('pokazuje licznik wykonanych sztuk detalu, np. 2/4, tylko przy częściowym wykonaniu', async () => {
    const order = setUnitPartStatus(setUnitPartStatus(multi(), 1, 1, 'Done'), 2, 1, 'Done');
    const fixture = await setup([order]);

    const counters = Array.from(mainRows(fixture)[0].querySelectorAll('.unit-progress')).map((element) => element.textContent?.trim());

    expect(counters).toEqual(['2/4']);
    expect(mainRows(fixture)[0].querySelector('.unit-progress')?.getAttribute('title')).toBe('Gotowe 2 z 4 sztuk');
  });

  it('klik w sztukę zapisuje ją przez PATCH sztuki i od razu przelicza wiersz główny', async () => {
    const fixture = await setup([multi()]);
    expand(fixture);

    unitButton(fixture, 1).click();
    fixture.detectChanges();

    expect(unitButton(fixture, 1).dataset['status']).toBe('InProgress');
    expect(unitButton(fixture, 0).dataset['status']).toBe('Todo');
    expect(mainButton(fixture).dataset['status']).toBe('InProgress');
    const request = http.expectOne('/api/orders/7/units/2/cutting-parts/1');
    expect(request.request.method).toBe('PATCH');
    expect(request.request.body).toEqual({ status: 'InProgress' });
    request.flush({
      unitNumber: 2,
      cuttingPartId: 1,
      status: 'InProgress',
      main: { cuttingPartId: 1, code: 'Ł', name: 'Łopatki', displayOrder: 1, columnGroup: null, status: 'InProgress', isRemoved: false, doneCount: 0 },
    });
    fixture.detectChanges();

    expect(mainButton(fixture).dataset['status']).toBe('InProgress');
    expect(root(fixture).querySelector('.error-banner')).toBeNull();
  });

  it('cofa zmianę sztuki i pokazuje komunikat, gdy zapis się nie powiedzie', async () => {
    const fixture = await setup([multi()]);
    expand(fixture);

    unitButton(fixture, 2, 1).click();
    fixture.detectChanges();
    http.expectOne('/api/orders/7/units/3/cutting-parts/2').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(unitButton(fixture, 2, 1).dataset['status']).toBe('Todo');
    expect(mainButton(fixture, 1).dataset['status']).toBe('Todo');
    expect(root(fixture).querySelector('.error-banner')?.textContent).toContain('detalu TW dla sztuki 3');
  });

  it('klik w wiersz główny ustawia status wszystkich sztuk', async () => {
    const fixture = await setup([multi()]);
    expand(fixture);

    mainButton(fixture).click();
    fixture.detectChanges();

    expect([0, 1, 2, 3].map((unit) => unitButton(fixture, unit).dataset['status'])).toEqual(Array(4).fill('InProgress'));
    http.expectOne('/api/orders/7/cutting-parts/1').flush({
      cuttingPartId: 1,
      code: 'Ł',
      name: 'Łopatki',
     
      displayOrder: 1,
      columnGroup: null,
      status: 'InProgress',
      isRemoved: false,
      doneCount: 0,
    });
  });

  it('opcja druku rozwiniętych sztuk jest domyślnie wyłączona i przełącza klasę strony', async () => {
    const fixture = await setup([multi()]);
    const page = (): Element | null => root(fixture).querySelector('section.page');
    const checkbox = root(fixture).querySelector<HTMLInputElement>('.print-option input');

    expect(checkbox?.checked).toBe(false);
    expect(page()?.classList.contains('print-units')).toBe(false);

    checkbox?.click();
    fixture.detectChanges();

    expect(page()?.classList.contains('print-units')).toBe(true);
  });

  it('rozwija i zwija wszystkie sztuki jednym przyciskiem', async () => {
    const fixture = await setup([multi({ id: 1 }), multi({ id: 2, orderNumber: 8 })]);
    const button = (): HTMLButtonElement | undefined =>
      Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('.filters button')).find((candidate) => candidate.textContent?.includes('wszystkie sztuki'));

    button()?.click();
    fixture.detectChanges();

    expect(unitRows(fixture)).toHaveLength(8);
    expect(button()?.textContent?.trim()).toBe('Zwiń wszystkie sztuki');
  });

  it('blokuje komórki części sztuki w trakcie wysyłki, a pozostałe sztuki zostawia edytowalne', async () => {
    const order = multi();
    const fixture = await setup([{ ...order, units: order.units.map((unit) => (unit.unitNumber === 2 ? { ...unit, shippingStatus: 'Paid' as const } : unit)) }]);
    expand(fixture);

    expect(unitButton(fixture, 1).disabled).toBe(true);
    expect(unitButton(fixture, 0).disabled).toBe(false);
    expect(mainButton(fixture).disabled).toBe(true);
  });
});
