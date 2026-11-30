import { Component, computed, input, output } from '@angular/core';
import { ProductionTaskStatus } from '../models/api.models';
import { StatusKind, nextStatus, statusLabels } from './status';
import { StatusIcon } from './status-icon';

@Component({
  selector: 'app-status-cell',
  imports: [StatusIcon],
  templateUrl: './status-cell.html',
  styleUrl: './status-cell.css',
})
export class StatusCell {
  readonly status = input.required<ProductionTaskStatus>();
  readonly kind = input<StatusKind>('stage');
  readonly label = input('');
  readonly tooltip = input('');
  readonly disabled = input(false);
  readonly changed = output<ProductionTaskStatus>();

  protected readonly statusLabel = computed(() => statusLabels(this.kind())[this.status()]);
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
