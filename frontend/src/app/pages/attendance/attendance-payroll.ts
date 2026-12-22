import { Component, computed, input, output, signal } from '@angular/core';
import { EmployeeAttendanceDto } from '../../models/api.models';
import { formatDays, formatHours, formatMoney } from '../../shared/attendance';
import { AttendanceRates } from './attendance-rates';

@Component({
  selector: 'app-attendance-payroll',
  imports: [AttendanceRates],
  host: { '(document:keydown.escape)': 'onEscape()' },
  templateUrl: './attendance-payroll.html',
  styleUrl: './attendance-payroll.css',
})
export class AttendancePayroll {
  readonly month = input.required<string>();
  readonly monthName = input.required<string>();
  readonly employees = input.required<readonly EmployeeAttendanceDto[]>();
  readonly changed = output<void>();
  readonly closed = output<void>();

  protected readonly editingId = signal<number | null>(null);
  protected readonly editing = computed(() => this.employees().find((employee) => employee.id === this.editingId()));
  protected readonly firstDay = computed(() => `${this.month()}-01`);
  protected readonly total = computed(
    () => this.employees().reduce((cents, employee) => cents + Math.round(employee.pay.total * 100), 0) / 100,
  );
  protected readonly money = formatMoney;
  protected readonly hoursText = formatHours;
  protected readonly daysText = formatDays;

  protected daysAndHours(days: number, hours: number): string {
    return days === 0 ? '—' : `${formatDays(days)} · ${formatHours(hours)}`;
  }

  protected onEscape(): void {
    if (this.editingId() === null) {
      this.closed.emit();
    } else {
      this.editingId.set(null);
    }
  }
}
