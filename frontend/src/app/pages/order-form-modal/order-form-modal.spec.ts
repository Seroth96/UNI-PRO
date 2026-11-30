import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { OrderDto } from '../../models/api.models';
import { DICTIONARY, makeOrder } from '../../testing/fixtures';
import { OrderFormModal } from './order-form-modal';

describe('OrderFormModal', () => {
  let http: HttpTestingController;

  async function setup(order: OrderDto | null = null): Promise<ComponentFixture<OrderFormModal>> {
    await TestBed.configureTestingModule({
      imports: [OrderFormModal],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);

    const fixture = TestBed.createComponent(OrderFormModal);
    fixture.componentRef.setInput('order', order);
    fixture.componentRef.setInput('fanTypes', DICTIONARY.fanTypes);
    fixture.componentRef.setInput('materials', DICTIONARY.materials);
    fixture.componentRef.setInput('defaultMonth', '2026-11');
    fixture.detectChanges();
    return fixture;
  }

  const root = (fixture: ComponentFixture<OrderFormModal>): HTMLElement => fixture.nativeElement as HTMLElement;

  const submit = (fixture: ComponentFixture<OrderFormModal>): void => {
    root(fixture).querySelector<HTMLButtonElement>('button[type="submit"]')?.click();
    fixture.detectChanges();
  };

  afterEach(() => http.verify());

  it('podpowiada bieżący miesiąc filtra przy nowym zamówieniu', async () => {
    const fixture = await setup();

    expect(fixture.componentInstance.form.controls.productionMonth.value).toBe('2026-11');
    expect(root(fixture).querySelector('h2')?.textContent).toContain('Nowe zamówienie');
    expect(root(fixture).textContent).not.toContain('Zarchiwizowane');
  });

  it('domyślnie wybiera stal czarną i pokazuje wszystkie materiały po polsku', async () => {
    const fixture = await setup();

    expect(fixture.componentInstance.form.controls.materialId.value).toBe(1);
    const options = Array.from(root(fixture).querySelectorAll('select[formcontrolname="materialId"] option')).map((option) =>
      option.textContent?.trim(),
    );
    expect(options).toEqual(['Wybierz materiał', 'Stal czarna', 'Stal nierdzewna 304', 'Stal kwasoodporna 316']);
  });

  it('przy edycji pokazuje usunięty typ i materiał zamówienia jako nieaktywne opcje oznaczone „usunięty”', async () => {
    const fixture = await setup(
      makeOrder({ fanTypeId: 8, fanTypeCode: 'STARY', fanTypeRemoved: true, materialId: 9, materialName: 'Stary materiał', materialRemoved: true }),
    );

    const options = (control: string): HTMLOptionElement[] =>
      Array.from(root(fixture).querySelectorAll<HTMLOptionElement>(`select[formcontrolname="${control}"] option`));
    const removedType = options('fanTypeId').find((option) => option.textContent?.includes('usunięty'));
    const removedMaterial = options('materialId').find((option) => option.textContent?.includes('usunięty'));

    expect(removedType?.textContent?.trim()).toBe('STARY (usunięty)');
    expect(removedType?.disabled).toBe(true);
    expect(removedMaterial?.textContent?.trim()).toBe('Stary materiał (usunięty)');
    expect(removedMaterial?.disabled).toBe(true);
    expect(fixture.componentInstance.form.controls.fanTypeId.value).toBe(8);
    expect(fixture.componentInstance.form.controls.materialId.value).toBe(9);
  });

  it('nie pokazuje opcji „usunięty”, gdy zamówienie używa aktywnych pozycji słownika', async () => {
    const fixture = await setup(makeOrder());

    expect(root(fixture).textContent).not.toContain('usunięty');
  });

  it('pokazuje typy wentylatorów z nowymi nazwami, w tym transportowy', async () => {
    const fixture = await setup();

    const options = Array.from(root(fixture).querySelectorAll('select[formcontrolname="fanTypeId"] option')).map((option) =>
      option.textContent?.trim(),
    );
    expect(options).toContain('WP – Wentylator promieniowy');
    expect(options).toContain('WPM – Wentylator promieniowy modułowy do zabudowy');
    expect(options).toContain('WT – Wentylator transportowy');
  });

  it('nie wysyła pustego formularza i pokazuje polskie komunikaty walidacji', async () => {
    const fixture = await setup();

    submit(fixture);

    const messages = Array.from(root(fixture).querySelectorAll('.field-error')).map((element) => element.textContent?.trim());
    expect(messages).toContain('To pole jest wymagane.');
    expect(messages.length).toBeGreaterThanOrEqual(4);
    http.expectNone('/api/orders');
  });

  it('odrzuca ilość mniejszą niż 1', async () => {
    const fixture = await setup();
    fixture.componentInstance.form.patchValue({ quantity: 0 });

    submit(fixture);

    expect(root(fixture).textContent).toContain('Ilość musi być większa lub równa 1.');
    http.expectNone('/api/orders');
  });

  it('wysyła poprawne zamówienie przez POST i emituje zapisane dane', async () => {
    const fixture = await setup();
    const saved: OrderDto[] = [];
    fixture.componentInstance.saved.subscribe((order) => saved.push(order));
    fixture.componentInstance.form.patchValue({
      modelOrService: '  WP256/401RD90 ',
      fanTypeId: 1,
      company: 'BECZ',
      quantity: 2,
      deadline: '2026-12-15',
      isUrgent: true,
      motorNote: ' D ',
    });

    submit(fixture);

    const request = http.expectOne('/api/orders');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      orderNumber: null,
      modelOrService: 'WP256/401RD90',
      fanTypeId: 1,
      materialId: 1,
      company: 'BECZ',
      quantity: 2,
      deadline: '2026-12-15',
      isUrgent: true,
      motorNote: 'D',
      notes: null,
      productionMonth: '2026-11',
      isArchived: false,
    });
    request.flush(makeOrder({ id: 5 }));
    expect(saved.map((order) => order.id)).toEqual([5]);
  });

  it('wysyła wybrany materiał', async () => {
    const fixture = await setup();
    fixture.componentInstance.form.patchValue({
      modelOrService: 'WP',
      fanTypeId: 1,
      materialId: 3,
      company: 'BECZ',
      deadline: '2026-12-15',
    });

    submit(fixture);

    const request = http.expectOne('/api/orders');
    expect(request.request.body).toMatchObject({ materialId: 3 });
    request.flush(makeOrder({ id: 6, materialId: 3, materialCode: '316', materialName: 'Stal kwasoodporna 316' }));
  });

  it('pokazuje komunikaty walidacji z backendu przy odpowiedzi 400', async () => {
    const fixture = await setup();
    fixture.componentInstance.form.patchValue({
      modelOrService: 'WP',
      fanTypeId: 1,
      company: 'BECZ',
      deadline: '2026-12-15',
    });

    submit(fixture);
    http
      .expectOne('/api/orders')
      .flush({ errors: { company: ['Firma jest wymagana.'] } }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();

    expect(root(fixture).textContent).toContain('Firma jest wymagana.');
  });

  it('pokazuje ogólny komunikat, gdy zapis zamówienia się nie powiedzie', async () => {
    const fixture = await setup();
    fixture.componentInstance.form.patchValue({ modelOrService: 'WP', fanTypeId: 1, company: 'BECZ', deadline: '2026-12-15' });

    submit(fixture);
    http.expectOne('/api/orders').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(root(fixture).querySelector('.form-error')?.textContent).toContain('Nie udało się zapisać zamówienia');
  });

  it('w trybie edycji wczytuje dane i zapisuje zmiany przez PUT, razem z archiwizacją', async () => {
    const fixture = await setup(makeOrder({ id: 9, company: 'PIECO', motorNote: 'P', orderNumber: 4, materialId: 2 }));

    expect(root(fixture).querySelector('h2')?.textContent).toContain('Edycja zamówienia');
    expect(root(fixture).textContent).toContain('Zarchiwizowane');
    expect(fixture.componentInstance.form.controls.company.value).toBe('PIECO');

    fixture.componentInstance.form.patchValue({ isArchived: true });
    submit(fixture);

    const request = http.expectOne('/api/orders/9');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toMatchObject({ orderNumber: 4, company: 'PIECO', motorNote: 'P', materialId: 2, isArchived: true });
    request.flush(makeOrder({ id: 9 }));
  });

  it('emituje zamknięcie po anulowaniu', async () => {
    const fixture = await setup();
    let closed = 0;
    fixture.componentInstance.closed.subscribe(() => closed++);

    root(fixture).querySelector<HTMLButtonElement>('button.secondary')?.click();

    expect(closed).toBe(1);
  });
});
