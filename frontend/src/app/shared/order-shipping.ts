import { OrderDto, ShippingStatus } from '../models/api.models';

export interface ShippingStep {
  readonly next: ShippingStatus;
  readonly label: string;
}

const NEXT_STEP: Readonly<Record<ShippingStatus, ShippingStep | null>> = {
  None: { next: 'ReadyToShip', label: 'Do wysyłki' },
  ReadyToShip: { next: 'Paid', label: 'Zapłacone' },
  Paid: { next: 'Shipped', label: 'Wysłane' },
  Shipped: null,
};

const PREVIOUS: Readonly<Record<ShippingStatus, ShippingStatus | null>> = {
  None: null,
  ReadyToShip: 'None',
  Paid: 'ReadyToShip',
  Shipped: 'Paid',
};

export const SHIPPING_LABELS: Readonly<Record<ShippingStatus, string>> = {
  None: '',
  ReadyToShip: 'Do wysyłki',
  Paid: 'Zapłacone',
  Shipped: 'Wysłane',
};

export function isFinalStageDone(order: Pick<OrderDto, 'stages'>): boolean {
  return order.stages.some((stage) => stage.code === 'GOT' && stage.status === 'Done');
}

export function isLocked(order: Pick<OrderDto, 'shippingStatus'>): boolean {
  return order.shippingStatus !== 'None';
}

export function nextShippingStep(order: Pick<OrderDto, 'stages' | 'shippingStatus'>): ShippingStep | null {
  if (order.shippingStatus === 'None' && !isFinalStageDone(order)) {
    return null;
  }
  return NEXT_STEP[order.shippingStatus];
}

export function previousShippingStatus(order: Pick<OrderDto, 'shippingStatus'>): ShippingStatus | null {
  return PREVIOUS[order.shippingStatus];
}

export function canEdit(order: Pick<OrderDto, 'stages' | 'shippingStatus'>): boolean {
  return order.shippingStatus === 'None' && !isFinalStageDone(order);
}

export function canShowDelete(order: Pick<OrderDto, 'stages' | 'shippingStatus' | 'canDelete'>, carriedOver: boolean): boolean {
  return canEdit(order) && order.canDelete && !carriedOver;
}
