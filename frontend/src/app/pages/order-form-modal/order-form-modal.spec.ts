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

  it('używa miesiąca filtra jako miesiąca produkcji nowego zamówienia', async () => {
    const fixture = await setup();

    expect(root(fixture).querySelector('.meta')?.textContent).toContain('listopad 2026');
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
      modelOrService: '  WP-DEMO-100 ',
      fanTypeId: 1,
      company: 'KLIENT-A',
      quantity: 2,
      deadlineDay: 15, deadlineMonth: 12,
      isUrgent: true,
      motorNote: ' D ',
    });

    submit(fixture);

    const request = http.expectOne('/api/orders');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      modelOrService: 'WP-DEMO-100',
      fanTypeId: 1,
      materialId: 1,
      company: 'KLIENT-A',
      quantity: 2,
      deadline: '2026-12-15',
      isUrgent: true,
      motorNote: 'D',
      notes: null,
      productionMonth: '2026-11',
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
      company: 'KLIENT-A',
      deadlineDay: 15, deadlineMonth: 12,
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
      company: 'KLIENT-A',
      deadlineDay: 15, deadlineMonth: 12,
    });

    submit(fixture);
    http
      .expectOne('/api/orders')
      .flush({ errors: { company: ['Firma jest wymagana.'] } }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();

    expect(root(fixture).textContent).toContain('Firma jest wymagana.');
  });

  it('pokazuje błędy z backendu dla notatki do silnika i uwag', async () => {
    const fixture = await setup();
    fixture.componentInstance.form.patchValue({ modelOrService: 'WP', fanTypeId: 1, company: 'KLIENT-A', deadlineDay: 15, deadlineMonth: 12 });

    submit(fixture);
    http.expectOne('/api/orders').flush(
      { errors: { motorNote: ['Notatka do silnika: maksymalnie 300 znaków.'], notes: ['Uwagi: maksymalnie 4000 znaków.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    fixture.detectChanges();

    expect(root(fixture).textContent).toContain('maksymalnie 300 znaków');
    expect(root(fixture).textContent).toContain('maksymalnie 4000 znaków');
  });

  it('pokazuje ogólny komunikat, gdy zapis zamówienia się nie powiedzie', async () => {
    const fixture = await setup();
    fixture.componentInstance.form.patchValue({ modelOrService: 'WP', fanTypeId: 1, company: 'KLIENT-A', deadlineDay: 15, deadlineMonth: 12 });

    submit(fixture);
    http.expectOne('/api/orders').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(root(fixture).querySelector('.form-error')?.textContent).toContain('Nie udało się zapisać zamówienia');
  });

  it('w trybie edycji wczytuje dane i zapisuje zmiany przez PUT bez LP i archiwizacji', async () => {
    const fixture = await setup(makeOrder({ id: 9, company: 'KLIENT-C', motorNote: 'P', orderNumber: 4, materialId: 2, deadline: '2026-12-15' }));

    expect(root(fixture).querySelector('h2')?.textContent).toContain('Edycja zamówienia');
    expect(root(fixture).textContent).not.toContain('Zarchiwizowane');
    expect(fixture.componentInstance.form.controls.company.value).toBe('KLIENT-C');
    expect(fixture.componentInstance.form.controls.deadlineDay.value).toBe(15);
    expect(fixture.componentInstance.form.controls.deadlineMonth.value).toBe(12);

    fixture.componentInstance.form.patchValue({ company: 'NOWA' });
    submit(fixture);

    const request = http.expectOne('/api/orders/9');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toMatchObject({ company: 'NOWA', motorNote: 'P', materialId: 2, deadline: '2026-12-15', productionMonth: '2026-11' });
    expect(request.request.body).not.toHaveProperty('orderNumber');
    expect(request.request.body).not.toHaveProperty('isArchived');
    request.flush(makeOrder({ id: 9 }));
  });

  describe('LP, miesiąc i termin', () => {
    it('pokazuje, że LP nadawane jest automatycznie, i nie ma pola LP ani miesiąca do wpisania', async () => {
      const fixture = await setup();

      expect(root(fixture).querySelector('.meta')?.textContent).toContain('LP: nadawane automatycznie');
      expect(root(fixture).querySelector('.meta')?.textContent).toContain('listopad 2026');
      expect(root(fixture).querySelector('[formcontrolname="orderNumber"]')).toBeNull();
      expect(root(fixture).querySelector('[formcontrolname="productionMonth"]')).toBeNull();
    });

    it('przy edycji pokazuje nadany numer LP tylko do odczytu', async () => {
      const fixture = await setup(makeOrder({ orderNumber: 7 }));

      expect(root(fixture).querySelector('.meta')?.textContent).toContain('LP: 7');
      expect(root(fixture).querySelector('.meta')?.textContent).not.toContain('automatycznie');
    });

    it('termin to dzień i miesiąc, a miesiąc domyślnie jest miesiącem tabeli', async () => {
      const fixture = await setup();

      expect(root(fixture).querySelector('input[type="date"]')).toBeNull();
      expect(fixture.componentInstance.form.controls.deadlineMonth.value).toBe(11);
      expect(root(fixture).querySelectorAll('select[formcontrolname="deadlineMonth"] option')).toHaveLength(12);
    });

    it('dopisuje rok terminu z miesiąca tabeli, a wcześniejszy miesiąc przenosi na następny rok', async () => {
      const fixture = await setup();
      fixture.componentInstance.form.patchValue({ modelOrService: 'WP', fanTypeId: 1, company: 'KLIENT-A', deadlineDay: 5, deadlineMonth: 1 });

      submit(fixture);

      const request = http.expectOne('/api/orders');
      expect(request.request.body).toMatchObject({ deadline: '2027-01-05', productionMonth: '2026-11' });
      request.flush(makeOrder({ id: 5 }));
    });

    it('podpowiada, gdy termin przypada w następnym roku', async () => {
      const fixture = await setup();
      fixture.componentInstance.form.patchValue({ deadlineDay: 5, deadlineMonth: 1 });
      fixture.detectChanges();

      expect(root(fixture).querySelector('.hint')?.textContent).toContain('2027');
    });

    it('odrzuca dzień, który nie istnieje w wybranym miesiącu', async () => {
      const fixture = await setup();
      fixture.componentInstance.form.patchValue({ modelOrService: 'WP', fanTypeId: 1, company: 'KLIENT-A', deadlineDay: 31, deadlineMonth: 11 });

      submit(fixture);

      expect(root(fixture).textContent).toContain('Taki dzień nie istnieje w wybranym miesiącu.');
      http.expectNone('/api/orders');
    });

    it('wymaga dnia terminu', async () => {
      const fixture = await setup();
      fixture.componentInstance.form.patchValue({ modelOrService: 'WP', fanTypeId: 1, company: 'KLIENT-A' });

      submit(fixture);

      expect(root(fixture).textContent).toContain('To pole jest wymagane.');
      http.expectNone('/api/orders');
    });

    it('przy edycji bez zmiany dnia i miesiąca zachowuje oryginalną datę, także z innego roku', async () => {
      const fixture = await setup(makeOrder({ id: 3, deadline: '2099-12-31' }));

      submit(fixture);

      const request = http.expectOne('/api/orders/3');
      expect(request.request.body).toMatchObject({ deadline: '2099-12-31' });
      request.flush(makeOrder({ id: 3 }));
    });

    it('przy edycji używa miesiąca produkcji zamówienia, a nie miesiąca filtra', async () => {
      const fixture = await setup(makeOrder({ id: 4, productionMonth: '2026-10', deadline: '2026-10-20' }));
      fixture.componentInstance.form.patchValue({ deadlineDay: 25 });

      submit(fixture);

      const request = http.expectOne('/api/orders/4');
      expect(request.request.body).toMatchObject({ productionMonth: '2026-10', deadline: '2026-10-25' });
      request.flush(makeOrder({ id: 4 }));
    });
  });

  it('emituje zamknięcie po anulowaniu', async () => {
    const fixture = await setup();
    let closed = 0;
    fixture.componentInstance.closed.subscribe(() => closed++);

    root(fixture).querySelector<HTMLButtonElement>('button.secondary')?.click();

    expect(closed).toBe(1);
  });
});
