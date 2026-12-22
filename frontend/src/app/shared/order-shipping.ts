import { OrderDto, OrderUnitDto, ShippingStatus } from '../models/api.models';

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

export function anyUnitInShipping(order: Pick<OrderDto, 'units'>): boolean {
  return order.units.some((unit) => unit.shippingStatus !== 'None');
}

export function isMainLocked(order: Pick<OrderDto, 'shippingStatus' | 'units'>): boolean {
  return isLocked(order) || anyUnitInShipping(order);
}

export function hasMixedShipping(order: Pick<OrderDto, 'units'>): boolean {
  return new Set(order.units.map((unit) => unit.shippingStatus)).size > 1;
}

export interface ShippingSummary {
  readonly status: ShippingStatus;
  readonly count: number;
  readonly label: string;
}

const SUMMARY_ORDER: readonly ShippingStatus[] = ['Shipped', 'Paid', 'ReadyToShip'];

export function shippingSummary(order: Pick<OrderDto, 'units'>): readonly ShippingSummary[] {
  if (!hasMixedShipping(order)) {
    return [];
  }
  return SUMMARY_ORDER.map((status) => ({ status, count: order.units.filter((unit) => unit.shippingStatus === status).length }))
    .filter((entry) => entry.count > 0)
    .map((entry) => ({ ...entry, label: `${SHIPPING_LABELS[entry.status]} ${entry.count}/${order.units.length}` }));
}

export function nextShippingStep(order: Pick<OrderDto, 'stages' | 'shippingStatus' | 'units'>): ShippingStep | null {
  if (hasMixedShipping(order) || (order.shippingStatus === 'None' && !isFinalStageDone(order))) {
    return null;
  }
  return NEXT_STEP[order.shippingStatus];
}

export function previousShippingStatus(order: Pick<OrderDto, 'shippingStatus' | 'units'>): ShippingStatus | null {
  return hasMixedShipping(order) ? null : PREVIOUS[order.shippingStatus];
}

export function isUnitFinalStageDone(order: Pick<OrderDto, 'stages'>, unit: Pick<OrderUnitDto, 'stages'>): boolean {
  const got = order.stages.find((stage) => stage.code === 'GOT');
  return got !== undefined && unit.stages.some((stage) => stage.stageId === got.stageId && stage.status === 'Done');
}

export function nextUnitShippingStep(order: Pick<OrderDto, 'stages'>, unit: Pick<OrderUnitDto, 'stages' | 'shippingStatus'>): ShippingStep | null {
  if (unit.shippingStatus === 'None' && !isUnitFinalStageDone(order, unit)) {
    return null;
  }
  return NEXT_STEP[unit.shippingStatus];
}

export function previousUnitShippingStatus(unit: Pick<OrderUnitDto, 'shippingStatus'>): ShippingStatus | null {
  return PREVIOUS[unit.shippingStatus];
}

export function canEdit(order: Pick<OrderDto, 'stages' | 'shippingStatus' | 'units'>): boolean {
  return order.shippingStatus === 'None' && (!isFinalStageDone(order) || anyUnitInShipping(order));
}

export function canShowDelete(order: Pick<OrderDto, 'stages' | 'shippingStatus' | 'canDelete' | 'units'>, carriedOver: boolean): boolean {
  return canEdit(order) && order.canDelete && !carriedOver && !anyUnitInShipping(order);
}
