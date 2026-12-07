import { CuttingPartDto, FanTypePartDto, OrderCuttingPartDto, OrderDto } from '../models/api.models';

const BASE_FAN_TYPE = 'WP';
const TAIL_FAN_TYPE = 'WPM';

export const CNC_ZONES = ['common', 'base', 'tail'] as const;

export type CncZone = (typeof CNC_ZONES)[number];

export const CNC_ZONE_LABELS: Record<CncZone, string> = {
  common: 'Wspólne',
  base: `${BASE_FAN_TYPE} / inne`,
  tail: TAIL_FAN_TYPE,
};

export interface CncZoneSpan {
  readonly zone: CncZone;
  readonly label: string;
  readonly span: number;
}

export interface CncColumn {
  readonly zone: CncZone;
  readonly part: CuttingPartDto;
  readonly label: string;
  readonly title: string;
  readonly removed: boolean;
}

export interface CncCell {
  readonly part: OrderCuttingPartDto;
  readonly title: string;
}

export function partLabel(part: Pick<CuttingPartDto, 'code' | 'name'>): string {
  return `${part.code} – ${part.name}`;
}

export function cncZoneResolver(links: readonly FanTypePartDto[]): (cuttingPartId: number) => CncZone {
  const partsOf = (fanTypeCode: string): ReadonlySet<number> =>
    new Set(links.filter((link) => link.isDefault && link.fanTypeCode === fanTypeCode).map((link) => link.cuttingPartId));
  const base = partsOf(BASE_FAN_TYPE);
  const tail = partsOf(TAIL_FAN_TYPE);
  if (base.size === 0 || tail.size === 0) {
    return () => 'base';
  }
  return (id) => (!tail.has(id) ? 'base' : base.has(id) ? 'common' : 'tail');
}

export function compareByZone(
  a: { readonly zone: CncZone; readonly part: CuttingPartDto },
  b: { readonly zone: CncZone; readonly part: CuttingPartDto },
): number {
  return CNC_ZONES.indexOf(a.zone) - CNC_ZONES.indexOf(b.zone) || a.part.displayOrder - b.part.displayOrder;
}

export function zoneSpans(columns: readonly Pick<CncColumn, 'zone'>[]): readonly CncZoneSpan[] {
  return CNC_ZONES.map((zone) => ({ zone, label: CNC_ZONE_LABELS[zone], span: columns.filter((column) => column.zone === zone).length })).filter(
    (group) => group.span > 0,
  );
}

export function zoneStarts(columns: readonly CncColumn[]): ReadonlySet<number> {
  return new Set(columns.filter((column, index) => index > 0 && columns[index - 1].zone !== column.zone).map((column) => column.part.id));
}

export function buildCncColumns(
  cuttingParts: readonly CuttingPartDto[],
  links: readonly FanTypePartDto[],
  fanTypeCode: string,
  orders: readonly Pick<OrderDto, 'cuttingParts'>[] = [],
): readonly CncColumn[] {
  const zoneOf = cncZoneResolver(links);
  const assigned = new Set(
    links.filter((link) => link.isDefault && link.fanTypeCode === fanTypeCode).map((link) => link.cuttingPartId),
  );
  const visible = fanTypeCode && assigned.size > 0 ? cuttingParts.filter((part) => assigned.has(part.id)) : cuttingParts;

  const active: CncColumn[] = visible.map((part) => ({ zone: zoneOf(part.id), part, label: part.code, title: partLabel(part), removed: false }));
  const removed = new Map<number, CncColumn>();
  for (const order of orders) {
    for (const part of order.cuttingParts) {
      if (part.isRemoved && !removed.has(part.cuttingPartId)) {
        const dto: CuttingPartDto = {
          id: part.cuttingPartId,
          code: part.code,
          name: part.name,
          displayOrder: part.displayOrder,
          columnGroup: part.columnGroup,
        };
        removed.set(part.cuttingPartId, { zone: zoneOf(dto.id), part: dto, label: part.code, title: `${partLabel(dto)} – usunięty ze słownika`, removed: true });
      }
    }
  }

  return [...active, ...removed.values()].sort(compareByZone);
}

export function pickCell(column: CncColumn, order: Pick<OrderDto, 'cuttingParts'>): CncCell | null {
  const part = order.cuttingParts.find((candidate) => candidate.cuttingPartId === column.part.id);
  return part ? { part, title: column.title } : null;
}
