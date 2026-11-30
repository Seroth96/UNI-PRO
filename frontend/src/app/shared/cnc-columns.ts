import { CuttingPartDto, FanTypePartDto, OrderCuttingPartDto, OrderDto } from '../models/api.models';

export interface CncColumn {
  readonly part: CuttingPartDto;
  readonly label: string;
  readonly title: string;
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
): readonly CncColumn[] {
  const sorted = [...cuttingParts].sort((a, b) => a.displayOrder - b.displayOrder);
  const assigned = new Set(
    links.filter((link) => link.isDefault && link.fanTypeCode === fanTypeCode).map((link) => link.cuttingPartId),
  );
  const visible = fanTypeCode && assigned.size > 0 ? sorted.filter((part) => assigned.has(part.id)) : sorted;

  return visible.map((part) => ({ part, label: part.code, title: partLabel(part) }));
}

export function pickCell(column: CncColumn, order: Pick<OrderDto, 'cuttingParts'>): CncCell | null {
  const part = order.cuttingParts.find((candidate) => candidate.cuttingPartId === column.part.id);
  return part ? { part, title: column.title } : null;
}
