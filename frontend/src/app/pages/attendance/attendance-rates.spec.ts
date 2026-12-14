import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { EmployeeDto, EmployeeRateDto } from '../../models/api.models';
import { AttendanceRates } from './attendance-rates';

const ANNA: EmployeeDto = { id: 7, firstName: 'Anna', lastName: 'Nowak', isActive: true, displayOrder: 0 };
const START: EmployeeRateDto = { id: 1, effectiveFrom: '2000-01-01', hourlyRate: 0, hourlyBonusRate: 2 };
const CURRENT: EmployeeRateDto = { id: 2, effectiveFrom: '2026-12-01', hourlyRate: 31.5, hourlyBonusRate: 0 };

describe('AttendanceRates', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<AttendanceRates>;
  let changed: number;

  const root = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const field = (label: string): HTMLInputElement => root().querySelector<HTMLInputElement>(`input[aria-label="${label}"]`)!;
  const type = (label: string, value: string): void => {
    field(label).value = value;
    field(label).dispatchEvent(new Event('input'));
  };
  const button = (label: string): HTMLButtonElement | undefined =>
    Array.from(root().querySelectorAll<HTMLButtonElement>('button')).find((item) => item.textContent?.trim() === label);
  const rows = (): string[][] =>
    Array.from(root().querySelectorAll('tbody tr')).map((row) =>
      Array.from(row.querySelectorAll('td')).map((cell) => cell.textContent?.trim().replace(/\s/g, ' ') ?? ''),
    );

  beforeEach(async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(2026, 11, 15));
    await TestBed.configureTestingModule({
      imports: [AttendanceRates],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AttendanceRates);
    fixture.componentRef.setInput('employee', ANNA);
    changed = 0;
    fixture.componentInstance.changed.subscribe(() => changed++);
    fixture.detectChanges();
    http.expectOne('/api/employees/7/rates').flush([CURRENT, START]);
    fixture.detectChanges();
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  it('pokazuje historię i nie pozwala usunąć wpisu z zablokowanego miesiąca', () => {
    expect(rows()).toEqual([
      ['2026-12-01', '31,50 zł', '0,00 zł', 'Usuń'],
      ['2000-01-01', '0,00 zł', '2,00 zł', ''],
    ]);
  });

  it('dodaje stawkę z przecinkiem, z domyślną premią 2,00, i odświeża listę', () => {
    const chosen = (label: string): string => root().querySelector<HTMLSelectElement>(`select[aria-label="${label}"]`)!.value;
    expect([chosen('Dzień'), chosen('Miesiąc'), chosen('Rok')]).toEqual(['15', '12', '2026']);
    expect(field('Premia/h').value).toBe('2,00');
    type('Stawka/h', '33,25');
    button('Dodaj stawkę')?.click();

    const create = http.expectOne('/api/employees/7/rates');
    expect(create.request.body).toEqual({ effectiveFrom: '2026-12-15', hourlyRate: 33.25, hourlyBonusRate: 2 });
    create.flush({ id: 3, effectiveFrom: '2026-12-15', hourlyRate: 33.25, hourlyBonusRate: 2 });
    http.expectOne('/api/employees/7/rates').flush([CURRENT, START]);
    expect(changed).toBe(1);
  });

  it('nie wysyła błędnej kwoty, a konflikt z serwera pokazuje po polsku', () => {
    type('Stawka/h', '-1');
    button('Dodaj stawkę')?.click();
    fixture.detectChanges();
    expect(root().querySelector('.error-banner')?.textContent).toContain('liczby od 0');

    type('Stawka/h', '10');
    type('Premia/h', '5');
    button('Dodaj stawkę')?.click();
    http.expectOne('/api/employees/7/rates').flush(
      { detail: 'Stawka od tego dnia już istnieje.' },
      { status: 409, statusText: 'Conflict' },
    );
    fixture.detectChanges();

    expect(root().querySelector('.error-banner')?.textContent).toContain('już istnieje');
    expect(changed).toBe(0);
  });

  it('usuwa stawkę po potwierdzeniu', () => {
    button('Usuń')?.click();
    fixture.detectChanges();
    root().querySelector<HTMLButtonElement>('app-confirm-dialog .danger-button')?.click();

    const remove = http.expectOne('/api/employees/7/rates/2');
    expect(remove.request.method).toBe('DELETE');
    remove.flush(null);
    http.expectOne('/api/employees/7/rates').flush([START]);
    expect(changed).toBe(1);
  });
});
