import { OrderDto } from '../models/api.models';
import { CNC_LINKS, CNC_PARTS, DICTIONARY, makeCncOrder, makeOrder } from '../testing/fixtures';
import { buildCncColumns, pickCell } from './cnc-columns';
import { materialBadge } from './material-badge';

describe('oznaczanie usuniętych elementów', () => {
  const withRemovedPart = (order: OrderDto, code: string): OrderDto => ({
    ...order,
    cuttingParts: [
      ...order.cuttingParts,
      { cuttingPartId: 99, code, name: 'Stara część', isCnc: true, displayOrder: 3.5, columnGroup: null, status: 'Done', isRemoved: true, doneCount: null },
    ],
  });

  describe('materialBadge', () => {
    it('nie pokazuje znaczka dla domyślnego materiału', () => {
      expect(materialBadge(makeOrder(), DICTIONARY.materials)).toBeNull();
    });

    it('pokazuje znaczek materiału ze słownika spoza domyślnego', () => {
      const badge = materialBadge(makeOrder({ materialId: 2, materialCode: '304', materialName: 'Stal nierdzewna 304' }), DICTIONARY.materials);

      expect(badge).toEqual({ code: '304', title: 'Stal nierdzewna 304', removed: false });
    });

    it('pokazuje znaczek usuniętego materiału, nawet gdy nie ma go już w słowniku', () => {
      const order = makeOrder({ materialId: 9, materialCode: 'X9', materialName: 'Stary materiał', materialRemoved: true });

      expect(materialBadge(order, DICTIONARY.materials)).toEqual({
        code: 'X9',
        title: 'Stary materiał (usunięty ze słownika)',
        removed: true,
      });
    });
  });

  describe('buildCncColumns', () => {
    it('dodaje kolumnę usuniętej części, gdy wyświetlane zamówienie ma ją w statusie innym niż „Nie dotyczy”', () => {
      const orders = [withRemovedPart(makeCncOrder('WP'), 'STR')];

      const columns = buildCncColumns(CNC_PARTS, CNC_LINKS, 'WP', orders);

      expect(columns.map((column) => column.label)).toEqual(['Ł', 'TW', 'S', 'STR', 'TN', 'BN', 'Kszt']);
      const removed = columns.find((column) => column.removed);
      expect(removed?.title).toContain('usunięty ze słownika');
      expect(columns.filter((column) => column.removed)).toHaveLength(1);
    });

    it('nie dubluje kolumny usuniętej części dla wielu zamówień i pozwala wybrać jej komórkę', () => {
      const orders = [withRemovedPart(makeCncOrder('WP'), 'STR'), withRemovedPart(makeCncOrder('WP', { id: 2 }), 'STR')];

      const columns = buildCncColumns(CNC_PARTS, CNC_LINKS, '', orders);
      const removedColumn = columns.find((column) => column.removed);

      expect(columns.filter((column) => column.removed)).toHaveLength(1);
      expect(removedColumn && pickCell(removedColumn, orders[1])?.part.status).toBe('Done');
    });

    it('bez zamówień z usuniętymi częściami nie dodaje żadnych kolumn', () => {
      const columns = buildCncColumns(CNC_PARTS, CNC_LINKS, 'WP', [makeCncOrder('WP')]);

      expect(columns.some((column) => column.removed)).toBe(false);
    });
  });
});
