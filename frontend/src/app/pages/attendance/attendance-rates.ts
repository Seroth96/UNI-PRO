import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { EmployeeDto, EmployeeRateDto } from '../../models/api.models';
import { AttendanceService } from '../../services/attendance.service';
import { formatAmount, formatMoney, parseAmount } from '../../shared/attendance';
import { ConfirmDialog } from '../../shared/confirm-dialog';
import { DateSelect } from '../../shared/date-select';
import { isArchivedMonth } from '../../shared/date-utils';
import { problemMessage } from '../../shared/problem';

const DEFAULT_BONUS = formatAmount(2);

@Component({
  selector: 'app-attendance-rates',
  imports: [ConfirmDialog, DateSelect],
  templateUrl: './attendance-rates.html',
  styleUrl: './attendance-rates.css',
})
export class AttendanceRates implements OnInit {
  private readonly service = inject(AttendanceService);

  readonly employee = input.required<Pick<EmployeeDto, 'id' | 'firstName' | 'lastName'>>();
  readonly defaultFrom = input.required<string>();
  readonly changed = output<void>();
  readonly closed = output<void>();

  protected readonly rates = signal<readonly EmployeeRateDto[]>([]);
  protected readonly from = signal('');
  protected readonly editing = signal<EmployeeRateDto | null>(null);
  protected readonly hourly = signal('');
  protected readonly bonus = signal(DEFAULT_BONUS);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly pendingDelete = signal<EmployeeRateDto | null>(null);
  protected readonly money = formatMoney;

  ngOnInit(): void {
    this.resetForm();
    this.load();
  }

  protected locked(rate: EmployeeRateDto): boolean {
    return isArchivedMonth(rate.effectiveFrom.slice(0, 7));
  }

  protected onInput(field: 'hourly' | 'bonus', event: Event): void {
    this[field].set((event.target as HTMLInputElement).value);
  }

  protected startEdit(rate: EmployeeRateDto): void {
    this.editing.set(rate);
    this.error.set(null);
    this.from.set(rate.effectiveFrom);
    this.hourly.set(formatAmount(rate.hourlyRate));
    this.bonus.set(formatAmount(rate.hourlyBonusRate));
  }

  protected cancelEdit(): void {
    this.error.set(null);
    this.resetForm();
  }

  protected save(): void {
    if (this.busy()) {
      return;
    }
    const hourlyRate = parseAmount(this.hourly());
    const hourlyBonusRate = parseAmount(this.bonus());
    if (hourlyRate === null || hourlyBonusRate === null) {
      this.error.set('Podaj stawkę i premię jako liczby od 0, najwyżej z dwoma miejscami po przecinku.');
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    const request = { effectiveFrom: this.from(), hourlyRate, hourlyBonusRate };
    const edited = this.editing();
    const call = edited
      ? this.service.updateRate(this.employee().id, edited.id, request)
      : this.service.addRate(this.employee().id, request);
    call.subscribe({
      next: () => {
        this.resetForm();
        this.afterChange();
      },
      error: (error: HttpErrorResponse) => this.fail(error, edited ? 'Nie udało się zapisać stawki.' : 'Nie udało się dodać stawki.'),
    });
  }

  protected confirmDelete(): void {
    const rate = this.pendingDelete();
    if (!rate) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.service.deleteRate(this.employee().id, rate.id).subscribe({
      next: () => {
        this.pendingDelete.set(null);
        if (this.editing()?.id === rate.id) {
          this.resetForm();
        }
        this.afterChange();
      },
      error: (error: HttpErrorResponse) => {
        this.pendingDelete.set(null);
        this.fail(error, 'Nie udało się usunąć stawki.');
      },
    });
  }

  private resetForm(): void {
    this.editing.set(null);
    this.from.set(this.defaultFrom());
    this.hourly.set('');
    this.bonus.set(DEFAULT_BONUS);
  }

  private afterChange(): void {
    this.busy.set(false);
    this.changed.emit();
    this.load();
  }

  private load(): void {
    this.service.rates(this.employee().id).subscribe({
      next: (rates) => this.rates.set(rates),
      error: (error: HttpErrorResponse) => this.fail(error, 'Nie udało się wczytać stawek.'),
    });
  }

  private fail(error: HttpErrorResponse, fallback: string): void {
    this.busy.set(false);
    this.error.set(problemMessage(error, fallback));
  }
}
