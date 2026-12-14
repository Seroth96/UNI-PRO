import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { EmployeeDto, EmployeeRateDto } from '../../models/api.models';
import { AttendanceService } from '../../services/attendance.service';
import { formatAmount, formatMoney, parseAmount } from '../../shared/attendance';
import { ConfirmDialog } from '../../shared/confirm-dialog';
import { isArchivedMonth, toIsoDate } from '../../shared/date-utils';
import { problemMessage } from '../../shared/problem';

const DEFAULT_BONUS = formatAmount(2);

@Component({
  selector: 'app-attendance-rates',
  imports: [ConfirmDialog],
  templateUrl: './attendance-rates.html',
  styleUrl: './attendance-rates.css',
})
export class AttendanceRates implements OnInit {
  private readonly service = inject(AttendanceService);

  readonly employee = input.required<EmployeeDto>();
  readonly changed = output<void>();
  readonly closed = output<void>();

  protected readonly rates = signal<readonly EmployeeRateDto[]>([]);
  protected readonly from = signal(toIsoDate(new Date()));
  protected readonly hourly = signal('');
  protected readonly bonus = signal(DEFAULT_BONUS);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly pendingDelete = signal<EmployeeRateDto | null>(null);
  protected readonly money = formatMoney;

  ngOnInit(): void {
    this.load();
  }

  protected locked(rate: EmployeeRateDto): boolean {
    return isArchivedMonth(rate.effectiveFrom.slice(0, 7));
  }

  protected onInput(field: 'from' | 'hourly' | 'bonus', event: Event): void {
    this[field].set((event.target as HTMLInputElement).value);
  }

  protected add(): void {
    if (this.busy()) {
      return;
    }
    const hourlyRate = parseAmount(this.hourly());
    const hourlyBonusRate = parseAmount(this.bonus());
    if (this.from() === '' || hourlyRate === null || hourlyBonusRate === null) {
      this.error.set('Podaj datę oraz stawkę i premię jako liczby od 0, najwyżej z dwoma miejscami po przecinku.');
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.service.addRate(this.employee().id, { effectiveFrom: this.from(), hourlyRate, hourlyBonusRate }).subscribe({
      next: () => {
        this.hourly.set('');
        this.bonus.set(DEFAULT_BONUS);
        this.afterChange();
      },
      error: (error: HttpErrorResponse) => this.fail(error, 'Nie udało się dodać stawki.'),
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
        this.afterChange();
      },
      error: (error: HttpErrorResponse) => {
        this.pendingDelete.set(null);
        this.fail(error, 'Nie udało się usunąć stawki.');
      },
    });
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
