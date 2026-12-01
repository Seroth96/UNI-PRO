import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { EmployeeDto } from '../../models/api.models';
import { AttendanceEmployees } from './attendance-employees';

const ANNA: EmployeeDto = { id: 7, firstName: 'Anna', lastName: 'Nowak', isActive: true, displayOrder: 3 };

describe('AttendanceEmployees', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<AttendanceEmployees>;
  let changed: number;

  const root = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const button = (label: string): HTMLButtonElement | undefined =>
    Array.from(root().querySelectorAll<HTMLButtonElement>('button')).find((item) => item.textContent?.includes(label));

  const type = (label: string, value: string): void => {
    const input = root().querySelector<HTMLInputElement>(`input[aria-label="${label}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AttendanceEmployees],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AttendanceEmployees);
    changed = 0;
    fixture.componentInstance.changed.subscribe(() => changed++);
    fixture.detectChanges();
    http.expectOne('/api/employees').flush([ANNA]);
    fixture.detectChanges();
  });

  afterEach(() => http.verify());

  it('dodaje pracownika i odświeża listę', () => {
    button('+ Dodaj pracownika')?.click();
    fixture.detectChanges();
    type('Imię', ' Jan ');
    type('Nazwisko', 'Kowalski');
    fixture.detectChanges();
    button('Zapisz')?.click();

    const create = http.expectOne('/api/employees');
    expect(create.request.method).toBe('POST');
    expect(create.request.body).toEqual({ firstName: 'Jan', lastName: 'Kowalski', displayOrder: 4, isActive: true });
    create.flush({ id: 8, firstName: 'Jan', lastName: 'Kowalski', isActive: true, displayOrder: 0 });
    http.expectOne('/api/employees').flush([ANNA]);
    expect(changed).toBe(1);
  });

  it('wymaga imienia i nazwiska', () => {
    button('+ Dodaj pracownika')?.click();
    fixture.detectChanges();
    button('Zapisz')?.click();
    fixture.detectChanges();

    expect(root().querySelector('.error-banner')?.textContent).toContain('wymagane');
  });

  it('dezaktywuje pracownika przy edycji i zachowuje kolejność', () => {
    button('Edytuj')?.click();
    fixture.detectChanges();
    const active = root().querySelector<HTMLInputElement>('input[aria-label="Aktywny"]')!;
    active.checked = false;
    active.dispatchEvent(new Event('change'));
    button('Zapisz')?.click();

    const update = http.expectOne('/api/employees/7');
    expect(update.request.method).toBe('PUT');
    expect(update.request.body).toEqual({ firstName: 'Anna', lastName: 'Nowak', displayOrder: 3, isActive: false });
    update.flush({ ...ANNA, isActive: false });
    http.expectOne('/api/employees').flush([{ ...ANNA, isActive: false }]);
  });

  it('zmienia kolejność pracowników strzałkami i odświeża listę', () => {
    const olek: EmployeeDto = { id: 8, firstName: 'Olek', lastName: 'Zet', isActive: true, displayOrder: 4 };
    fixture.componentInstance['employees'].set([ANNA, olek]);
    fixture.detectChanges();
    const arrows = (label: string): HTMLButtonElement[] => Array.from(root().querySelectorAll<HTMLButtonElement>(`button[aria-label="${label}"]`));

    expect(arrows('W górę')[0].disabled).toBe(true);
    expect(arrows('W dół')[1].disabled).toBe(true);
    arrows('W górę')[1].click();

    const reorder = http.expectOne('/api/employees/order');
    expect(reorder.request.method).toBe('PUT');
    expect(reorder.request.body).toEqual({ ids: [8, 7] });
    reorder.flush(null);
    http.expectOne('/api/employees').flush([olek, ANNA]);
    fixture.detectChanges();
    expect(changed).toBe(1);
    expect(Array.from(root().querySelectorAll('tbody td:nth-child(3)')).map((cell) => cell.textContent?.trim())).toEqual(['Zet', 'Nowak']);
  });

  it('usuwa pracownika po potwierdzeniu', () => {
    button('Usuń')?.click();
    fixture.detectChanges();
    root().querySelector<HTMLButtonElement>('app-confirm-dialog .danger-button')?.click();

    const remove = http.expectOne('/api/employees/7');
    expect(remove.request.method).toBe('DELETE');
    remove.flush(null);
    http.expectOne('/api/employees').flush([]);
    expect(changed).toBe(1);
  });
});
