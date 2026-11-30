import { MaterialDto, OrderDto } from '../models/api.models';

export interface MaterialBadge {
  readonly code: string;
  readonly title: string;
  readonly removed: boolean;
}

export function materialBadge(
  order: Pick<OrderDto, 'materialId' | 'materialCode' | 'materialName' | 'materialRemoved'>,
  materials: readonly MaterialDto[],
): MaterialBadge | null {
  if (order.materialRemoved) {
    return { code: order.materialCode, title: `${order.materialName} (usunięty ze słownika)`, removed: true };
  }

  const material = materials.find((candidate) => candidate.id === order.materialId && !candidate.isDefault);
  return material ? { code: material.code, title: material.name, removed: false } : null;
}
