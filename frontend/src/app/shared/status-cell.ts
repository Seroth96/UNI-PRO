import { Component, computed, input, output } from '@angular/core';
import { ProductionTaskStatus } from '../models/api.models';
import { STATUS_LABELS, STATUS_SYMBOLS, nextStatus } from './status';

@Component({
  selector: 'app-status-cell',
  templateUrl: './status-cell.html',
  styleUrl: './status-cell.css',
})
export class StatusCell {
  readonly status = input.required<ProductionTaskStatus>();
  readonly label = input('');
  readonly tooltip = input('');
  readonly disabled = input(false);
  readonly changed = output<ProductionTaskStatus>();

  protected readonly symbol = computed(() => STATUS_SYMBOLS[this.status()]);
  protected readonly statusLabel = computed(() => STATUS_LABELS[this.status()]);
  protected readonly buttonTitle = computed(() =>
    this.tooltip() ? `${this.tooltip()}: ${this.statusLabel()}` : this.statusLabel(),
  );
  protected readonly ariaLabel = computed(() =>
    this.label() ? `${this.label()}: ${this.statusLabel()}` : this.statusLabel(),
  );

  protected toggle(): void {
    this.changed.emit(nextStatus(this.status()));
  }
}
