import { CNC_LINKS, CNC_PARTS, makeCncOrder } from '../testing/fixtures';
import { buildCncColumns, pickCell, zoneSpans, zoneStarts } from './cnc-columns';

describe('buildCncColumns', () => {
  const labels = (fanTypeCode: string): readonly string[] =>
    buildCncColumns(CNC_PARTS, CNC_LINKS, fanTypeCode).map((column) => column.label);

  const all = ['Ł', 'TW', 'TN', 'Kszt', 'S', 'BN', 'TW2', 'PNK'];
  const byOrder = ['Ł', 'TW', 'S', 'TW2', 'TN', 'BN', 'PNK', 'Kszt'];

  it('w widoku „Wszystkie” daje osobną kolumnę dla każdej części, bez grupowania', () => {
    expect(labels('')).toEqual(all);
    expect(labels('').some((label) => label.includes('/'))).toBe(false);
  });

  it('dla WP pokazuje tylko części przypisane do WP', () => {
    expect(labels('WP')).toEqual(['Ł', 'TW', 'TN', 'Kszt', 'S', 'BN']);
  });

  it('dla WPM pokazuje tylko części przypisane do WPM', () => {
    expect(labels('WPM')).toEqual(['Ł', 'TW', 'TN', 'Kszt', 'TW2', 'PNK']);
  });

  it.each(['WT', 'USLUGA', 'XYZ'])('dla typu bez przypisanych części (%s) pokazuje wszystkie części', (code) => {
    expect(labels(code)).toEqual(all);
  });

  it('dla WT korzysta z przypisań ze słownika tak samo jak dla pozostałych typów', () => {
    const transportLinks = [
      ...CNC_LINKS,
      { fanTypeId: 4, fanTypeCode: 'WT', cuttingPartId: 1, cuttingPartCode: 'Ł', isDefault: true },
      { fanTypeId: 4, fanTypeCode: 'WT', cuttingPartId: 5, cuttingPartCode: 'TN', isDefault: true },
    ];

    expect(buildCncColumns(CNC_PARTS, transportLinks, 'WT').map((column) => column.label)).toEqual(['Ł', 'TN']);
  });

  it('sortuje po displayOrder niezależnie od kolejności wejściowej', () => {
    const shuffled = [...CNC_PARTS].reverse();

    expect(buildCncColumns(shuffled, CNC_LINKS, '').map((column) => column.label)).toEqual(all);
    expect(buildCncColumns(shuffled, CNC_LINKS, 'WPM').map((column) => column.label)).toEqual(['Ł', 'TW', 'TN', 'Kszt', 'TW2', 'PNK']);
  });

  it('buduje tooltipy z kodem i pełną nazwą części', () => {
    const columns = buildCncColumns(CNC_PARTS, CNC_LINKS, '');

    expect(columns[0].title).toBe('Ł – Łopatki');
    expect(columns[4].title).toBe('S – Spirala');
    expect(columns[3].title).toBe('Kszt – Kształtka');
  });

  it('pomija przypisania niedomyślne', () => {
    const links = CNC_LINKS.map((link) => (link.fanTypeCode === 'WP' ? { ...link, isDefault: false } : link));

    expect(buildCncColumns(CNC_PARTS, links, 'WP').map((column) => column.label)).toEqual(byOrder);
  });
});

describe('strefy kolumn', () => {
  const link = (fanTypeCode: string, cuttingPartId: number) => ({ fanTypeId: 0, fanTypeCode, cuttingPartId, cuttingPartCode: '', isDefault: true });
  const extra = { id: 99, code: 'X', name: 'Nowa', displayOrder: 0, columnGroup: null };
  const zoneOfExtra = (...types: string[]): string =>
    buildCncColumns([...CNC_PARTS, extra], [...CNC_LINKS, ...types.map((type) => link(type, extra.id))], '').find((column) => column.part.id === extra.id)!.zone;

  it.each([
    [[], 'base'],
    [['WP'], 'base'],
    [['WT'], 'base'],
    [['WP', 'WT'], 'base'],
    [['WPM'], 'tail'],
    [['WPM', 'WT'], 'tail'],
    [['WP', 'WPM'], 'common'],
    [['WP', 'WPM', 'WT'], 'common'],
  ])('część przypisaną do %j umieszcza w strefie %s', (types, zone) => {
    expect(zoneOfExtra(...types)).toBe(zone);
  });

  it('w obrębie strefy zachowuje displayOrder', () => {
    const columns = buildCncColumns([...CNC_PARTS, extra], CNC_LINKS, '');

    expect(columns.map((column) => column.label)).toEqual(['Ł', 'TW', 'TN', 'Kszt', 'X', 'S', 'BN', 'TW2', 'PNK']);
  });

  it.each(['WP', 'WPM'])('bez przypisań typu %s wszystko trafia do jednej strefy w kolejności displayOrder', (missing) => {
    const columns = buildCncColumns(CNC_PARTS, CNC_LINKS.filter((item) => item.fanTypeCode !== missing), '');

    expect(zoneSpans(columns)).toEqual([{ zone: 'base', label: 'WP / inne', span: 8 }]);
    expect(columns.map((column) => column.label)).toEqual(['Ł', 'TW', 'S', 'TW2', 'TN', 'BN', 'PNK', 'Kszt']);
    expect(zoneStarts(columns).size).toBe(0);
  });

  it('kolumnę usuniętej części ustawia w strefie „WP / inne”, bo słownik nie ma już jej przypisań', () => {
    const order = makeCncOrder('WPM');
    const removed = { ...order.cuttingParts[0], cuttingPartId: 50, code: 'OLD', displayOrder: 1, isRemoved: true };

    const columns = buildCncColumns(CNC_PARTS, CNC_LINKS, '', [{ cuttingParts: [removed] }]);

    expect(columns.map((column) => column.label)).toEqual(['Ł', 'TW', 'TN', 'Kszt', 'OLD', 'S', 'BN', 'TW2', 'PNK']);
    expect(columns[4].removed).toBe(true);
  });
});

describe('pickCell', () => {
  const columns = buildCncColumns(CNC_PARTS, CNC_LINKS, '');
  const column = (code: string) => columns.find((candidate) => candidate.label === code)!;

  it('zwraca część zamówienia odpowiadającą kolumnie wraz z tooltipem', () => {
    const cell = pickCell(column('Ł'), makeCncOrder('WP'));

    expect(cell?.part.code).toBe('Ł');
    expect(cell?.title).toBe('Ł – Łopatki');
    expect(cell?.part.status).toBe('Todo');
  });

  it('dla części niedotyczącej typu zwraca ją ze statusem „Nie dotyczy”', () => {
    expect(pickCell(column('TW2'), makeCncOrder('WP'))?.part.status).toBe('NotApplicable');
    expect(pickCell(column('S'), makeCncOrder('WPM'))?.part.status).toBe('NotApplicable');
  });

  it('dla każdej części wybiera dokładnie tę część, a nie inną z pary', () => {
    const order = makeCncOrder('WPM');

    expect(pickCell(column('S'), order)?.part.code).toBe('S');
    expect(pickCell(column('TW2'), order)?.part.code).toBe('TW2');
    expect(pickCell(column('TW2'), order)?.part.status).toBe('Todo');
  });

  it('zwraca null, gdy zamówienie nie ma tej części', () => {
    expect(pickCell(column('Ł'), makeCncOrder('WP', { cuttingParts: [] }))).toBeNull();
  });
});
