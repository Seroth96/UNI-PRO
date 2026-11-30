import { Component, computed, input } from '@angular/core';
import { CuttingPartDto, FanTypeDto, FanTypePartDto, PRODUCTION_TASK_STATUSES } from '../../models/api.models';
import { PART_STATUS_LABELS } from '../../shared/status';
import { StatusIcon } from '../../shared/status-icon';

interface LegendPart {
  readonly part: CuttingPartDto;
  readonly hint: string;
}

@Component({
  selector: 'app-cnc-legend',
  imports: [StatusIcon],
  templateUrl: './cnc-legend.html',
  styleUrl: './cnc-legend.css',
})
export class CncLegend {
  readonly cuttingParts = input.required<readonly CuttingPartDto[]>();
  readonly fanTypeParts = input.required<readonly FanTypePartDto[]>();
  readonly fanTypes = input.required<readonly FanTypeDto[]>();

  protected readonly statuses = PRODUCTION_TASK_STATUSES.map((status) => ({ status, label: PART_STATUS_LABELS[status] }));

  protected readonly parts = computed<readonly LegendPart[]>(() => {
    const typeOrder = new Map(this.fanTypes().map((fanType) => [fanType.code, fanType.displayOrder]));
    return [...this.cuttingParts()]
      .sort((a, b) => a.displayOrder - b.displayOrder)
      .map((part) => {
        const types = this.fanTypeParts()
          .filter((link) => link.cuttingPartId === part.id && link.isDefault)
          .map((link) => link.fanTypeCode)
          .sort((a, b) => (typeOrder.get(a) ?? 0) - (typeOrder.get(b) ?? 0));
        return { part, hint: types.length ? `Domyślnie dla typów: ${types.join(', ')}` : 'Brak domyślnych typów' };
      });
  });
}
