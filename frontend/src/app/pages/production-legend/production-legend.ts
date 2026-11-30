import { Component, computed, input } from '@angular/core';
import { PRODUCTION_TASK_STATUSES, ProductionStageDto } from '../../models/api.models';
import { STATUS_LABELS } from '../../shared/status';
import { StatusIcon } from '../../shared/status-icon';

@Component({
  selector: 'app-production-legend',
  imports: [StatusIcon],
  templateUrl: './production-legend.html',
  styleUrl: './production-legend.css',
})
export class ProductionLegend {
  readonly stages = input.required<readonly ProductionStageDto[]>();

  protected readonly statuses = PRODUCTION_TASK_STATUSES.map((status) => ({ status, label: STATUS_LABELS[status] }));

  protected readonly orderedStages = computed(() => [...this.stages()].sort((a, b) => a.displayOrder - b.displayOrder));
}
