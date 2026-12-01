import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { OrderDto } from '../../models/api.models';
import { setUnitStageStatus } from '../../shared/order-units';
import { DICTIONARY, makeOrder, makeUnits } from '../../testing/fixtures';
import { ProductionTablePage } from './production-table';

describe('ProductionTablePage: sztuki zamówienia', () => {
  let http: HttpTestingController;

  const isOrdersList = (request: { url: string }): boolean => request.url === '/api/orders';
  const multi = (overrides: Partial<OrderDto> = {}): OrderDto => makeUnits(makeOrder({ id: 7, orderNumber: 7, quantity: 3, ...overrides }));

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
  const toggle = (fixture: ComponentFixture<ProductionTablePage>, row = 0): HTMLButtonElement | null =>
    root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.unit-row):not(.print-filler)')[row].querySelector<HTMLButtonElement>('.unit-toggle');
  const unitRows = (fixture: ComponentFixture<ProductionTablePage>): HTMLElement[] =>
    Array.from(root(fixture).querySelectorAll<HTMLElement>('tr.unit-row:not(.collapsed)'));
  const mainButton = (fixture: ComponentFixture<ProductionTablePage>, stage = 0, row = 0): HTMLButtonElement =>
    root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.unit-row):not(.print-filler)')[row].querySelectorAll<HTMLButtonElement>('.col-stage button')[stage];
  const unitButton = (fixture: ComponentFixture<ProductionTablePage>, unit: number, stage = 0): HTMLButtonElement =>
    unitRows(fixture)[unit].querySelectorAll<HTMLButtonElement>('.col-stage button')[stage];
  const expand = (fixture: ComponentFixture<ProductionTablePage>): void => {
    toggle(fixture)?.click();
    fixture.detectChanges();
  };

  afterEach(() => http.verify());

  it('nie pokazuje przycisku rozwijania dla zamówienia z ilością 1', async () => {
    const fixture = await setup([makeOrder({ quantity: 1 })]);

    expect(toggle(fixture)).toBeNull();
    expect(root(fixture).querySelector('.print-option')).not.toBeNull();
    expect(Array.from(root(fixture).querySelectorAll('.filters button')).some((button) => button.textContent?.includes('sztuki'))).toBe(false);
  });

  it('pokazuje przycisk rozwijania tylko dla zamówień wielosztukowych', async () => {
    const fixture = await setup([makeOrder({ id: 1, quantity: 1 }), multi({ id: 2 })]);

    expect(toggle(fixture, 0)).toBeNull();
    expect(toggle(fixture, 1)?.getAttribute('aria-expanded')).toBe('false');
    expect(unitRows(fixture)).toHaveLength(0);
  });

  it('rozwija i zwija podwiersze, po jednym na każdą sztukę', async () => {
    const fixture = await setup([multi()]);

    expand(fixture);

    expect(unitRows(fixture)).toHaveLength(3);
    expect(unitRows(fixture).map((row) => row.querySelector('.unit-label')?.textContent?.trim())).toEqual([
      'Sztuka 1 z 3',
      'Sztuka 2 z 3',
      'Sztuka 3 z 3',
    ]);
    expect(unitRows(fixture)[0].querySelectorAll('.col-stage app-status-cell')).toHaveLength(8);
    expect(toggle(fixture)?.getAttribute('aria-expanded')).toBe('true');

    toggle(fixture)?.click();
    fixture.detectChanges();

    expect(unitRows(fixture)).toHaveLength(0);
  });

  it('rozwija i zwija wszystkie sztuki jednym przyciskiem', async () => {
    const fixture = await setup([multi({ id: 1 }), multi({ id: 2, orderNumber: 8 })]);
    const button = (): HTMLButtonElement | undefined =>
      Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('.filters button')).find((candidate) => candidate.textContent?.includes('wszystkie sztuki'));

    expect(button()?.textContent?.trim()).toBe('Rozwiń wszystkie sztuki');
    button()?.click();
    fixture.detectChanges();

    expect(unitRows(fixture)).toHaveLength(6);
    expect(button()?.textContent?.trim()).toBe('Zwiń wszystkie sztuki');

    button()?.click();
    fixture.detectChanges();

    expect(unitRows(fixture)).toHaveLength(0);
  });

  it('pokazuje licznik wykonanych sztuk tylko dla częściowo wykonanych etapów', async () => {
    const partial = setUnitStageStatus(multi({ id: 1 }), 1, 1, 'Done');
    const allDone = setUnitStageStatus(setUnitStageStatus(setUnitStageStatus(multi({ id: 2, orderNumber: 8 }), 1, 1, 'Done'), 2, 1, 'Done'), 3, 1, 'Done');
    const fixture = await setup([partial, allDone, makeOrder({ id: 3, orderNumber: 9, quantity: 1 })]);

    const counters = (row: number): string[] =>
      Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr:not(.unit-row):not(.print-filler)')[row].querySelectorAll('.unit-progress')).map((element) => element.textContent?.trim() ?? '');

    expect(counters(0)).toEqual(['1/3']);
    expect(counters(1)).toEqual([]);
    expect(counters(2)).toEqual([]);
    expect(root(fixture).querySelector('.unit-progress')?.getAttribute('title')).toBe('Gotowe 1 z 3 sztuk');
  });

  it('klik w sztukę zapisuje ją przez PATCH sztuki i od razu przelicza wiersz główny', async () => {
    const fixture = await setup([multi()]);
    expand(fixture);

    unitButton(fixture, 0).click();
    fixture.detectChanges();

    expect(unitButton(fixture, 0).dataset['status']).toBe('InProgress');
    expect(unitButton(fixture, 1).dataset['status']).toBe('Todo');
    expect(mainButton(fixture).dataset['status']).toBe('InProgress');
    const request = http.expectOne('/api/orders/7/units/1/stages/1');
    expect(request.request.method).toBe('PATCH');
    expect(request.request.body).toEqual({ status: 'InProgress' });
    request.flush({
      unitNumber: 1,
      stageId: 1,
      status: 'InProgress',
      main: { stageId: 1, code: 'W', name: 'Etap W', displayOrder: 1, status: 'InProgress', completedAt: null, doneCount: 0 },
    });
    fixture.detectChanges();

    expect(mainButton(fixture).dataset['status']).toBe('InProgress');
    expect(root(fixture).querySelector('.error-banner')).toBeNull();
  });

  it('po wykonaniu wszystkich sztuk wiersz główny ma status „Done”', async () => {
    const almost = setUnitStageStatus(setUnitStageStatus(multi(), 1, 1, 'Done'), 2, 1, 'Done');
    const fixture = await setup([setUnitStageStatus(almost, 3, 1, 'InProgress')]);
    expand(fixture);

    unitButton(fixture, 2).click();
    fixture.detectChanges();

    expect(unitButton(fixture, 2).dataset['status']).toBe('Done');
    expect(mainButton(fixture).dataset['status']).toBe('Done');
    expect(root(fixture).querySelector('.unit-progress')).toBeNull();
    http.expectOne('/api/orders/7/units/3/stages/1').flush({
      unitNumber: 3,
      stageId: 1,
      status: 'Done',
      main: { stageId: 1, code: 'W', name: 'Etap W', displayOrder: 1, status: 'Done', completedAt: null, doneCount: 3 },
    });
  });

  it('cofa zmianę sztuki i pokazuje komunikat, gdy zapis się nie powiedzie', async () => {
    const fixture = await setup([multi()]);
    expand(fixture);

    unitButton(fixture, 1, 2).click();
    fixture.detectChanges();
    expect(mainButton(fixture, 2).dataset['status']).toBe('InProgress');
    http.expectOne('/api/orders/7/units/2/stages/3').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(unitButton(fixture, 1, 2).dataset['status']).toBe('Todo');
    expect(mainButton(fixture, 2).dataset['status']).toBe('Todo');
    expect(root(fixture).querySelector('.error-banner')?.textContent).toContain('etapu Sp dla sztuki 2');
  });

  it('klik w wiersz główny ustawia status wszystkich sztuk jak dotychczas', async () => {
    const fixture = await setup([multi()]);
    expand(fixture);

    mainButton(fixture).click();
    fixture.detectChanges();

    expect(mainButton(fixture).dataset['status']).toBe('InProgress');
    expect([0, 1, 2].map((unit) => unitButton(fixture, unit).dataset['status'])).toEqual(['InProgress', 'InProgress', 'InProgress']);
    const request = http.expectOne('/api/orders/7/stages/1');
    expect(request.request.body).toEqual({ status: 'InProgress' });
    request.flush({ stageId: 1, code: 'W', name: 'Etap W', displayOrder: 1, status: 'InProgress', completedAt: null, doneCount: 0 });
  });

  it('odświeża licznik po zapisie sztuki zwróconym przez serwer', async () => {
    const fixture = await setup([setUnitStageStatus(multi(), 1, 1, 'InProgress')]);
    expand(fixture);

    unitButton(fixture, 0).click();
    fixture.detectChanges();
    http.expectOne('/api/orders/7/units/1/stages/1').flush({
      unitNumber: 1,
      stageId: 1,
      status: 'Done',
      main: { stageId: 1, code: 'W', name: 'Etap W', displayOrder: 1, status: 'InProgress', completedAt: null, doneCount: 1 },
    });
    fixture.detectChanges();

    expect(root(fixture).querySelector('tbody tr:not(.unit-row) .unit-progress')?.textContent?.trim()).toBe('1/3');
  });

  describe('druk rozwiniętych sztuk', () => {
    it('domyślnie jest wyłączony i nie oznacza strony do druku podwierszy', async () => {
      const fixture = await setup([multi()]);

      const checkbox = root(fixture).querySelector<HTMLInputElement>('.print-option input');
      expect(checkbox?.checked).toBe(false);
      expect(root(fixture).querySelector('.print-option')?.textContent).toContain('Drukuj rozwinięte sztuki');
      expect(root(fixture).querySelector('section.page')?.classList.contains('print-units')).toBe(false);
    });

    it('po zaznaczeniu oznacza stronę klasą wymuszającą druk podwierszy, a po odznaczeniu ją zdejmuje', async () => {
      const fixture = await setup([multi()]);
      const checkbox = root(fixture).querySelector<HTMLInputElement>('.print-option input');

      checkbox?.click();
      fixture.detectChanges();
      expect(root(fixture).querySelector('section.page')?.classList.contains('print-units')).toBe(true);

      checkbox?.click();
      fixture.detectChanges();
      expect(root(fixture).querySelector('section.page')?.classList.contains('print-units')).toBe(false);
    });

    it('na wydruku nie ma znaczka spadku z poprzedniego miesiąca ani znaczka typu, a status wysyłki jest drukowany', async () => {
      await setup([multi()]);

      const styles = Array.from(document.querySelectorAll('style')).map((style) => style.textContent ?? '').join('\n');
      const printCss = styles.slice(styles.indexOf('@media print'));

      expect(printCss).toMatch(/\.carried[\s\S]*?display:\s*none/);
      expect(printCss).toMatch(/\.fan-type[\s\S]*?display:\s*none/);
      expect(printCss).not.toMatch(/\.shipping-badge[^{]*\{[^}]*display:\s*none/);
    });

    it('podwiersze sztuk są zawsze w DOM, a bez rozwinięcia mają klasę collapsed, więc wydruk z opcją obejmuje wszystkie zamówienia', async () => {
      const fixture = await setup([multi()]);
      const checkbox = root(fixture).querySelector<HTMLInputElement>('.print-option input');

      checkbox?.click();
      fixture.detectChanges();

      const rows = Array.from(root(fixture).querySelectorAll<HTMLElement>('tr.unit-row'));
      expect(rows).toHaveLength(3);
      expect(rows.every((row) => row.classList.contains('collapsed'))).toBe(true);
      expect(root(fixture).querySelector('section.page')?.classList.contains('print-units')).toBe(true);
      expect(unitRows(fixture)).toHaveLength(0);
    });

    it('przycisk rozwijania nie jest drukowany, a podwiersze ukrywa reguła druku zależna od klasy strony', async () => {
      const fixture = await setup([multi()]);
      expand(fixture);

      const styles = Array.from(document.querySelectorAll('style')).map((style) => style.textContent ?? '').join('\n');

      expect(unitRows(fixture)).toHaveLength(3);
      expect(styles).toMatch(/@media print[\s\S]*unit-row[\s\S]*display:\s*none/);
      expect(styles).toMatch(/print-units[\s\S]*unit-row[\s\S]*display:\s*table-row/);
    });
  });
});
