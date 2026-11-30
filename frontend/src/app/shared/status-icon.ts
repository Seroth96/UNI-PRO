import { Component, input } from '@angular/core';
import { ProductionTaskStatus } from '../models/api.models';

@Component({
  selector: 'app-status-icon',
  host: { '[class]': 'status()', 'aria-hidden': 'true' },
  template: `
    <svg viewBox="0 0 24 24" focusable="false">
      @switch (status()) {
        @case ('Todo') {
          <circle cx="12" cy="12" r="8.5" fill="none" stroke="currentColor" stroke-width="2.5" />
        }
        @case ('InProgress') {
          <circle cx="12" cy="12" r="8.5" fill="none" stroke="currentColor" stroke-width="2.5" />
          <path d="M12 3.5a8.5 8.5 0 0 0 0 17z" fill="currentColor" />
        }
        @case ('Done') {
          <circle cx="12" cy="12" r="10.5" fill="currentColor" />
          <path d="M7 12.5l3.2 3.2L17 8.8" fill="none" stroke="#fff" stroke-width="2.8" stroke-linecap="round" stroke-linejoin="round" />
        }
        @case ('NotApplicable') {
          <path d="M7 12h10" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" />
        }
      }
    </svg>
  `,
  styles: `
    :host {
      display: inline-flex;
      width: var(--icon-size, 1.3rem);
      height: var(--icon-size, 1.3rem);
      -webkit-print-color-adjust: exact;
      print-color-adjust: exact;
    }

    svg {
      width: 100%;
      height: 100%;
    }

    :host(.Todo) {
      color: var(--status-todo);
    }

    :host(.InProgress) {
      color: var(--status-in-progress);
    }

    :host(.Done) {
      color: var(--status-done);
    }

    :host(.NotApplicable) {
      color: var(--status-na);
    }
  `,
})
export class StatusIcon {
  readonly status = input.required<ProductionTaskStatus>();
}
