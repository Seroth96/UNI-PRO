import { ProductionTaskStatus } from '../models/api.models';

export const STATUS_CYCLE: readonly ProductionTaskStatus[] = ['Todo', 'InProgress', 'Done', 'NotApplicable'];

export const STATUS_SYMBOLS: Readonly<Record<ProductionTaskStatus, string>> = {
  Todo: '☐',
  InProgress: '/',
  Done: 'X',
  NotApplicable: '—',
};

export const STATUS_LABELS: Readonly<Record<ProductionTaskStatus, string>> = {
  Todo: 'Do zrobienia',
  InProgress: 'W trakcie',
  Done: 'Gotowe',
  NotApplicable: 'Nie dotyczy',
};

export function nextStatus(status: ProductionTaskStatus): ProductionTaskStatus {
  return STATUS_CYCLE[(STATUS_CYCLE.indexOf(status) + 1) % STATUS_CYCLE.length];
}
