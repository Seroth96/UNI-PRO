import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { EmployeeAttendanceDto, MonthAttendanceDto } from '../../models/api.models';
import { AttendancePage } from './attendance';

const SUMMARY = { presentDays: 2, totalHours: 18, vacationDays: 1, sickLeaveDays: 0, absentDays: 0 };

const ANNA: EmployeeAttendanceDto = {
  id: 7,
  firstName: 'Anna',
  lastName: 'Nowak',
  isActive: true,
  entries: [
    { date: '2026-12-01', status: 'Present', hours: 8, notes: null, startTime: '07:00', endTime: '15:00' },
    { date: '2026-12-02', status: 'Present', hours: 10, notes: null, startTime: null, endTime: null },
    { date: '2026-12-03', status: 'Vacation', hours: null, notes: null, startTime: null, endTime: null },
  ],
  summary: SUMMARY,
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

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  it('pobiera bieżący miesiąc i rysuje wiersze dni z podsumowaniem pod spodem', async () => {
    const fixture = await setup();

    expect(root(fixture).querySelectorAll('.table-wrap tbody tr')).toHaveLength(31);
    expect(root(fixture).querySelectorAll('.table-wrap tbody tr.weekend')).toHaveLength(8);
    expect(root(fixture).querySelector('.print-title')?.textContent).toContain('Lista obecności – grudzień 2026');
    const sums = Array.from(root(fixture).querySelectorAll('.table-wrap tfoot .sum b')).map((cell) => cell.textContent?.trim());
    expect(sums).toEqual(['2', '18', '1', '0']);
  });

  it('dodaje grupę kolumn na każdego pracownika: status, od, do i podpis', async () => {
    const olek = { ...ANNA, id: 8, firstName: 'Olek', lastName: 'Zet', entries: [] };
    const fixture = await setup([ANNA, olek]);

    const groups = Array.from(root(fixture).querySelectorAll('.table-wrap thead .emp-head')).map((cell) => cell.textContent?.trim());
    expect(groups).toEqual(['Nowak Anna', 'Zet Olek']);
    expect(root(fixture).querySelectorAll('.table-wrap thead .head-cols th')).toHaveLength(8);
    expect(Array.from(root(fixture).querySelectorAll('.table-wrap thead .head-cols th')).slice(0, 4).map((cell) => cell.textContent?.trim())).toEqual(['Status', 'Od', 'Do', 'Podpis']);
    expect(root(fixture).querySelectorAll('.table-wrap tbody tr:first-child > *')).toHaveLength(1 + 2 * 4);
    expect(root(fixture).querySelector('.table-wrap tbody tr:first-child .col-day')?.textContent).toContain('wt');
  });

  it('pokazuje godziny rozpoczęcia i zakończenia z wpisu, a podpis zostawia pusty', async () => {
    const fixture = await setup();

    const first = root(fixture).querySelectorAll('.table-wrap tbody tr')[0];
    expect(Array.from(first.querySelectorAll('td.time')).map((cell) => cell.textContent?.trim())).toEqual(['07:00', '15:00']);
    expect(first.querySelector('td.sign')?.textContent?.trim()).toBe('');
  });

  it('dzieli wydruk na arkusze po pięciu pracowników z powtórzoną kolumną dni i tytułem', async () => {
    const many = Array.from({ length: 7 }, (_, index) => ({ ...ANNA, id: index + 1, lastName: 'Pracownik' + index, entries: [] }));
    const fixture = await setup(many);

    const sheets = root(fixture).querySelectorAll('.print-sheet');
    expect(sheets).toHaveLength(2);
    expect(sheets[0].querySelectorAll('.emp-head')).toHaveLength(5);
    expect(sheets[1].querySelectorAll('.emp-head')).toHaveLength(2);
    expect(sheets[1].querySelector('.print-title')?.textContent).toContain('Lista obecności');
    expect(sheets[1].querySelectorAll('tbody tr')).toHaveLength(31);
    expect(sheets[0].querySelector('button')).toBeNull();
  });

  it('wydruk do ręcznego wypełnienia ma puste statusy, godziny i podsumowanie, a zwykły niesie dane', async () => {
    const fixture = await setup();
    const sheetCells = (): string[] =>
      Array.from(root(fixture).querySelectorAll('.print-sheet tbody tr:first-child .cell-text, .print-sheet tbody tr:first-child td.time')).map((cell) => cell.textContent?.trim() ?? '');

    expect(sheetCells()).toEqual(['8', '07:00', '15:00']);

    const checkbox = root(fixture).querySelector<HTMLInputElement>('.print-option input')!;
    checkbox.click();
    fixture.detectChanges();

    expect(root(fixture).querySelector('section.page')?.classList.contains('blank-print')).toBe(true);
    expect(sheetCells()).toEqual(['', '', '']);
    expect(Array.from(root(fixture).querySelectorAll('.print-sheet tfoot .sum b')).map((cell) => cell.textContent?.trim())).toEqual(['', '', '', '']);
    expect(root(fixture).querySelectorAll('.print-sheet thead .head-cols th')[3].textContent?.trim()).toBe('Podpis');
    expect(root(fixture).querySelector('.table-wrap tbody .cell-button')?.textContent?.trim()).toBe('8');
  });

  it('pokazuje krótkie oznaczenia statusów', async () => {
    const fixture = await setup();

    expect(cells(fixture).slice(0, 4).map((cell) => cell.textContent?.trim())).toEqual(['8', '10', 'U', '']);
  });

  it('zapisuje status wybrany w popoverze i odświeża miesiąc', async () => {
    const fixture = await setup();

    cells(fixture)[3].click();
    fixture.detectChanges();
    const choices = Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('app-attendance-popover .choice'));
    choices.find((button) => button.textContent?.includes('L4'))?.click();

    const save = http.expectOne('/api/attendance/7/2026-12-04');
    expect(save.request.method).toBe('PUT');
    expect(save.request.body).toEqual({ status: 'SickLeave', hours: null, notes: null, startTime: null, endTime: null });
    save.flush({ date: '2026-12-04', status: 'SickLeave', hours: null, notes: null, startTime: null, endTime: null });
    http.expectOne(isMonth).flush({ month: '2026-12', employees: [ANNA] });
    fixture.detectChanges();
    expect(root(fixture).querySelector('app-attendance-popover')).toBeNull();
  });

  it('zapisuje obecność z wpisanymi nadgodzinami', async () => {
    const fixture = await setup();

    cells(fixture)[3].click();
    fixture.detectChanges();
    const input = root(fixture).querySelector<HTMLInputElement>('app-attendance-popover input[aria-label="Godziny"]')!;
    input.value = '10,5';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    root(fixture).querySelector<HTMLButtonElement>('app-attendance-popover .choice.st-present')?.click();

    const save = http.expectOne('/api/attendance/7/2026-12-04');
    expect(save.request.body).toEqual({ status: 'Present', hours: 10.5, notes: null, startTime: null, endTime: null });
    save.flush({ date: '2026-12-04', status: 'Present', hours: 10.5, notes: null, startTime: null, endTime: null });
    http.expectOne(isMonth).flush({ month: '2026-12', employees: [ANNA] });
  });

  it('wylicza godziny z pól Od i Do i wysyła godziny rozpoczęcia i zakończenia', async () => {
    const fixture = await setup();

    cells(fixture)[3].click();
    fixture.detectChanges();
    const type = (label: string, value: string): void => {
      const input = root(fixture).querySelector<HTMLInputElement>(`app-attendance-popover input[aria-label="${label}"]`)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    };
    type('Od', '07:00');
    type('Do', '16:30');

    expect(root(fixture).querySelector<HTMLInputElement>('app-attendance-popover input[aria-label="Godziny"]')?.value).toBe('9.5');
    root(fixture).querySelector<HTMLButtonElement>('app-attendance-popover .choice.st-present')?.click();

    const save = http.expectOne('/api/attendance/7/2026-12-04');
    expect(save.request.body).toEqual({ status: 'Present', hours: 9.5, notes: null, startTime: '07:00', endTime: '16:30' });
    save.flush({ date: '2026-12-04', status: 'Present', hours: 9.5, notes: null, startTime: '07:00', endTime: '16:30' });
    http.expectOne(isMonth).flush({ month: '2026-12', employees: [ANNA] });
  });

  it('pozwala ręcznie wpisać nadgodziny mimo podanych godzin pracy', async () => {
    const fixture = await setup();

    cells(fixture)[3].click();
    fixture.detectChanges();
    const set = (label: string, value: string): void => {
      const input = root(fixture).querySelector<HTMLInputElement>(`app-attendance-popover input[aria-label="${label}"]`)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    };
    set('Godziny', '11');
    set('Od', '06:00');
    set('Do', '15:00');
    root(fixture).querySelector<HTMLButtonElement>('app-attendance-popover .choice.st-present')?.click();

    const save = http.expectOne('/api/attendance/7/2026-12-04');
    expect(save.request.body).toEqual({ status: 'Present', hours: 11, notes: null, startTime: '06:00', endTime: '15:00' });
    save.flush({ date: '2026-12-04', status: 'Present', hours: 11, notes: null, startTime: '06:00', endTime: '15:00' });
    http.expectOne(isMonth).flush({ month: '2026-12', employees: [ANNA] });
  });

  it('nie pozwala zapisać końca pracy przed początkiem', async () => {
    const fixture = await setup();

    cells(fixture)[3].click();
    fixture.detectChanges();
    for (const [label, value] of [['Od', '16:00'], ['Do', '08:00']]) {
      const input = root(fixture).querySelector<HTMLInputElement>(`app-attendance-popover input[aria-label="${label}"]`)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }
    fixture.detectChanges();

    expect(root(fixture).querySelector('app-attendance-popover .field-error')?.textContent).toContain('koniec później niż początek');
    expect(root(fixture).querySelector<HTMLButtonElement>('app-attendance-popover .choice.st-present')?.disabled).toBe(true);
  });

  it('wypełnia pola Od i Do z istniejącego wpisu', async () => {
    const fixture = await setup();

    cells(fixture)[0].click();
    fixture.detectChanges();

    expect(root(fixture).querySelector<HTMLInputElement>('app-attendance-popover input[aria-label="Od"]')?.value).toBe('07:00');
    expect(root(fixture).querySelector<HTMLInputElement>('app-attendance-popover input[aria-label="Do"]')?.value).toBe('15:00');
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

  it('nie pozwala zapisać godzin spoza zakresu', async () => {
    const fixture = await setup();

    cells(fixture)[3].click();
    fixture.detectChanges();
    const input = root(fixture).querySelector<HTMLInputElement>('app-attendance-popover input[aria-label="Godziny"]')!;
    input.value = '30';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    expect(root(fixture).querySelector('app-attendance-popover .field-error')).not.toBeNull();
    expect(root(fixture).querySelector<HTMLButtonElement>('app-attendance-popover .choice.st-present')?.disabled).toBe(true);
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

    cells(fixture)[3].click();
    fixture.detectChanges();
    root(fixture).querySelector<HTMLButtonElement>('app-attendance-popover .choice.st-vacation')?.click();
    http.expectOne('/api/attendance/7/2026-12-04').flush(
      { detail: 'Pracownik nie istnieje.' },
      { status: 409, statusText: 'Conflict' },
    );
    fixture.detectChanges();

    expect(root(fixture).querySelector('.error-banner')?.textContent).toContain('Pracownik nie istnieje.');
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
