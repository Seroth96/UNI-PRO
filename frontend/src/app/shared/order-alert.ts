import { OrderDto } from '../models/api.models';
import { toIsoDate } from './date-utils';

export type OrderAlert = 'urgent' | 'overdue';

export function orderAlert(order: Pick<OrderDto, 'isUrgent' | 'deadline' | 'stages'>, today: Date): OrderAlert | null {
  if (order.isUrgent) {
    return 'urgent';
  }
  const finished = order.stages.some((stage) => stage.code === 'GOT' && stage.status === 'Done');
  return !finished && order.deadline < toIsoDate(today) ? 'overdue' : null;
}
