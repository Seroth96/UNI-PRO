import { DictionaryDto, OrderDto, ProductionStageDto, ProductionTaskStatus } from '../models/api.models';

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

export function makeOrder(overrides: Partial<OrderDto> = {}): OrderDto {
  return {
    id: 1,
    orderNumber: 1,
    modelOrService: 'WP256/401RD90',
    fanTypeId: 1,
    fanTypeCode: 'WP',
    materialId: 1,
    materialCode: 'CZ',
    materialName: 'Stal czarna',
    company: 'BECZ',
    quantity: 2,
    deadline: '2099-12-31',
    isUrgent: false,
    motorNote: null,
    notes: null,
    productionMonth: '2026-11',
    isArchived: false,
    createdAt: '2026-11-01T10:00:00Z',
    stages: STAGES.map((stage) => ({
      stageId: stage.id,
      code: stage.code,
      name: stage.name,
      displayOrder: stage.displayOrder,
      status: 'Todo' as ProductionTaskStatus,
    })),
    cuttingParts: [],
    ...overrides,
  };
}

export function withStageStatus(order: OrderDto, code: string, status: ProductionTaskStatus): OrderDto {
  return { ...order, stages: order.stages.map((stage) => (stage.code === code ? { ...stage, status } : stage)) };
}
