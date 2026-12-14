import { OrderDto, ProductionTaskStatus } from '../models/api.models';
import { CNC_PARTS, makeCncOrder, makeOrder, makeUnits, withPartStatus } from '../testing/fixtures';
import { currentMonth } from './date-utils';
import {
  aggregateStatus,
  isCncDone,
  mergeSavedStage,
  replaceOrder,
  setPartStatus,
  setStageStatus,
  setUnitPartStatus,
  setUnitStageStatus,
  showProgress,
} from './order-units';
import { UnitExpansion } from './unit-expansion';

describe('order-units', () => {
  const order = () => makeUnits(makeOrder({ quantity: 3 }));
  const stage = (value: ReturnType<typeof order>, id = 1) => value.stages.find((candidate) => candidate.stageId === id);

  describe('aggregateStatus', () => {
    it.each([
      [['Done', 'Done'], 'Done'],
      [['NotApplicable', 'NotApplicable'], 'NotApplicable'],
      [['Todo', 'Todo'], 'Todo'],
      [['Todo', 'Done'], 'InProgress'],
      [['InProgress', 'InProgress'], 'InProgress'],
      [['Done', 'NotApplicable'], 'InProgress'],
    ] as const)('%j daje %s', (statuses, expected) => {
      expect(aggregateStatus(statuses)).toBe(expected);
    });
  });

  describe('setStageStatus', () => {
    it('ustawia status wiersza głównego i wszystkich sztuk oraz liczy wykonane', () => {
      const done = setStageStatus(order(), 1, 'Done');

      expect(stage(done)?.status).toBe('Done');
      expect(stage(done)?.doneCount).toBe(3);
      expect(done.units.every((unit) => unit.stages.find((candidate) => candidate.stageId === 1)?.status === 'Done')).toBe(true);
      expect(stage(setStageStatus(done, 1, 'Todo'))?.doneCount).toBe(0);
    });

    it('dla zamówienia jednosztukowego zmienia tylko wiersz główny i nie ustawia licznika', () => {
      const single = setStageStatus(makeOrder(), 1, 'Done');

      expect(stage(single)?.status).toBe('Done');
      expect(stage(single)?.doneCount).toBeNull();
      expect(single.units).toEqual([]);
    });
  });

  describe('setUnitStageStatus', () => {
    it('przelicza wiersz główny i licznik po zmianie jednej sztuki', () => {
      let current = setUnitStageStatus(order(), 1, 1, 'Done');
      expect(stage(current)?.status).toBe('InProgress');
      expect(stage(current)?.doneCount).toBe(1);

      current = setUnitStageStatus(setUnitStageStatus(current, 2, 1, 'Done'), 3, 1, 'Done');
      expect(stage(current)?.status).toBe('Done');
      expect(stage(current)?.doneCount).toBe(3);

      current = setUnitStageStatus(current, 2, 1, 'Todo');
      expect(stage(current)?.status).toBe('InProgress');
      expect(stage(current)?.doneCount).toBe(2);
    });

    it('nie zmienia innych etapów ani innych sztuk', () => {
      const current = setUnitStageStatus(order(), 2, 3, 'InProgress');

      expect(stage(current, 1)?.status).toBe('Todo');
      expect(current.units[0].stages.every((candidate) => candidate.status === 'Todo')).toBe(true);
      expect(current.units[1].stages.find((candidate) => candidate.stageId === 3)?.status).toBe('InProgress');
    });
  });

  describe('części CNC', () => {
    const partOrder = () => makeUnits(makeCncOrder('WP', { quantity: 2 }));
    const partId = CNC_PARTS[0].id;
    const part = (value: ReturnType<typeof partOrder>) => value.cuttingParts.find((candidate) => candidate.cuttingPartId === partId);

    it('status głównej części nadpisuje wszystkie sztuki', () => {
      const done = setPartStatus(partOrder(), partId, 'Done');

      expect(part(done)?.doneCount).toBe(2);
      expect(done.units.every((unit) => unit.cuttingParts.find((candidate) => candidate.cuttingPartId === partId)?.status === 'Done')).toBe(true);
    });

    it('status sztuki przelicza wiersz główny części', () => {
      const current = setUnitPartStatus(partOrder(), 1, partId, 'Done');

      expect(part(current)?.status).toBe('InProgress');
      expect(part(current)?.doneCount).toBe(1);
      expect(part(setUnitPartStatus(current, 2, partId, 'Done'))?.status).toBe('Done');
    });
  });

  describe('mergeSavedStage', () => {
    it('przyjmuje status, datę ukończenia i licznik z odpowiedzi serwera', () => {
      const merged = mergeSavedStage(order(), {
        stageId: 8,
        code: 'GOT',
        name: 'Etap GOT',
        displayOrder: 8,
        status: 'Done',
        completedAt: '2026-11-30T10:00:00Z',
        doneCount: 3,
      });

      expect(stage(merged, 8)?.completedAt).toBe('2026-11-30T10:00:00Z');
      expect(stage(merged, 8)?.doneCount).toBe(3);
    });
  });

  describe('canDelete po zmianie statusu', () => {
    const month = currentMonth(new Date());
    const current = (quantity = 1) => makeUnits(makeOrder({ quantity, productionMonth: month, canDelete: true }));

    it('chowa możliwość usunięcia, gdy etap, część lub sztuka dostaje status „Done”', () => {
      expect(setStageStatus(current(), 1, 'Done').canDelete).toBe(false);
      expect(setPartStatus(makeCncOrder('WP', { productionMonth: month, canDelete: true }), CNC_PARTS[0].id, 'Done').canDelete).toBe(false);
      expect(setUnitStageStatus(current(3), 2, 1, 'Done').canDelete).toBe(false);
    });

    it('przywraca możliwość usunięcia po wycofaniu wszystkich „Done”', () => {
      const done = setStageStatus(current(), 1, 'Done');

      expect(setStageStatus(done, 1, 'Todo').canDelete).toBe(true);
      expect(setStageStatus(done, 1, 'InProgress').canDelete).toBe(true);
    });

    it('status „W trakcie” nie blokuje usunięcia', () => {
      expect(setStageStatus(current(), 1, 'InProgress').canDelete).toBe(true);
      expect(setUnitStageStatus(current(3), 1, 1, 'InProgress').canDelete).toBe(true);
    });

    it('nie pozwala usunąć zamówienia z poprzedniego miesiąca ani w trakcie wysyłki', () => {
      const past = makeOrder({ productionMonth: '2000-01', canDelete: false });
      const shipping = makeOrder({ productionMonth: month, shippingStatus: 'ReadyToShip', canDelete: false });

      expect(setStageStatus(past, 1, 'Todo').canDelete).toBe(false);
      expect(setStageStatus(shipping, 1, 'Todo').canDelete).toBe(false);
    });
  });

  describe('replaceOrder', () => {
    it('podmienia tylko zamówienie o tym samym id', () => {
      const result = replaceOrder([makeOrder({ id: 1, orderNumber: 4 }), makeOrder({ id: 2, orderNumber: 5 })], makeOrder({ id: 1, orderNumber: 4, company: 'NOWA' }));

      expect(result.map((order) => order.orderNumber)).toEqual([4, 5]);
      expect(result.map((order) => order.company)).toEqual(['NOWA', 'KLIENT-A']);
    });

    it('zachowuje numer LP z tabeli, gdy odpowiedź pojedynczego zamówienia ma numer z innego miesiąca', () => {
      const result = replaceOrder([makeOrder({ id: 1, orderNumber: 21 })], makeOrder({ id: 1, orderNumber: 8, company: 'NOWA' }));

      expect(result[0].orderNumber).toBe(21);
      expect(result[0].company).toBe('NOWA');
    });
  });

  describe('showProgress', () => {
    it('pokazuje licznik tylko dla częściowo wykonanych zamówień wielosztukowych', () => {
      expect(showProgress({ quantity: 12 }, 5)).toBe(true);
      expect(showProgress({ quantity: 12 }, 0)).toBe(false);
      expect(showProgress({ quantity: 12 }, 12)).toBe(false);
      expect(showProgress({ quantity: 12 }, null)).toBe(false);
      expect(showProgress({ quantity: 1 }, 1)).toBe(false);
    });
  });

  describe('UnitExpansion', () => {
    it('przełącza pojedyncze zamówienia i wszystkie wielosztukowe naraz', () => {
      const view = new UnitExpansion();
      const orders = [makeUnits(makeOrder({ id: 1, quantity: 2 })), makeOrder({ id: 2, quantity: 1 }), makeUnits(makeOrder({ id: 3, quantity: 5 }))];

      view.toggle(1);
      expect(view.isExpanded(1)).toBe(true);
      expect(view.allExpanded(orders)).toBe(false);

      view.toggleAll(orders);
      expect(view.isExpanded(3)).toBe(true);
      expect(view.isExpanded(2)).toBe(false);
      expect(view.allExpanded(orders)).toBe(true);

      view.toggleAll(orders);
      expect(view.expanded().size).toBe(0);
    });

    it('opcja druku sztuk jest domyślnie wyłączona', () => {
      expect(new UnitExpansion().printUnits()).toBe(false);
    });
  });

  describe('isCncDone', () => {
    const withRequired = (status: ProductionTaskStatus, quantity = 1): OrderDto => {
      const base = makeCncOrder('WP', { quantity });
      return {
        ...base,
        cuttingParts: base.cuttingParts.map((part) => (part.status === 'NotApplicable' ? part : { ...part, status })),
      };
    };

    it('jest prawdą, gdy wszystkie części inne niż „Nie dotyczy” są gotowe', () => {
      expect(isCncDone(withRequired('Done'))).toBe(true);
    });

    it.each(['Todo', 'InProgress'] as const)('jest fałszem, gdy choć jedna wymagana część ma status %s', (status) => {
      expect(isCncDone(withPartStatus(withRequired('Done'), 'TW', status))).toBe(false);
    });

    it('jest prawdą bez żadnej wymaganej części, bo nie ma nic do wycięcia', () => {
      expect(isCncDone(makeCncOrder('WT', { quantity: 1 }))).toBe(true);
      expect(isCncDone(makeUnits(makeCncOrder('WT', { quantity: 2 })))).toBe(true);
      expect(isCncDone(makeOrder({ quantity: 1, cuttingParts: [] }))).toBe(true);
    });

    it('liczy faktyczne statusy w zamówieniu, a nie przypisania domyślne typu', () => {
      expect(isCncDone(withPartStatus(withRequired('Done'), 'PNK', 'Todo'))).toBe(false);
      expect(isCncDone(withPartStatus(withRequired('Done'), 'TW', 'NotApplicable'))).toBe(true);
      expect(isCncDone(withPartStatus(makeCncOrder('WT', { quantity: 1 }), 'TW', 'Done'))).toBe(true);
    });

    it('dla wielu sztuk wymaga gotowości każdej sztuki', () => {
      const done = makeUnits(withRequired('Done', 3));
      expect(isCncDone(done)).toBe(true);
      expect(isCncDone(setUnitPartStatus(done, 3, 1, 'InProgress'))).toBe(false);
      expect(isCncDone(setUnitPartStatus(done, 3, 1, 'NotApplicable'))).toBe(false);
    });

    it('dla wielu sztuk nie ufa samemu wierszowi głównemu', () => {
      const done = makeUnits(withRequired('Done', 3));
      const stale = setUnitPartStatus(done, 2, 1, 'Todo');
      expect(isCncDone({ ...stale, cuttingParts: done.cuttingParts })).toBe(false);
      expect(isCncDone({ ...done, units: done.units.slice(0, 2) })).toBe(false);
    });
  });
});
