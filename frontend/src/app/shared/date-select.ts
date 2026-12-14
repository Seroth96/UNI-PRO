import { Component, computed, input, output } from '@angular/core';
import { MonthSelect } from './month-select';

const pad = (value: number): string => String(value).padStart(2, '0');

const daysIn = (month: string): number => {
  const [year, monthNumber] = month.split('-').map(Number);
  return new Date(year, monthNumber, 0).getDate();
};

@Component({
  selector: 'app-date-select',
  imports: [MonthSelect],
  template: `
    <select aria-label="Dzień" (change)="onDay($event)">
      @for (day of days(); track day) {
        <option [value]="day" [selected]="day === selectedDay()">{{ day }}</option>
      }
    </select>
    <app-month-select [value]="month()" (changed)="onMonth($event)" />
  `,
  styles: `
    :host {
      display: inline-flex;
      gap: 0.3rem;
    }

    select {
      padding: 0.35rem 0.4rem;
      border: 1px solid var(--border);
      border-radius: 4px;
      background: #fff;
      font: inherit;
    }
  `,
})
export class DateSelect {
  readonly value = input.required<string>();
  readonly changed = output<string>();

  protected readonly month = computed(() => this.value().slice(0, 7));
  protected readonly selectedDay = computed(() => Number(this.value().slice(8)));
  protected readonly days = computed(() => Array.from({ length: daysIn(this.month()) }, (_, index) => index + 1));

  protected onDay(event: Event): void {
    this.emit(this.month(), Number((event.target as HTMLSelectElement).value));
  }

  protected onMonth(month: string): void {
    this.emit(month, this.selectedDay());
  }

  private emit(month: string, day: number): void {
    this.changed.emit(`${month}-${pad(Math.min(day, daysIn(month)))}`);
  }
}
