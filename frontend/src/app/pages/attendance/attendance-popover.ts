import { Component, computed, input, output, signal } from '@angular/core';
import { AttendanceEntryDto, AttendanceEntryRequest, AttendanceStatus } from '../../models/api.models';
import { DEFAULT_END, DEFAULT_START, STATUS_INFO, computeHours, formatHours } from '../../shared/attendance';
import { TimeSelect } from './time-select';

@Component({
  selector: 'app-attendance-popover',
  imports: [TimeSelect],
  host: { '(document:keydown.escape)': 'closed.emit()' },
  template: `
    <div class="backdrop" (click)="closed.emit()"></div>
    <div class="popover" role="dialog" aria-label="Status dnia" [style.top.px]="top()" [style.left.px]="left()">
      <p class="title">
        <b>{{ employeeName() }}</b>
        <span>{{ date() }}</span>
      </p>
      <div class="row">
        Od
        <app-time-select label="Od" [value]="start()" (changed)="startInput.set($event)" />
      </div>
      <div class="row">
        Do
        <app-time-select label="Do" [value]="end()" (changed)="endInput.set($event)" />
      </div>
      <p class="worked">
        Czas pracy
        <b>{{ workedText() }}</b>
      </p>
      <label>
        Uwagi
        <input type="text" aria-label="Uwagi" [value]="notes()" (input)="onNotes($event)" />
      </label>
      @if (invalid()) {
        <span class="field-error">Godzina zakończenia musi być późniejsza niż rozpoczęcia.</span>
      }
      <div class="choices">
        @for (info of statuses(); track info.status) {
          <button
            type="button"
            [class]="'choice st-' + info.status.toLowerCase()"
            [disabled]="busy() || (info.status === 'Present' && invalid())"
            (click)="choose(info.status)"
          >
            {{ info.status === 'Present' ? (timesChanged() ? 'Zatwierdź' : 'Obecny') + ' (' + workedText() + ')' : info.label }}
          </button>
        }
      </div>
      @if (dayOff()) {
        <span class="hint">Weekend lub święto: można wpisać godziny pracy albo L4.</span>
      }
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

    .hint {
      color: var(--muted);
      font-size: 0.85em;
    }

    .worked {
      display: flex;
      justify-content: space-between;
      margin: 0;
    }

    label,
    .row {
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
  readonly dayOff = input(false);
  readonly chosen = output<AttendanceEntryRequest>();
  readonly cleared = output<void>();
  readonly closed = output<void>();

  protected readonly statuses = computed(() => (this.dayOff() ? STATUS_INFO.filter((info) => info.status === 'Present' || info.status === 'SickLeave') : STATUS_INFO));
  private readonly notesInput = signal<string | null>(null);
  protected readonly startInput = signal<string | null>(null);
  protected readonly endInput = signal<string | null>(null);

  protected readonly start = computed(() => this.startInput() ?? this.entry()?.startTime ?? DEFAULT_START);
  protected readonly end = computed(() => this.endInput() ?? this.entry()?.endTime ?? DEFAULT_END);
  protected readonly timesChanged = computed(
    () => this.start() !== (this.entry()?.startTime ?? DEFAULT_START) || this.end() !== (this.entry()?.endTime ?? DEFAULT_END),
  );
  protected readonly notes = computed(() => this.notesInput() ?? this.entry()?.notes ?? '');
  protected readonly worked = computed(() => computeHours(this.start(), this.end()));
  protected readonly invalid = computed(() => this.worked() === null);
  protected readonly workedText = computed(() => formatHours(this.worked() ?? 0));

  protected onNotes(event: Event): void {
    this.notesInput.set((event.target as HTMLInputElement).value);
  }

  protected choose(status: AttendanceStatus): void {
    const present = status === 'Present';
    if (this.busy() || (present && this.invalid())) {
      return;
    }
    const trimmedNotes = this.notes().trim();
    this.chosen.emit({
      status,
      notes: trimmedNotes === '' ? null : trimmedNotes,
      startTime: present ? this.start().trim() : null,
      endTime: present ? this.end().trim() : null,
    });
  }
}
