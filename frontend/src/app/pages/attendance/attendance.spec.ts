import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { EmployeeAttendanceDto, MonthAttendanceDto } from '../../models/api.models';
import { AttendancePage } from './attendance';

const SUMMARY = { presentDays: 2, totalHours: 18.5, vacationDays: 1, sickLeaveDays: 0, absentDays: 0 };

const ANNA: EmployeeAttendanceDto = {
  id: 7,
  firstName: 'Anna',
  lastName: 'Nowak',
  isActive: true,
  entries: [
    { date: '2026-12-01', status: 'Present', hours: 8, notes: null, startTime: '07:00', endTime: '15:00' },
    { date: '2026-12-02', status: 'Present', hours: 10.5, notes: null, startTime: '06:00', endTime: '16:30' },
    { date: '2026-12-03', status: 'Vacation', hours: null, notes: null, startTime: null, endTime: null },
  ],
  summary: SUMMARY,
  pay: { hourlyRate: 30, hourlyBonusRate: 2, workHours: 18.5, presentDays: 2, vacationDays: 0, vacationHours: 0, sickLeaveDays: 0, basePay: 555, bonusPay: 37, vacationPay: 0, sickLeavePay: 0, total: 592 },
};

describe('AttendancePage', () => {
  let http: HttpTestingController;

  const isMonth = (request: { url: string; params: { get(name: string): string | null } }): boolean =>
    request.url === '/api/attendance' && request.params.get('month') === '2026-12';

  async function setup(employees: readonly EmployeeAttendanceDto[] = [ANNA]): Promise<ComponentFixture<AttendancePage>> {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(2026, 11, 15));
    await TestBed.configureTestingModule({
      imports: [AttendancePage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);

    const fixture = TestBed.createComponent(AttendancePage);
    fixture.detectChanges();
    const response: MonthAttendanceDto = { month: '2026-12', employees };
    http.expectOne(isMonth).flush(response);
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  const root = (fixture: ComponentFixture<AttendancePage>): HTMLElement => fixture.nativeElement as HTMLElement;
  const cells = (fixture: ComponentFixture<AttendancePage>): HTMLButtonElement[] =>
    Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('tbody .cell-button'));
  const texts = (nodes: ArrayLike<Element>): string[] => Array.from(nodes).map((node) => node.textContent?.trim() ?? '');

  const select = (fixture: ComponentFixture<AttendancePage>, label: string, part: 'godzina' | 'minuty'): HTMLSelectElement =>
    root(fixture).querySelector<HTMLSelectElement>(`app-attendance-popover select[aria-label="${label}, ${part}"]`)!;

  const timeOf = (fixture: ComponentFixture<AttendancePage>, label: string): string =>
    `${select(fixture, label, 'godzina').value}:${select(fixture, label, 'minuty').value}`;

  const setTime = (fixture: ComponentFixture<AttendancePage>, label: string, value: string): void => {
    const [hour, minute] = value.split(':');
    for (const [part, chosen] of [['godzina', hour], ['minuty', minute]] as const) {
      const field = select(fixture, label, part);
      field.value = chosen;
      field.dispatchEvent(new Event('change'));
      fixture.detectChanges();
    }
  };

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  it('pobiera bieżący miesiąc i rysuje wiersze dni z podsumowaniem pod spodem', async () => {
    const fixture = await setup();

    expect(root(fixture).querySelectorAll('.table-wrap tbody tr')).toHaveLength(31);
    expect(root(fixture).querySelector('.print-title')?.textContent).toContain('Lista obecności – grudzień 2026');
    expect(texts(root(fixture).querySelectorAll('.table-wrap tfoot .sum b'))).toEqual(['2', '18,5 h', '1', '0']);
  });

  it('szarzeje weekendy i święta oraz podpowiada nazwę święta przy dniu', async () => {
    const fixture = await setup();

    const rows = root(fixture).querySelectorAll('.table-wrap tbody tr');
    expect(root(fixture).querySelectorAll('.table-wrap tbody tr.day-off')).toHaveLength(10);
    expect(rows[23].classList.contains('day-off')).toBe(true);
    expect(rows[23].querySelector('.col-day')?.getAttribute('title')).toBe('Wigilia Bożego Narodzenia');
    expect(rows[24].querySelector('.col-day')?.getAttribute('title')).toContain('Boże Narodzenie');
    expect(rows[0].classList.contains('day-off')).toBe(false);
    expect(root(fixture).querySelectorAll('.print-sheet tbody tr.day-off')).toHaveLength(10);
  });

  it('dodaje na każdego pracownika trzy kolumny: Od, Do i Podpis', async () => {
    const olek = { ...ANNA, id: 8, firstName: 'Olek', lastName: 'Zet', entries: [] };
    const fixture = await setup([ANNA, olek]);

    expect(texts(root(fixture).querySelectorAll('.table-wrap thead .emp-head'))).toEqual(['Nowak Anna', 'Zet Olek']);
    expect(texts(root(fixture).querySelectorAll('.table-wrap thead .head-cols th'))).toEqual(['Od', 'Do', 'Podpis', 'Od', 'Do', 'Podpis']);
    expect(root(fixture).querySelectorAll('.table-wrap tbody tr:first-child > *')).toHaveLength(1 + 2 * 3);
    expect(root(fixture).querySelector('.table-wrap tbody tr:first-child .col-day')?.textContent).toContain('wt');
  });

  it('pokazuje godziny od–do z wpisu, a podpis zostawia pusty', async () => {
    const fixture = await setup();

    const first = root(fixture).querySelectorAll('.table-wrap tbody tr')[0];
    expect(texts(first.querySelectorAll('td.time'))).toEqual(['07:00', '15:00']);
    expect(first.querySelector('td.sign')?.textContent?.trim()).toBe('');
  });

  it('scala komórki Od i Do w jedną z oznaczeniem nieobecności', async () => {
    const fixture = await setup();

    const vacation = root(fixture).querySelectorAll('.table-wrap tbody tr')[2];
    const merged = vacation.querySelector('td.absence');
    expect(merged?.getAttribute('colspan')).toBe('2');
    expect(merged?.textContent?.trim()).toBe('U');
    expect(vacation.querySelectorAll('td.time')).toHaveLength(0);
    expect(vacation.children).toHaveLength(1 + 2);
  });

  it('dzieli wydruk na arkusze po czterech pracowników z powtórzoną kolumną dni i tytułem', async () => {
    const many = Array.from({ length: 7 }, (_, index) => ({ ...ANNA, id: index + 1, lastName: 'Pracownik' + index, entries: [] }));
    const fixture = await setup(many);

    const sheets = root(fixture).querySelectorAll('.print-sheet');
    expect(sheets).toHaveLength(2);
    expect(sheets[0].querySelectorAll('.emp-head')).toHaveLength(4);
    expect(sheets[1].querySelectorAll('.emp-head')).toHaveLength(3);
    expect(sheets[1].querySelector('.print-title')?.textContent).toContain('Lista obecności');
    expect(sheets[1].querySelectorAll('tbody tr')).toHaveLength(31);
    expect(sheets[0].querySelector('button')).toBeNull();
  });

  it('pełny wydruk niesie dane i sumę, a wydruk dla pracowników zostawia puste pola obecności', async () => {
    const fixture = await setup();
    const sheet = (): Element => root(fixture).querySelectorAll('.print-sheet tbody tr')[0];
    const absence = (): Element => root(fixture).querySelectorAll('.print-sheet tbody tr')[2];

    expect(texts(sheet().querySelectorAll('td.time'))).toEqual(['07:00', '15:00']);
    expect(root(fixture).querySelectorAll('.print-sheet tfoot')).toHaveLength(1);
    expect(root(fixture).querySelector('.print-option')?.textContent).toContain('Drukuj dla pracowników');

    root(fixture).querySelector<HTMLInputElement>('.print-option input')!.click();
    fixture.detectChanges();

    expect(root(fixture).querySelector('section.page')?.classList.contains('staff-print')).toBe(true);
    expect(texts(sheet().querySelectorAll('td.time'))).toEqual(['', '']);
    expect(texts(root(fixture).querySelectorAll('.print-sheet tbody tr')[1].querySelectorAll('td.time'))).toEqual(['', '']);
    expect(absence().querySelector('td.absence')?.textContent?.trim()).toBe('U');
    expect(root(fixture).querySelectorAll('.print-sheet tfoot')).toHaveLength(0);
    expect(texts(root(fixture).querySelectorAll('.print-sheet thead .head-cols th'))).toEqual(['Od', 'Do', 'Podpis']);
    expect(texts(root(fixture).querySelectorAll('.table-wrap tbody tr')[0].querySelectorAll('.cell-button'))).toEqual(['07:00', '15:00']);
    expect(root(fixture).querySelectorAll('.table-wrap tfoot')).toHaveLength(1);
  });

  it('pokazuje oznaczenia nieobecności L4, U, N i NU także na wydruku dla pracowników', async () => {
    const entries = (['Vacation', 'SickLeave', 'Absent', 'Excused', 'Present'] as const).map((status, index) => ({
      date: `2026-12-0${index + 1}`,
      status,
      hours: status === 'Present' ? 8 : null,
      notes: null,
      startTime: status === 'Present' ? '07:00' : null,
      endTime: status === 'Present' ? '15:00' : null,
    }));
    const fixture = await setup([{ ...ANNA, entries }]);

    root(fixture).querySelector<HTMLInputElement>('.print-option input')!.click();
    fixture.detectChanges();

    expect(texts(root(fixture).querySelectorAll('.print-sheet td.absence'))).toEqual(['U', 'L4', 'N', 'NU']);
    expect(texts(root(fixture).querySelectorAll('.print-sheet tbody tr')[4].querySelectorAll('td.time'))).toEqual(['', '']);
  });

  it('zapisuje status wybrany w popoverze i odświeża miesiąc', async () => {
    const fixture = await setup();

    cells(fixture)[5].click();
    fixture.detectChanges();
    const choices = Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('app-attendance-popover .choice'));
    choices.find((button) => button.textContent?.includes('L4'))?.click();

    const save = http.expectOne('/api/attendance/7/2026-12-04');
    expect(save.request.method).toBe('PUT');
    expect(save.request.body).toEqual({ status: 'SickLeave', notes: null, startTime: null, endTime: null });
    save.flush({ date: '2026-12-04', status: 'SickLeave', hours: null, notes: null, startTime: null, endTime: null });
    http.expectOne(isMonth).flush({ month: '2026-12', employees: [ANNA] });
    fixture.detectChanges();
    expect(root(fixture).querySelector('app-attendance-popover')).toBeNull();
  });

  it('proponuje domyślne godziny 07:00–15:00 bez ręcznego pola godzin i zapisuje obecność', async () => {
    const fixture = await setup();

    cells(fixture)[5].click();
    fixture.detectChanges();
    const popover = root(fixture).querySelector('app-attendance-popover')!;

    expect(popover.querySelector('input[aria-label="Godziny"]')).toBeNull();
    expect(timeOf(fixture, 'Od')).toBe('07:00');
    expect(timeOf(fixture, 'Do')).toBe('15:00');
    expect(popover.querySelector('.worked')?.textContent).toContain('8 h');
    popover.querySelector<HTMLButtonElement>('.choice.st-present')?.click();

    const save = http.expectOne('/api/attendance/7/2026-12-04');
    expect(save.request.body).toEqual({ status: 'Present', notes: null, startTime: '07:00', endTime: '15:00' });
    save.flush({ date: '2026-12-04', status: 'Present', hours: 8, notes: null, startTime: '07:00', endTime: '15:00' });
    http.expectOne(isMonth).flush({ month: '2026-12', employees: [ANNA] });
  });

  it('wylicza czas pracy z pól Od i Do i wysyła tylko godziny rozpoczęcia i zakończenia', async () => {
    const fixture = await setup();

    cells(fixture)[5].click();
    fixture.detectChanges();
    setTime(fixture, 'Od', '07:00');
    setTime(fixture, 'Do', '15:30');

    expect(root(fixture).querySelector('app-attendance-popover .worked')?.textContent).toContain('8,5 h');
    expect(root(fixture).querySelector('app-attendance-popover .choice.st-present')?.textContent).toContain('8,5 h');
    root(fixture).querySelector<HTMLButtonElement>('app-attendance-popover .choice.st-present')?.click();

    const save = http.expectOne('/api/attendance/7/2026-12-04');
    expect(save.request.body).toEqual({ status: 'Present', notes: null, startTime: '07:00', endTime: '15:30' });
    save.flush({ date: '2026-12-04', status: 'Present', hours: 8.5, notes: null, startTime: '07:00', endTime: '15:30' });
    http.expectOne(isMonth).flush({ month: '2026-12', employees: [ANNA] });
  });

  it('zamienia przycisk Obecny na Zatwierdź po zmianie godzin i z powrotem po ich cofnięciu', async () => {
    const fixture = await setup();

    cells(fixture)[5].click();
    fixture.detectChanges();
    const label = (): string | undefined => root(fixture).querySelector('app-attendance-popover .choice.st-present')?.textContent?.trim();

    expect(label()).toBe('Obecny (8 h)');
    setTime(fixture, 'Do', '16:00');
    expect(label()).toBe('Zatwierdź (9 h)');
    setTime(fixture, 'Do', '15:00');
    expect(label()).toBe('Obecny (8 h)');
  });

  it('porównuje zmianę godzin z zapisanym wpisem', async () => {
    const fixture = await setup();

    cells(fixture)[3].click();
    fixture.detectChanges();
    const label = (): string | undefined => root(fixture).querySelector('app-attendance-popover .choice.st-present')?.textContent?.trim();

    expect(label()).toBe('Obecny (10,5 h)');
    setTime(fixture, 'Od', '07:00');
    expect(label()).toBe('Zatwierdź (9,5 h)');
  });

  it('wybiera czas z list godzin i minut co 5 minut, zachowując nietypowe minuty wpisu', async () => {
    const fixture = await setup([{ ...ANNA, entries: [{ date: '2026-12-01', status: 'Present', hours: 8.02, notes: null, startTime: '07:03', endTime: '15:00' }] }]);

    cells(fixture)[0].click();
    fixture.detectChanges();
    const minutes = Array.from(select(fixture, 'Od', 'minuty').options).map((option) => option.value);

    expect(minutes).toHaveLength(13);
    expect(minutes).toContain('55');
    expect(minutes).toContain('03');
    expect(select(fixture, 'Od', 'godzina').options).toHaveLength(24);
    expect(timeOf(fixture, 'Od')).toBe('07:03');
  });

  it('nie pozwala zapisać końca pracy przed początkiem', async () => {
    const fixture = await setup();

    cells(fixture)[5].click();
    fixture.detectChanges();
    setTime(fixture, 'Od', '16:00');
    setTime(fixture, 'Do', '08:00');

    expect(root(fixture).querySelector('app-attendance-popover .field-error')?.textContent).toContain('późniejsza niż rozpoczęcia');
    expect(root(fixture).querySelector<HTMLButtonElement>('app-attendance-popover .choice.st-present')?.disabled).toBe(true);
    expect(root(fixture).querySelector<HTMLButtonElement>('app-attendance-popover .choice.st-vacation')?.disabled).toBe(false);
  });

  it('wypełnia pola Od i Do z istniejącego wpisu, także po kliknięciu w komórkę Do', async () => {
    const fixture = await setup();

    cells(fixture)[3].click();
    fixture.detectChanges();

    expect(timeOf(fixture, 'Od')).toBe('06:00');
    expect(timeOf(fixture, 'Do')).toBe('16:30');
    expect(root(fixture).querySelector('app-attendance-popover .worked')?.textContent).toContain('10,5 h');
  });

  it('otwiera popover po kliknięciu scalonej komórki nieobecności', async () => {
    const fixture = await setup();

    cells(fixture)[4].click();
    fixture.detectChanges();

    expect(root(fixture).querySelector('app-attendance-popover .title')?.textContent).toContain('2026-12-03');
  });



  it('w weekend i święto pozwala wpisać godziny pracy albo L4', async () => {
    const fixture = await setup();
    const choices = (): string[] => texts(root(fixture).querySelectorAll('app-attendance-popover .choice'));

    cells(fixture)[7].click();
    fixture.detectChanges();

    expect(root(fixture).querySelector('app-attendance-popover .title')?.textContent).toContain('2026-12-05');
    expect(choices()).toEqual(['Obecny (8 h)', 'L4']);
    expect(root(fixture).querySelector('app-attendance-popover .hint')?.textContent).toContain('Weekend lub święto: można wpisać godziny pracy albo L4.');

    cells(fixture)[5].click();
    fixture.detectChanges();

    expect(choices()).toHaveLength(5);
    expect(root(fixture).querySelector('app-attendance-popover .hint')).toBeNull();
  });

  it('czyści wpis dnia', async () => {
    const fixture = await setup();

    cells(fixture)[0].click();
    fixture.detectChanges();
    Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('app-attendance-popover button.link'))
      .find((button) => button.textContent?.includes('Wyczyść'))
      ?.click();

    const clear = http.expectOne('/api/attendance/7/2026-12-01');
    expect(clear.request.method).toBe('DELETE');
    clear.flush(null);
    http.expectOne(isMonth).flush({ month: '2026-12', employees: [ANNA] });
  });

  it('w miesiącu starszym niż 2 miesiące pokazuje pasek archiwum i nie otwiera okienka edycji', async () => {
    const fixture = await setup();
    const year = root(fixture).querySelector<HTMLSelectElement>('app-month-select select[aria-label="Rok"]')!;

    year.value = '2026';
    year.dispatchEvent(new Event('change'));
    const month = root(fixture).querySelector<HTMLSelectElement>('app-month-select select[aria-label="Miesiąc"]')!;
    month.value = '9';
    month.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    http.match((request) => request.url === '/api/attendance').forEach((request) => request.flush({ month: '2026-09', employees: [ANNA] }));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(root(fixture).querySelector('.archive-banner')?.textContent).toContain('Widok archiwalny');
    const buttons = Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('tbody .cell-button'));
    expect(buttons.length).toBeGreaterThan(0);
    expect(buttons.every((button) => button.disabled)).toBe(true);
    buttons[0].click();
    fixture.detectChanges();
    expect(root(fixture).querySelector('app-attendance-popover')).toBeNull();
  });

  it('w miesiącach do 2 miesięcy wstecz zostawia edycję włączoną', async () => {
    const fixture = await setup();

    expect(root(fixture).querySelector('.archive-banner')).toBeNull();
    expect(cells(fixture)[0].disabled).toBe(false);
  });

  it('po zmianie miesiąca pobiera nowy miesiąc', async () => {
    const fixture = await setup([]);

    root(fixture).querySelector<HTMLButtonElement>('button[aria-label="Następny miesiąc"]')?.click();

    http.expectOne((request) => request.url === '/api/attendance' && request.params.get('month') === '2027-01').flush({ month: '2027-01', employees: [] });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root(fixture).querySelectorAll('.table-wrap .emp-head')).toHaveLength(0);
    expect(root(fixture).textContent).toContain('Brak pracowników');
  });

  it('pokazuje błąd serwera po polsku', async () => {
    const fixture = await setup();

    cells(fixture)[5].click();
    fixture.detectChanges();
    root(fixture).querySelector<HTMLButtonElement>('app-attendance-popover .choice.st-vacation')?.click();
    http.expectOne('/api/attendance/7/2026-12-04').flush(
      { detail: 'Pracownik nie istnieje.' },
      { status: 409, statusText: 'Conflict' },
    );
    fixture.detectChanges();

    expect(root(fixture).querySelector('.error-banner')?.textContent).toContain('Pracownik nie istnieje.');
  });

  it('pokazuje wynagrodzenia w oknie spod przycisku, a nie pod tabelą ani na wydruku', async () => {
    const fixture = await setup();

    expect(root(fixture).querySelector('app-attendance-payroll')).toBeNull();
    expect(root(fixture).textContent).not.toContain('zł');

    Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('.toolbar button'))
      .find((button) => button.textContent?.trim() === 'Wynagrodzenia')
      ?.click();
    fixture.detectChanges();

    expect(root(fixture).querySelector('app-attendance-payroll h2')?.textContent).toContain('grudzień 2026');
    expect(root(fixture).querySelector('app-attendance-payroll tbody')?.textContent).toContain('Nowak Anna');
    expect(root(fixture).querySelector('.print-sheets')?.textContent).not.toContain('zł');
  });

  it('otwiera panel pracowników i ładuje listę', async () => {
    const fixture = await setup();

    Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('.toolbar button'))
      .find((button) => button.textContent?.includes('+ Pracownik'))
      ?.click();
    fixture.detectChanges();
    http.expectOne('/api/employees').flush([{ id: 7, firstName: 'Anna', lastName: 'Nowak', isActive: true, displayOrder: 0 }]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(root(fixture).querySelector('app-attendance-employees')?.textContent).toContain('Nowak');
  });
});
