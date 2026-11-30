import { ProductionTaskStatus } from '../models/api.models';

export type StatusKind = 'stage' | 'part';

export const STATUS_CYCLE: readonly ProductionTaskStatus[] = ['Todo', 'InProgress', 'Done', 'NotApplicable'];

export const STATUS_LABELS: Readonly<Record<ProductionTaskStatus, string>> = {
  Todo: 'Do zrobienia',
  InProgress: 'W trakcie',
  Done: 'Gotowe',
  NotApplicable: 'Nie dotyczy',
};

export const PART_STATUS_LABELS: Readonly<Record<ProductionTaskStatus, string>> = {
  ...STATUS_LABELS,
  InProgress: 'Przygotowane do wycięcia',
};

export function statusLabels(kind: StatusKind): Readonly<Record<ProductionTaskStatus, string>> {
  return kind === 'part' ? PART_STATUS_LABELS : STATUS_LABELS;
}

export function nextStatus(status: ProductionTaskStatus): ProductionTaskStatus {
  return STATUS_CYCLE[(STATUS_CYCLE.indexOf(status) + 1) % STATUS_CYCLE.length];
}
