import { Component, computed, input, output } from '@angular/core';

const MONTH_NAMES = ['styczeń', 'luty', 'marzec', 'kwiecień', 'maj', 'czerwiec', 'lipiec', 'sierpień', 'wrzesień', 'październik', 'listopad', 'grudzień'];
const YEARS_BACK = 5;
const YEARS_AHEAD = 2;

const pad = (value: number): string => String(value).padStart(2, '0');

@Component({
  selector: 'app-month-select',
  template: `
    <select aria-label="Miesiąc" (change)="onMonth($event)">
      @for (name of names; track $index) {
        <option [value]="$index + 1" [selected]="$index + 1 === parts().month" [disabled]="isAfterMax(parts().year, $index + 1)">{{ name }}</option>
      }
    </select>
    <select aria-label="Rok" (change)="onYear($event)">
      @for (year of years(); track year) {
        <option [value]="year" [selected]="year === parts().year">{{ year }}</option>
      }
    </select>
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
export class MonthSelect {
  readonly value = input.required<string>();
  readonly max = input<string | null>(null);
  readonly changed = output<string>();

  protected readonly names = MONTH_NAMES;
  protected readonly parts = computed(() => {
    const [year, month] = this.value().split('-').map(Number);
    return { year, month };
  });
  protected readonly years = computed(() => {
    const now = new Date().getFullYear();
    const maxYear = this.max() ? Number(this.max()!.slice(0, 4)) : now + YEARS_AHEAD;
    const first = Math.min(now - YEARS_BACK, this.parts().year);
    const last = Math.max(maxYear, this.parts().year);
    return Array.from({ length: last - first + 1 }, (_, index) => first + index);
  });

  protected isAfterMax(year: number, month: number): boolean {
    const max = this.max();
    return max !== null && `${year}-${pad(month)}` > max;
  }

  protected onMonth(event: Event): void {
    this.emit(this.parts().year, Number((event.target as HTMLSelectElement).value));
  }

  protected onYear(event: Event): void {
    this.emit(Number((event.target as HTMLSelectElement).value), this.parts().month);
  }

  private emit(year: number, month: number): void {
    const chosen = `${year}-${pad(month)}`;
    const max = this.max();
    this.changed.emit(max !== null && chosen > max ? max : chosen);
  }
}
