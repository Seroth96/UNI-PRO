import {
  CuttingPartDto,
  DictionaryDto,
  FanTypePartDto,
  OrderDto,
  OrderUnitDto,
  ProductionStageDto,
  ProductionTaskStatus,
} from '../models/api.models';

export const STAGES: readonly ProductionStageDto[] = ['W', 'Pst', 'Sp', 'Mal/Śr', 'Wy', 'Sil', 'M', 'GOT'].map(
  (code, index) => ({ id: index + 1, code, name: `Etap ${code}`, displayOrder: index + 1 }),
);

export const DICTIONARY: DictionaryDto = {
  fanTypes: [
    { id: 1, code: 'WP', name: 'Wentylator promieniowy', displayOrder: 1 },
    { id: 2, code: 'WPM', name: 'Wentylator promieniowy modułowy do zabudowy', displayOrder: 2 },
    { id: 4, code: 'WT', name: 'Wentylator transportowy', displayOrder: 3 },
    { id: 3, code: 'USLUGA', name: 'Usługa', displayOrder: 4 },
  ],
  cuttingParts: [],
  fanTypeParts: [],
  productionStages: STAGES,
  materials: [
    { id: 1, code: 'CZ', name: 'Stal czarna', displayOrder: 1, isDefault: true },
    { id: 2, code: '304', name: 'Stal nierdzewna 304', displayOrder: 2, isDefault: false },
    { id: 3, code: '316', name: 'Stal kwasoodporna 316', displayOrder: 3, isDefault: false },
  ],
};

export const CNC_PARTS: readonly CuttingPartDto[] = [
  { id: 1, code: 'Ł', name: 'Łopatki', isCnc: true, displayOrder: 1, columnGroup: null },
  { id: 2, code: 'TW', name: 'Tarcza wlotowa', isCnc: true, displayOrder: 2, columnGroup: null },
  { id: 3, code: 'S', name: 'Spirala', isCnc: true, displayOrder: 3, columnGroup: 'S-TW2' },
  { id: 4, code: 'TW2', name: 'Tarcza wlotowa druga WPM', isCnc: true, displayOrder: 4, columnGroup: 'S-TW2' },
  { id: 5, code: 'TN', name: 'Tarcza nośna', isCnc: true, displayOrder: 5, columnGroup: null },
  { id: 6, code: 'BN', name: 'Bok nośny', isCnc: true, displayOrder: 6, columnGroup: 'BN-PNK' },
  { id: 7, code: 'PNK', name: 'Płyta nośna korpusu WPM', isCnc: true, displayOrder: 7, columnGroup: 'BN-PNK' },
  { id: 13, code: 'Kszt', name: 'Kształtka', isCnc: false, displayOrder: 13, columnGroup: null },
];

const assign = (fanTypeId: number, fanTypeCode: string, partIds: readonly number[]): readonly FanTypePartDto[] =>
  partIds.map((cuttingPartId) => ({
    fanTypeId,
    fanTypeCode,
    cuttingPartId,
    cuttingPartCode: CNC_PARTS.find((part) => part.id === cuttingPartId)?.code ?? '',
    isDefault: true,
  }));

export const CNC_LINKS: readonly FanTypePartDto[] = [
  ...assign(1, 'WP', [1, 2, 3, 5, 6, 13]),
  ...assign(2, 'WPM', [1, 2, 4, 5, 7, 13]),
];

export const CNC_DICTIONARY: DictionaryDto = { ...DICTIONARY, cuttingParts: CNC_PARTS, fanTypeParts: CNC_LINKS };

export function makeCncOrder(fanTypeCode: string, overrides: Partial<OrderDto> = {}): OrderDto {
  const fanType = DICTIONARY.fanTypes.find((candidate) => candidate.code === fanTypeCode);
  const fanTypeId = fanType?.id ?? 0;
  return makeOrder({
    fanTypeId,
    fanTypeCode,
    cuttingParts: CNC_PARTS.map((part) => ({
      cuttingPartId: part.id,
      code: part.code,
      name: part.name,
      isCnc: part.isCnc,
      displayOrder: part.displayOrder,
      columnGroup: part.columnGroup,
      status: CNC_LINKS.some((link) => link.fanTypeId === fanTypeId && link.cuttingPartId === part.id) ? 'Todo' : 'NotApplicable',
      isRemoved: false,
      doneCount: null,
    })),
    ...overrides,
  });
}

export function withPartStatus(order: OrderDto, code: string, status: ProductionTaskStatus): OrderDto {
  return { ...order, cuttingParts: order.cuttingParts.map((part) => (part.code === code ? { ...part, status } : part)) };
}

export function makeOrder(overrides: Partial<OrderDto> = {}): OrderDto {
  return {
    id: 1,
    orderNumber: 1,
    listNumber: null,
    modelOrService: 'WP256/401RD90',
    fanTypeId: 1,
    fanTypeCode: 'WP',
    materialId: 1,
    materialCode: 'CZ',
    materialName: 'Stal czarna',
    materialRemoved: false,
    fanTypeRemoved: false,
    company: 'BECZ',
    quantity: 2,
    deadline: '2099-12-31',
    isUrgent: false,
    motorNote: null,
    notes: null,
    productionMonth: '2026-11',
    createdAt: '2026-11-01T10:00:00Z',
    stages: STAGES.map((stage) => ({
      stageId: stage.id,
      code: stage.code,
      name: stage.name,
      displayOrder: stage.displayOrder,
      status: 'Todo' as ProductionTaskStatus,
      completedAt: null,
      doneCount: null,
    })),
    cuttingParts: [],
    units: [],
    shippingStatus: 'None',
    readyToShipAt: null,
    paidAt: null,
    shippedAt: null,
    canDelete: true,
    ...overrides,
  };
}

export function makeUnits(order: OrderDto): OrderDto {
  const units: readonly OrderUnitDto[] = Array.from({ length: order.quantity }, (_, index) => ({
    unitNumber: index + 1,
    stages: order.stages.map((stage) => ({ stageId: stage.stageId, status: stage.status })),
    cuttingParts: order.cuttingParts.map((part) => ({ cuttingPartId: part.cuttingPartId, status: part.status })),
  }));
  const doneCount = (status: ProductionTaskStatus): number | null => (status === 'Done' ? order.quantity : 0);
  return {
    ...order,
    units,
    stages: order.stages.map((stage) => ({ ...stage, doneCount: doneCount(stage.status) })),
    cuttingParts: order.cuttingParts.map((part) => ({ ...part, doneCount: doneCount(part.status) })),
  };
}

export function withStageStatus(order: OrderDto, code: string, status: ProductionTaskStatus): OrderDto {
  return { ...order, stages: order.stages.map((stage) => (stage.code === code ? { ...stage, status } : stage)) };
}
