import { CuttingPartDto, FanTypePartDto, OrderCuttingPartDto, OrderDto } from '../models/api.models';

export interface CncColumn {
  readonly key: string;
  readonly label: string;
  readonly title: string;
  readonly parts: readonly CuttingPartDto[];
}

export interface CncCell {
  readonly part: OrderCuttingPartDto;
  readonly title: string;
}

export function partLabel(part: Pick<CuttingPartDto, 'code' | 'name' | 'isCnc'>): string {
  return `${part.code} – ${part.name}${part.isCnc ? ' (CNC)' : ''}`;
}

function toColumn(parts: readonly CuttingPartDto[]): CncColumn {
  return {
    key: parts.map((part) => part.code).join('+'),
    label: parts.map((part) => part.code).join(' / '),
    title: parts.map(partLabel).join(' / '),
    parts,
  };
}

function assignedPartIds(links: readonly FanTypePartDto[], matches: (link: FanTypePartDto) => boolean): Set<number> {
  return new Set(links.filter((link) => link.isDefault && matches(link)).map((link) => link.cuttingPartId));
}

export function buildCncColumns(
  cuttingParts: readonly CuttingPartDto[],
  links: readonly FanTypePartDto[],
  fanTypeCode: string,
): readonly CncColumn[] {
  const sorted = [...cuttingParts].sort((a, b) => a.displayOrder - b.displayOrder);
  const assigned = assignedPartIds(links, (link) => link.fanTypeCode === fanTypeCode);

  if (fanTypeCode && assigned.size > 0) {
    return sorted.filter((part) => assigned.has(part.id)).map((part) => toColumn([part]));
  }

  const columns: CncColumn[] = [];
  const groupIndex = new Map<string, number>();
  for (const part of sorted) {
    const index = part.columnGroup === null ? undefined : groupIndex.get(part.columnGroup);
    if (index === undefined) {
      if (part.columnGroup !== null) {
        groupIndex.set(part.columnGroup, columns.length);
      }
      columns.push(toColumn([part]));
    } else {
      columns[index] = toColumn([...columns[index].parts, part]);
    }
  }
  return columns;
}

export function pickCell(
  column: CncColumn,
  order: Pick<OrderDto, 'fanTypeId' | 'cuttingParts'>,
  links: readonly FanTypePartDto[],
): CncCell | null {
  const orderParts = new Map(order.cuttingParts.map((part) => [part.cuttingPartId, part]));
  const candidates = column.parts
    .map((part) => orderParts.get(part.id))
    .filter((part): part is OrderCuttingPartDto => part !== undefined);
  if (candidates.length === 0) {
    return null;
  }

  const assigned = assignedPartIds(links, (link) => link.fanTypeId === order.fanTypeId);
  const chosen =
    candidates.length === 1
      ? candidates[0]
      : (candidates.find((part) => assigned.has(part.cuttingPartId)) ??
        candidates.find((part) => part.status !== 'NotApplicable') ??
        candidates[0]);

  return { part: chosen, title: partLabel(chosen) };
}
