import { currentMonth } from './date-utils';
import {
  OrderCuttingPartDto,
  OrderDto,
  OrderStageDto,
  OrderUnitDto,
  ProductionTaskStatus,
} from '../models/api.models';

export function aggregateStatus(statuses: readonly ProductionTaskStatus[]): ProductionTaskStatus {
  if (statuses.every((status) => status === 'Done')) {
    return 'Done';
  }
  if (statuses.every((status) => status === 'NotApplicable')) {
    return 'NotApplicable';
  }
  return statuses.every((status) => status === 'Todo') ? 'Todo' : 'InProgress';
}

export function hasUnits(order: Pick<OrderDto, 'units'>): boolean {
  return order.units.length > 0;
}

export function showProgress(order: Pick<OrderDto, 'quantity'>, doneCount: number | null): doneCount is number {
  return order.quantity > 1 && doneCount !== null && doneCount > 0 && doneCount < order.quantity;
}

export function hasCncScope(order: Pick<OrderDto, 'cuttingParts'>): boolean {
  return order.cuttingParts.some((part) => part.status !== 'NotApplicable');
}

export function isCncDone(order: Pick<OrderDto, 'quantity' | 'cuttingParts' | 'units'>): boolean {
  const required = order.cuttingParts.filter((part) => part.status !== 'NotApplicable');
  if (!hasCncScope(order) || required.some((part) => part.status !== 'Done')) {
    return false;
  }
  if (order.quantity <= 1) {
    return true;
  }
  return Array.from({ length: order.quantity }, (_, index) => index + 1).every((unitNumber) => {
    const unit = order.units.find((candidate) => candidate.unitNumber === unitNumber);
    return required.every(
      (part) => unit?.cuttingParts.find((unitPart) => unitPart.cuttingPartId === part.cuttingPartId)?.status === 'Done',
    );
  });
}

function applyStageStatus(order: OrderDto, stageId: number, status: ProductionTaskStatus): OrderDto {
  const count = order.units.length;
  return {
    ...order,
    stages: order.stages.map((stage) =>
      stage.stageId === stageId ? { ...stage, status, doneCount: count > 0 ? (status === 'Done' ? count : 0) : stage.doneCount } : stage,
    ),
    units: order.units.map((unit) => ({
      ...unit,
      stages: unit.stages.map((unitStage) => (unitStage.stageId === stageId ? { ...unitStage, status } : unitStage)),
    })),
  };
}

function applyPartStatus(order: OrderDto, cuttingPartId: number, status: ProductionTaskStatus): OrderDto {
  const count = order.units.length;
  return {
    ...order,
    cuttingParts: order.cuttingParts.map((part) =>
      part.cuttingPartId === cuttingPartId ? { ...part, status, doneCount: count > 0 ? (status === 'Done' ? count : 0) : part.doneCount } : part,
    ),
    units: order.units.map((unit) => ({
      ...unit,
      cuttingParts: unit.cuttingParts.map((unitPart) => (unitPart.cuttingPartId === cuttingPartId ? { ...unitPart, status } : unitPart)),
    })),
  };
}

function applyUnitStageStatus(order: OrderDto, unitNumber: number, stageId: number, status: ProductionTaskStatus): OrderDto {
  const units: readonly OrderUnitDto[] = order.units.map((unit) =>
    unit.unitNumber === unitNumber
      ? { ...unit, stages: unit.stages.map((unitStage) => (unitStage.stageId === stageId ? { ...unitStage, status } : unitStage)) }
      : unit,
  );
  const statuses = units.flatMap((unit) => unit.stages.filter((unitStage) => unitStage.stageId === stageId).map((unitStage) => unitStage.status));

  return {
    ...order,
    units,
    stages: order.stages.map((stage) =>
      stage.stageId === stageId
        ? { ...stage, status: statuses.length > 0 ? aggregateStatus(statuses) : stage.status, doneCount: statuses.filter((value) => value === 'Done').length }
        : stage,
    ),
  };
}

function applyUnitPartStatus(order: OrderDto, unitNumber: number, cuttingPartId: number, status: ProductionTaskStatus): OrderDto {
  const units: readonly OrderUnitDto[] = order.units.map((unit) =>
    unit.unitNumber === unitNumber
      ? { ...unit, cuttingParts: unit.cuttingParts.map((unitPart) => (unitPart.cuttingPartId === cuttingPartId ? { ...unitPart, status } : unitPart)) }
      : unit,
  );
  const statuses = units.flatMap((unit) =>
    unit.cuttingParts.filter((unitPart) => unitPart.cuttingPartId === cuttingPartId).map((unitPart) => unitPart.status),
  );

  return {
    ...order,
    units,
    cuttingParts: order.cuttingParts.map((part) =>
      part.cuttingPartId === cuttingPartId
        ? { ...part, status: statuses.length > 0 ? aggregateStatus(statuses) : part.status, doneCount: statuses.filter((value) => value === 'Done').length }
        : part,
    ),
  };
}

function applySavedStage(order: OrderDto, saved: OrderStageDto): OrderDto {
  return { ...order, stages: order.stages.map((stage) => (stage.stageId === saved.stageId ? { ...stage, ...saved } : stage)) };
}

function applySavedPart(order: OrderDto, saved: OrderCuttingPartDto): OrderDto {
  return {
    ...order,
    cuttingParts: order.cuttingParts.map((part) => (part.cuttingPartId === saved.cuttingPartId ? { ...part, ...saved } : part)),
  };
}

export function replaceOrder(orders: readonly OrderDto[], replacement: OrderDto): readonly OrderDto[] {
  return orders.map((order) => (order.id === replacement.id ? { ...replacement, orderNumber: order.orderNumber } : order));
}

export function deleteAllowed(order: OrderDto): boolean {
  const anyDone =
    order.stages.some((stage) => stage.status === 'Done') ||
    order.cuttingParts.some((part) => part.status === 'Done') ||
    order.units.some((unit) => unit.stages.some((stage) => stage.status === 'Done') || unit.cuttingParts.some((part) => part.status === 'Done'));
  return !anyDone && order.shippingStatus === 'None' && order.productionMonth >= currentMonth(new Date());
}

function withCanDelete(order: OrderDto): OrderDto {
  return { ...order, canDelete: deleteAllowed(order) };
}

export const setStageStatus = (order: OrderDto, stageId: number, status: ProductionTaskStatus): OrderDto =>
  withCanDelete(applyStageStatus(order, stageId, status));

export const setPartStatus = (order: OrderDto, cuttingPartId: number, status: ProductionTaskStatus): OrderDto =>
  withCanDelete(applyPartStatus(order, cuttingPartId, status));

export const setUnitStageStatus = (order: OrderDto, unitNumber: number, stageId: number, status: ProductionTaskStatus): OrderDto =>
  withCanDelete(applyUnitStageStatus(order, unitNumber, stageId, status));

export const setUnitPartStatus = (order: OrderDto, unitNumber: number, cuttingPartId: number, status: ProductionTaskStatus): OrderDto =>
  withCanDelete(applyUnitPartStatus(order, unitNumber, cuttingPartId, status));

export const mergeSavedStage = (order: OrderDto, saved: OrderStageDto): OrderDto => withCanDelete(applySavedStage(order, saved));

export const mergeSavedPart = (order: OrderDto, saved: OrderCuttingPartDto): OrderDto => withCanDelete(applySavedPart(order, saved));