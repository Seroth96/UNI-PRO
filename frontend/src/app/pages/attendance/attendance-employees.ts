import { NgTemplateOutlet } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, output, signal } from '@angular/core';
import { EmployeeDto, EmployeeRequest } from '../../models/api.models';
import { AttendanceService } from '../../services/attendance.service';
import { ConfirmDialog } from '../../shared/confirm-dialog';
import { problemMessage } from '../../shared/problem';
import { AttendanceRates } from './attendance-rates';

@Component({
  selector: 'app-attendance-employees',
  imports: [AttendanceRates, ConfirmDialog, NgTemplateOutlet],
  host: { '(document:keydown.escape)': 'closed.emit()' },
  templateUrl: './attendance-employees.html',
  styleUrl: './attendance-employees.css',
})
export class AttendanceEmployees implements OnInit {
  private readonly service = inject(AttendanceService);

  readonly changed = output<void>();
  readonly closed = output<void>();

  protected readonly employees = signal<readonly EmployeeDto[]>([]);
  protected readonly editing = signal<number | 'new' | null>(null);
  protected readonly firstName = signal('');
  protected readonly lastName = signal('');
  protected readonly isActive = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly pendingDelete = signal<EmployeeDto | null>(null);
  protected readonly ratesOf = signal<EmployeeDto | null>(null);

  ngOnInit(): void {
    this.load();
  }

  protected startAdd(): void {
    this.begin('new', '', '', true);
  }

  protected startEdit(employee: EmployeeDto): void {
    this.begin(employee.id, employee.firstName, employee.lastName, employee.isActive);
  }

  protected cancel(): void {
    this.editing.set(null);
    this.error.set(null);
  }

  protected onText(field: 'firstName' | 'lastName', event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    (field === 'firstName' ? this.firstName : this.lastName).set(value);
  }

  protected onActive(event: Event): void {
    this.isActive.set((event.target as HTMLInputElement).checked);
  }

  protected save(): void {
    const target = this.editing();
    if (target === null || this.busy()) {
      return;
    }
    if (this.firstName().trim() === '' || this.lastName().trim() === '') {
      this.error.set('Imię i nazwisko są wymagane.');
      return;
    }

    const current = this.employees().find((employee) => employee.id === target);
    const request: EmployeeRequest = {
      firstName: this.firstName().trim(),
      lastName: this.lastName().trim(),
      displayOrder: current?.displayOrder ?? Math.max(-1, ...this.employees().map((employee) => employee.displayOrder)) + 1,
      isActive: this.isActive(),
    };
    this.busy.set(true);
    this.error.set(null);
    const call = target === 'new' ? this.service.createEmployee(request) : this.service.updateEmployee(target, request);
    call.subscribe({
      next: () => {
        this.busy.set(false);
        this.editing.set(null);
        this.changed.emit();
        this.load();
      },
      error: (error: HttpErrorResponse) => this.fail(error, 'Nie udało się zapisać pracownika.'),
    });
  }

  protected move(employee: EmployeeDto, delta: -1 | 1): void {
    const ids = this.employees().map((item) => item.id);
    const from = ids.indexOf(employee.id);
    const to = from + delta;
    if (this.busy() || from < 0 || to < 0 || to >= ids.length) {
      return;
    }
    [ids[from], ids[to]] = [ids[to], ids[from]];
    this.busy.set(true);
    this.error.set(null);
    this.service.reorderEmployees(ids).subscribe({
      next: () => {
        this.busy.set(false);
        this.changed.emit();
        this.load();
      },
      error: (error: HttpErrorResponse) => this.fail(error, 'Nie udało się zmienić kolejności.'),
    });
  }

  protected askDelete(employee: EmployeeDto): void {
    this.pendingDelete.set(employee);
  }

  protected confirmDelete(): void {
    const employee = this.pendingDelete();
    if (!employee) {
      return;
    }
    this.busy.set(true);
    this.service.deleteEmployee(employee.id).subscribe({
      next: () => {
        this.busy.set(false);
        this.pendingDelete.set(null);
        this.changed.emit();
        this.load();
      },
      error: (error: HttpErrorResponse) => {
        this.pendingDelete.set(null);
        this.fail(error, 'Nie udało się usunąć pracownika.');
      },
    });
  }

  private begin(target: number | 'new', first: string, last: string, active: boolean): void {
    this.error.set(null);
    this.firstName.set(first);
    this.lastName.set(last);
    this.isActive.set(active);
    this.editing.set(target);
  }

  private load(): void {
    this.service.employees().subscribe({
      next: (employees) => this.employees.set(employees),
      error: (error: HttpErrorResponse) => this.fail(error, 'Nie udało się wczytać pracowników.'),
    });
  }

  private fail(error: HttpErrorResponse, fallback: string): void {
    this.busy.set(false);
    this.error.set(problemMessage(error, fallback));
  }
}
