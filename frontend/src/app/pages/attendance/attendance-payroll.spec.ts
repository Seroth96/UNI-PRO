import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { EmployeeAttendanceDto } from '../../models/api.models';
import { AttendancePayroll } from './attendance-payroll';

const employee = (id: number, lastName: string, total: number): EmployeeAttendanceDto => ({
  id,
  firstName: 'Test',
  lastName,
  isActive: true,
  entries: [],
  summary: { presentDays: 0, totalHours: 0, vacationDays: 0, sickLeaveDays: 0, absentDays: 0 },
  pay: { hourlyRate: 30, hourlyBonusRate: 2, workHours: 8, presentDays: 1, vacationDays: 0, vacationHours: 0, sickLeaveDays: 0, basePay: total, bonusPay: 0, vacationPay: 0, sickLeavePay: 0, total },
});

describe('AttendancePayroll', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<AttendancePayroll>;
  let changed: number;
  let closed: number;

  const root = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const texts = (selector: string): string[] =>
    Array.from(root().querySelectorAll(selector)).map((node) => node.textContent?.trim().replace(/\s/g, ' ') ?? '');
  const button = (label: string): HTMLButtonElement | undefined =>
    Array.from(root().querySelectorAll<HTMLButtonElement>('button')).find((item) => item.textContent?.trim() === label);
  const list = (label: string): HTMLSelectElement => root().querySelector<HTMLSelectElement>(`select[aria-label="${label}"]`)!;
  const escape = (): void => {
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AttendancePayroll],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AttendancePayroll);
    fixture.componentRef.setInput('month', '2026-11');
    fixture.componentRef.setInput('monthName', 'listopad 2026');
    fixture.componentRef.setInput('employees', [employee(7, 'Alfa', 0.1), employee(8, 'Beta', 0.2)]);
    changed = 0;
    closed = 0;
    fixture.componentInstance.changed.subscribe(() => changed++);
    fixture.componentInstance.closed.subscribe(() => closed++);
    fixture.detectChanges();
  });

  afterEach(() => http.verify());

  it('pokazuje kolumny, pracowników i łączną sumę do wypłaty', () => {
    expect(texts('thead th')).toEqual(['Pracownik', 'Godziny pracy', 'Stawka/h', 'Premia/h', 'Podstawa', 'Premia', 'Urlop', 'L4 (80%) ⓘ', 'Suma', 'Akcje']);
    expect(texts('tbody tr:first-child > *')).toEqual(['Alfa Test', '8 h · 1 dzień', '30,00 zł', '2,00 zł', '0,10 zł', '0,00 zł', '0,00 zł —', '0,00 zł —', '0,10 zł', 'Edytuj']);
    expect(texts('tfoot tr > *')).toEqual(['Razem do wypłaty', '0,30 zł', '']);
  });

  it('pokazuje dni i godziny pracy, urlopu i L4 z polską odmianą dni', () => {
    const paid = employee(9, 'Gamma', 1000);
    fixture.componentRef.setInput('employees', [
      {
        ...paid,
        pay: { ...paid.pay, workHours: 160, presentDays: 20, vacationDays: 1, vacationHours: 8, vacationPay: 240, sickLeaveDays: 5, sickLeavePay: 960, total: 1000 },
      },
    ]);
    fixture.detectChanges();

    expect(texts('tbody tr:first-child > *').slice(1, 9)).toEqual([
      '160 h · 20 dni', '30,00 zł', '2,00 zł', '1000,00 zł', '0,00 zł', '240,00 zł 1 dzień · 8 h', '960,00 zł 5 dni', '1000,00 zł',
    ]);
  });

  it('odmienia dni L4 i opisuje wzór w podpowiedzi oraz notatce', () => {
    const paid = employee(9, 'Gamma', 1000);
    const withDays = (days: number) => [{ ...paid, pay: { ...paid.pay, sickLeaveDays: days, sickLeavePay: days * 134.4 } }];
    const sickCell = (): string | undefined => texts('tbody tr:first-child > *')[7];

    fixture.componentRef.setInput('employees', withDays(1));
    fixture.detectChanges();
    expect(sickCell()).toContain('1 dzień');

    fixture.componentRef.setInput('employees', withDays(31));
    fixture.detectChanges();
    expect(sickCell()).toContain('31 dni');

    const hint = fixture.nativeElement.querySelector('thead .info')?.getAttribute('title');
    expect(hint).toContain('168 h');
    expect(hint).toContain('33');
    expect(fixture.nativeElement.querySelector('.pay-note')?.textContent).toContain('L4 liczone jest za każdy dzień kalendarzowy (z weekendami i świętami): 1/30 średniego etatu (168 h) × 80% stawki, bez premii.');
  });

  it('otwiera okienko stawek z datą na 1. dzień oglądanego miesiąca i zgłasza zmianę po dodaniu', () => {
    button('Edytuj')?.click();
    fixture.detectChanges();
    http.expectOne('/api/employees/7/rates').flush([]);
    fixture.detectChanges();

    expect([list('Dzień').value, list('Miesiąc').value, list('Rok').value]).toEqual(['1', '11', '2026']);
    const rate = root().querySelector<HTMLInputElement>('input[aria-label="Stawka/h"]')!;
    rate.value = '31';
    rate.dispatchEvent(new Event('input'));
    button('Dodaj stawkę')?.click();
    const create = http.expectOne('/api/employees/7/rates');
    expect(create.request.body).toEqual({ effectiveFrom: '2026-11-01', hourlyRate: 31, hourlyBonusRate: 2 });
    create.flush({ id: 1, effectiveFrom: '2026-11-01', hourlyRate: 31, hourlyBonusRate: 2 });
    http.expectOne('/api/employees/7/rates').flush([]);
    expect(changed).toBe(1);

    button('Wróć do wynagrodzeń')?.click();
    fixture.detectChanges();
    expect(root().querySelector('app-attendance-rates')).toBeNull();
    expect(closed).toBe(0);
  });

  it('Escape zamyka najpierw okienko stawek, potem wynagrodzenia', () => {
    button('Edytuj')?.click();
    fixture.detectChanges();
    http.expectOne('/api/employees/7/rates').flush([]);

    escape();
    expect(root().querySelector('app-attendance-rates')).toBeNull();
    expect(closed).toBe(0);
    escape();
    expect(closed).toBe(1);
  });
});
