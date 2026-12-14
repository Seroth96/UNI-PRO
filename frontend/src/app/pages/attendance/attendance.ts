import { HttpErrorResponse } from '@angular/common/http';
import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { AttendanceEntryDto, AttendanceEntryRequest, EmployeeAttendanceDto, MonthAttendanceDto } from '../../models/api.models';
import { AttendanceService } from '../../services/attendance.service';
import { PRINT_EMPLOYEES_PER_PAGE, STATUS_INFO, absenceCode, cellClass, chunk, daysOfMonth, formatHours, shiftMonth } from '../../shared/attendance';
import { ARCHIVE_NOTICE, currentMonth, isArchivedMonth, monthLabel } from '../../shared/date-utils';
import { MonthSelect } from '../../shared/month-select';
import { problemMessage } from '../../shared/problem';
import { usePrintOrientation } from '../../shared/print-page';
import { AttendanceEmployees } from './attendance-employees';
import { AttendancePayroll } from './attendance-payroll';
import { AttendancePopover } from './attendance-popover';

interface AttendanceRow {
  readonly employee: EmployeeAttendanceDto;
  readonly entries: ReadonlyMap<string, AttendanceEntryDto>;
}

interface PopoverState {
  readonly employee: EmployeeAttendanceDto;
  readonly date: string;
  readonly top: number;
  readonly left: number;
}

const POPOVER_WIDTH = 270;
const POPOVER_HEIGHT = 330;

@Component({
  selector: 'app-attendance',
  imports: [AttendancePopover, AttendanceEmployees, AttendancePayroll, MonthSelect, NgTemplateOutlet],
  templateUrl: './attendance.html',
  styleUrl: './attendance.css',
})
export class AttendancePage {
  private readonly service = inject(AttendanceService);

  protected readonly month = signal(currentMonth(new Date()));
  protected readonly data = signal<MonthAttendanceDto | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly popover = signal<PopoverState | null>(null);
  protected readonly busy = signal(false);
  protected readonly managing = signal(false);
  protected readonly payroll = signal(false);
  protected readonly staffPrint = signal(false);

  protected readonly archived = computed(() => isArchivedMonth(this.month()));
  protected readonly archiveNotice = ARCHIVE_NOTICE;
  protected readonly legend = STATUS_INFO;
  protected readonly absenceCode = absenceCode;
  protected readonly cellClass = cellClass;
  protected readonly hoursText = formatHours;
  protected readonly days = computed(() => daysOfMonth(this.month()));
  protected readonly monthName = computed(() => monthLabel(this.month()));
  protected readonly title = computed(() => `Lista obecności – ${this.monthName()}`);
  protected readonly rows = computed<readonly AttendanceRow[]>(() =>
    (this.data()?.employees ?? []).map((employee) => ({
      employee,
      entries: new Map(employee.entries.map((entry) => [entry.date, entry])),
    })),
  );
  protected readonly printSheets = computed(() => chunk(this.rows(), PRINT_EMPLOYEES_PER_PAGE));
  protected readonly popoverDayOff = computed(() => this.days().some((day) => day.date === this.popover()?.date && day.dayOff));
  protected readonly popoverEntry = computed(() => {
    const open = this.popover();
    return open ? this.rows().find((row) => row.employee.id === open.employee.id)?.entries.get(open.date) : undefined;
  });

  constructor() {
    usePrintOrientation('portrait');
    this.load();
  }

  protected shift(delta: number): void {
    this.setMonth(shiftMonth(this.month(), delta));
  }

  protected openCell(employee: EmployeeAttendanceDto, date: string, event: Event): void {
    if (this.archived()) {
      return;
    }

    const rect = (event.currentTarget as HTMLElement).getBoundingClientRect();
    const left = Math.max(4, Math.min(rect.left, window.innerWidth - POPOVER_WIDTH));
    const below = rect.bottom + 4;
    const top = below + POPOVER_HEIGHT > window.innerHeight ? Math.max(4, rect.top - POPOVER_HEIGHT - 4) : below;
    this.error.set(null);
    this.popover.set({ employee, date, top, left });
  }

  protected closePopover(): void {
    this.popover.set(null);
  }

  protected choose(request: AttendanceEntryRequest): void {
    const open = this.popover();
    if (!open) {
      return;
    }
    this.busy.set(true);
    this.service.saveEntry(open.employee.id, open.date, request).subscribe({
      next: () => this.afterChange(),
      error: (error: HttpErrorResponse) => this.fail(error, 'Nie udało się zapisać wpisu.'),
    });
  }

  protected clear(): void {
    const open = this.popover();
    if (!open) {
      return;
    }
    this.busy.set(true);
    this.service.clearEntry(open.employee.id, open.date).subscribe({
      next: () => this.afterChange(),
      error: (error: HttpErrorResponse) => this.fail(error, 'Nie udało się wyczyścić wpisu.'),
    });
  }

  protected reload(): void {
    this.load();
  }

  protected onStaffPrintChange(event: Event): void {
    this.staffPrint.set((event.target as HTMLInputElement).checked);
  }

  protected print(): void {
    window.print();
  }

  protected setMonth(month: string): void {
    this.month.set(month);
    this.popover.set(null);
    this.load();
  }

  private afterChange(): void {
    this.busy.set(false);
    this.popover.set(null);
    this.load();
  }

  private fail(error: HttpErrorResponse, fallback: string): void {
    this.busy.set(false);
    this.popover.set(null);
    this.error.set(problemMessage(error, fallback));
  }

  private load(): void {
    const requested = this.month();
    this.service.month(requested).subscribe({
      next: (data) => {
        if (requested === this.month()) {
          this.data.set(data);
          this.error.set(null);
        }
      },
      error: (error: HttpErrorResponse) => this.error.set(problemMessage(error, 'Nie udało się wczytać listy obecności.')),
    });
  }
}
