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

export function setStageStatus(order: OrderDto, stageId: number, status: ProductionTaskStatus): OrderDto {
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

export function setPartStatus(order: OrderDto, cuttingPartId: number, status: ProductionTaskStatus): OrderDto {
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

export function setUnitStageStatus(order: OrderDto, unitNumber: number, stageId: number, status: ProductionTaskStatus): OrderDto {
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

export function setUnitPartStatus(order: OrderDto, unitNumber: number, cuttingPartId: number, status: ProductionTaskStatus): OrderDto {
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

export function mergeSavedStage(order: OrderDto, saved: OrderStageDto): OrderDto {
  return { ...order, stages: order.stages.map((stage) => (stage.stageId === saved.stageId ? { ...stage, ...saved } : stage)) };
}

export function mergeSavedPart(order: OrderDto, saved: OrderCuttingPartDto): OrderDto {
  return {
    ...order,
    cuttingParts: order.cuttingParts.map((part) => (part.cuttingPartId === saved.cuttingPartId ? { ...part, ...saved } : part)),
  };
}

export function replaceOrder(orders: readonly OrderDto[], replacement: OrderDto): readonly OrderDto[] {
  return orders.map((order) => (order.id === replacement.id ? replacement : order));
}
