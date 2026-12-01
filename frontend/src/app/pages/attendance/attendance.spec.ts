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
    { date: '2026-12-01', status: 'Present', hours: 8, notes: null },
    { date: '2026-12-02', status: 'Present', hours: 10, notes: null },
    { date: '2026-12-03', status: 'Vacation', hours: null, notes: null },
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

  it('pobiera bieżący miesiąc i rysuje kolumny dni z podsumowaniem', async () => {
    const fixture = await setup();

    expect(root(fixture).querySelectorAll('thead .col-day')).toHaveLength(31);
    expect(root(fixture).querySelectorAll('thead .col-day.weekend')).toHaveLength(8);
    expect(root(fixture).querySelector('.print-title')?.textContent).toContain('Lista obecności');
    const sums = Array.from(root(fixture).querySelectorAll('tbody td.sum')).map((cell) => cell.textContent?.trim());
    expect(sums).toEqual(['2', '18', '1', '0']);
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
    expect(save.request.body).toEqual({ status: 'SickLeave', hours: null, notes: null });
    save.flush({ date: '2026-12-04', status: 'SickLeave', hours: null, notes: null });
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
    expect(save.request.body).toEqual({ status: 'Present', hours: 10.5, notes: null });
    save.flush({ date: '2026-12-04', status: 'Present', hours: 10.5, notes: null });
    http.expectOne(isMonth).flush({ month: '2026-12', employees: [ANNA] });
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
    expect(root(fixture).querySelectorAll('thead .col-day')).toHaveLength(31);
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
