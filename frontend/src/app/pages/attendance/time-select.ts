import { Component, computed, input, output } from '@angular/core';

const HOURS = Array.from({ length: 24 }, (_, hour) => String(hour).padStart(2, '0'));
const MINUTE_STEP = 5;

@Component({
  selector: 'app-time-select',
  template: `
    <select [attr.aria-label]="label() + ', godzina'" (change)="onHour($event)">
      @for (hour of hours; track hour) {
        <option [value]="hour" [selected]="hour === parts().hour">{{ hour }}</option>
      }
    </select>
    <span>:</span>
    <select [attr.aria-label]="label() + ', minuty'" (change)="onMinute($event)">
      @for (minute of minutes(); track minute) {
        <option [value]="minute" [selected]="minute === parts().minute">{{ minute }}</option>
      }
    </select>
  `,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: 0.3rem;
    }

    select {
      padding: 0.25rem 0.3rem;
      border: 1px solid var(--border);
      border-radius: 4px;
      font: inherit;
    }
  `,
})
export class TimeSelect {
  readonly label = input.required<string>();
  readonly value = input.required<string>();
  readonly changed = output<string>();

  protected readonly hours = HOURS;
  protected readonly parts = computed(() => {
    const [hour = '00', minute = '00'] = this.value().split(':');
    return { hour: hour.padStart(2, '0'), minute: minute.padStart(2, '0') };
  });
  protected readonly minutes = computed(() => {
    const steps = Array.from({ length: 60 / MINUTE_STEP }, (_, index) => String(index * MINUTE_STEP).padStart(2, '0'));
    const current = this.parts().minute;
    return steps.includes(current) ? steps : [...steps, current].sort();
  });

  protected onHour(event: Event): void {
    this.changed.emit(`${(event.target as HTMLSelectElement).value}:${this.parts().minute}`);
  }

  protected onMinute(event: Event): void {
    this.changed.emit(`${this.parts().hour}:${(event.target as HTMLSelectElement).value}`);
  }
}
