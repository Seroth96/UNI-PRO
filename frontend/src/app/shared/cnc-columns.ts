import { CuttingPartDto, FanTypePartDto, OrderCuttingPartDto, OrderDto } from '../models/api.models';

export interface CncColumn {
  readonly part: CuttingPartDto;
  readonly label: string;
  readonly title: string;
  readonly removed: boolean;
}

export interface CncCell {
  readonly part: OrderCuttingPartDto;
  readonly title: string;
}

export function partLabel(part: Pick<CuttingPartDto, 'code' | 'name' | 'isCnc'>): string {
  return `${part.code} – ${part.name}${part.isCnc ? ' (CNC)' : ''}`;
}

export function buildCncColumns(
  cuttingParts: readonly CuttingPartDto[],
  links: readonly FanTypePartDto[],
  fanTypeCode: string,
  orders: readonly Pick<OrderDto, 'cuttingParts'>[] = [],
): readonly CncColumn[] {
  const sorted = [...cuttingParts].sort((a, b) => a.displayOrder - b.displayOrder);
  const assigned = new Set(
    links.filter((link) => link.isDefault && link.fanTypeCode === fanTypeCode).map((link) => link.cuttingPartId),
  );
  const visible = fanTypeCode && assigned.size > 0 ? sorted.filter((part) => assigned.has(part.id)) : sorted;

  const active: CncColumn[] = visible.map((part) => ({ part, label: part.code, title: partLabel(part), removed: false }));
  const removed = new Map<number, CncColumn>();
  for (const order of orders) {
    for (const part of order.cuttingParts) {
      if (part.isRemoved && !removed.has(part.cuttingPartId)) {
        const dto: CuttingPartDto = {
          id: part.cuttingPartId,
          code: part.code,
          name: part.name,
          isCnc: part.isCnc,
          displayOrder: part.displayOrder,
          columnGroup: part.columnGroup,
        };
        removed.set(part.cuttingPartId, { part: dto, label: part.code, title: `${partLabel(dto)} – usunięty ze słownika`, removed: true });
      }
    }
  }

  return [...active, ...removed.values()].sort((a, b) => a.part.displayOrder - b.part.displayOrder);
}

export function pickCell(column: CncColumn, order: Pick<OrderDto, 'cuttingParts'>): CncCell | null {
  const part = order.cuttingParts.find((candidate) => candidate.cuttingPartId === column.part.id);
  return part ? { part, title: column.title } : null;
}
