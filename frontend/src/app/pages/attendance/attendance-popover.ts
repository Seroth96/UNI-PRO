import { Component, computed, input, output, signal } from '@angular/core';
import { AttendanceEntryDto, AttendanceEntryRequest, AttendanceStatus } from '../../models/api.models';
import { DEFAULT_WORK_HOURS, STATUS_INFO, computeHours, isValidTime, isValidTimeRange, parseHours } from '../../shared/attendance';

@Component({
  selector: 'app-attendance-popover',
  host: { '(document:keydown.escape)': 'closed.emit()' },
  template: `
    <div class="backdrop" (click)="closed.emit()"></div>
    <div class="popover" role="dialog" aria-label="Status dnia" [style.top.px]="top()" [style.left.px]="left()">
      <p class="title">
        <b>{{ employeeName() }}</b>
        <span>{{ date() }}</span>
      </p>
      <label>
        Od
        <input type="time" aria-label="Od" [value]="start()" (input)="onStart($event)" />
      </label>
      <label>
        Do
        <input type="time" aria-label="Do" [value]="end()" (input)="onEnd($event)" />
      </label>
      <label>
        Godziny
        <input type="text" inputmode="decimal" aria-label="Godziny" [value]="hours()" (input)="onHours($event)" (keydown.enter)="choose('Present')" />
      </label>
      <label>
        Uwagi
        <input type="text" aria-label="Uwagi" [value]="notes()" (input)="onNotes($event)" />
      </label>
      @if (invalidHours()) {
        <span class="field-error">Godziny: liczba od 0 do 24.</span>
      }
      @if (invalidTimes()) {
        <span class="field-error">Godziny pracy: format GG:MM, koniec później niż początek.</span>
      }
      <div class="choices">
        @for (info of statuses; track info.status) {
          <button type="button" [class]="'choice st-' + info.status.toLowerCase()" [disabled]="busy() || invalid()" (click)="choose(info.status)">
            {{ info.status === 'Present' ? 'Obecny (' + hoursText() + 'h)' : info.label }}
          </button>
        }
      </div>
      @if (entry()) {
        <button type="button" class="link danger" [disabled]="busy()" (click)="cleared.emit()">Wyczyść</button>
      }
    </div>
  `,
  styles: `
    .backdrop {
      position: fixed;
      inset: 0;
      z-index: 20;
    }

    .popover {
      position: fixed;
      z-index: 21;
      display: flex;
      flex-direction: column;
      gap: 0.4rem;
      width: 16.5rem;
      padding: 0.7rem;
      background: #fff;
      border: 1px solid var(--primary);
      border-radius: 6px;
      box-shadow: 0 6px 18px rgba(20, 33, 112, 0.25);
    }

    .title {
      display: flex;
      justify-content: space-between;
      margin: 0;
    }

    .title span {
      color: var(--muted);
    }

    label {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.5rem;
    }

    input {
      width: 9.5rem;
      padding: 0.25rem 0.4rem;
      border: 1px solid var(--border);
      border-radius: 4px;
      font: inherit;
    }

    .choices {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 0.35rem;
    }

    .choice {
      padding: 0.35rem 0.4rem;
      background: #fff;
      border: 1px solid var(--border);
      border-radius: 4px;
      cursor: pointer;
    }

    .choice:hover:enabled {
      border-color: var(--primary);
      background: #fffbe0;
    }

    .choice:disabled {
      opacity: 0.5;
      cursor: default;
    }

    .st-present {
      grid-column: 1 / -1;
      font-weight: 600;
      color: var(--status-done);
    }
  `,
})
export class AttendancePopover {
  readonly employeeName = input.required<string>();
  readonly date = input.required<string>();
  readonly entry = input<AttendanceEntryDto | undefined>(undefined);
  readonly top = input.required<number>();
  readonly left = input.required<number>();
  readonly busy = input(false);
  readonly chosen = output<AttendanceEntryRequest>();
  readonly cleared = output<void>();
  readonly closed = output<void>();

  protected readonly statuses = STATUS_INFO;
  private readonly hoursInput = signal<string | null>(null);
  private readonly notesInput = signal<string | null>(null);
  private readonly startInput = signal<string | null>(null);
  private readonly endInput = signal<string | null>(null);

  protected readonly start = computed(() => this.startInput() ?? this.entry()?.startTime ?? '');
  protected readonly end = computed(() => this.endInput() ?? this.entry()?.endTime ?? '');
  private readonly timesEdited = computed(() => this.startInput() !== null || this.endInput() !== null);
  protected readonly invalidTimes = computed(() => {
    const start = this.start().trim();
    const end = this.end().trim();
    if ((start !== '' && !isValidTime(start)) || (end !== '' && !isValidTime(end))) {
      return true;
    }
    return start !== '' && end !== '' && !isValidTimeRange(start, end);
  });
  protected readonly hours = computed(() => {
    const typed = this.hoursInput();
    if (typed !== null) {
      return typed;
    }
    const computedHours = computeHours(this.start(), this.end());
    if (computedHours !== null && (this.timesEdited() || this.entry()?.hours == null)) {
      return String(computedHours);
    }
    return String(this.entry()?.hours ?? DEFAULT_WORK_HOURS);
  });
  protected readonly notes = computed(() => this.notesInput() ?? this.entry()?.notes ?? '');
  protected readonly invalidHours = computed(() => {
    const text = this.hours().trim();
    const parsed = parseHours(text);
    return text !== '' && (parsed === null || parsed < 0 || parsed > 24);
  });
  protected readonly invalid = computed(() => this.invalidHours() || this.invalidTimes());
  protected readonly hoursText = computed(() => parseHours(this.hours()) ?? DEFAULT_WORK_HOURS);

  protected onHours(event: Event): void {
    this.hoursInput.set((event.target as HTMLInputElement).value);
  }

  protected onStart(event: Event): void {
    this.startInput.set((event.target as HTMLInputElement).value);
  }

  protected onEnd(event: Event): void {
    this.endInput.set((event.target as HTMLInputElement).value);
  }

  protected onNotes(event: Event): void {
    this.notesInput.set((event.target as HTMLInputElement).value);
  }

  protected choose(status: AttendanceStatus): void {
    if (this.busy() || this.invalid()) {
      return;
    }
    const trimmedNotes = this.notes().trim();
    this.chosen.emit({
      status,
      hours: status === 'Present' ? parseHours(this.hours()) : null,
      notes: trimmedNotes === '' ? null : trimmedNotes,
      startTime: status === 'Present' && this.start().trim() !== '' ? this.start().trim() : null,
      endTime: status === 'Present' && this.end().trim() !== '' ? this.end().trim() : null,
    });
  }
}
