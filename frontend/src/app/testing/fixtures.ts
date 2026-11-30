import { DictionaryDto, OrderDto, ProductionStageDto, ProductionTaskStatus } from '../models/api.models';

export const STAGES: readonly ProductionStageDto[] = ['W', 'Pst', 'Sp', 'Mal/Śr', 'Wy', 'Sil', 'M', 'GOT'].map(
  (code, index) => ({ id: index + 1, code, name: `Etap ${code}`, displayOrder: index + 1 }),
);

export const DICTIONARY: DictionaryDto = {
  fanTypes: [
    { id: 1, code: 'WP', name: 'Wentylator standardowy', displayOrder: 1 },
    { id: 2, code: 'WPM', name: 'Wentylator dwustronny', displayOrder: 2 },
    { id: 3, code: 'USLUGA', name: 'Usługa', displayOrder: 3 },
  ],
  cuttingParts: [],
  fanTypeParts: [],
  productionStages: STAGES,
};

export function makeOrder(overrides: Partial<OrderDto> = {}): OrderDto {
  return {
    id: 1,
    orderNumber: 1,
    modelOrService: 'WP256/401RD90',
    fanTypeId: 1,
    fanTypeCode: 'WP',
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
