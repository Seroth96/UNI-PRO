import { Component, computed, input, output } from '@angular/core';
import { CuttingPartDto, FanTypeDto, FanTypePartDto, PRODUCTION_TASK_STATUSES } from '../../models/api.models';
import { STATUS_LABELS, STATUS_SYMBOLS } from '../../shared/status';

interface LegendRow {
  readonly part: CuttingPartDto;
  readonly assignedTypes: string;
}

@Component({
  selector: 'app-cnc-legend-modal',
  templateUrl: './cnc-legend-modal.html',
  styleUrl: './cnc-legend-modal.css',
  host: { '(document:keydown.escape)': 'close()' },
})
export class CncLegendModal {
  readonly cuttingParts = input.required<readonly CuttingPartDto[]>();
  readonly fanTypeParts = input.required<readonly FanTypePartDto[]>();
  readonly fanTypes = input.required<readonly FanTypeDto[]>();
  readonly closed = output<void>();

  protected readonly statuses = PRODUCTION_TASK_STATUSES.map((status) => ({
    symbol: STATUS_SYMBOLS[status],
    label: STATUS_LABELS[status],
    status,
  }));

  protected readonly rows = computed<readonly LegendRow[]>(() => {
    const typeOrder = new Map(this.fanTypes().map((fanType) => [fanType.code, fanType.displayOrder]));
    return [...this.cuttingParts()]
      .sort((a, b) => a.displayOrder - b.displayOrder)
      .map((part) => ({
        part,
        assignedTypes:
          this.fanTypeParts()
            .filter((link) => link.cuttingPartId === part.id && link.isDefault)
            .map((link) => link.fanTypeCode)
            .sort((a, b) => (typeOrder.get(a) ?? 0) - (typeOrder.get(b) ?? 0))
            .join(', ') || '—',
      }));
  });

  protected close(): void {
    this.closed.emit();
  }
}
