import { CNC_LINKS, CNC_PARTS, makeCncOrder } from '../testing/fixtures';
import { buildCncColumns, pickCell } from './cnc-columns';

describe('buildCncColumns', () => {
  const labels = (fanTypeCode: string): readonly string[] =>
    buildCncColumns(CNC_PARTS, CNC_LINKS, fanTypeCode).map((column) => column.label);

  const all = ['Ł', 'TW', 'S', 'TW2', 'TN', 'BN', 'PNK', 'Kszt'];

  it('w widoku „Wszystkie” daje osobną kolumnę dla każdej części, bez grupowania', () => {
    expect(labels('')).toEqual(all);
    expect(labels('').some((label) => label.includes('/'))).toBe(false);
  });

  it('dla WP pokazuje tylko części przypisane do WP', () => {
    expect(labels('WP')).toEqual(['Ł', 'TW', 'S', 'TN', 'BN', 'Kszt']);
  });

  it('dla WPM pokazuje tylko części przypisane do WPM', () => {
    expect(labels('WPM')).toEqual(['Ł', 'TW', 'TW2', 'TN', 'PNK', 'Kszt']);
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
    expect(buildCncColumns(shuffled, CNC_LINKS, 'WPM').map((column) => column.label)).toEqual(['Ł', 'TW', 'TW2', 'TN', 'PNK', 'Kszt']);
  });

  it('buduje tooltipy z pełną nazwą i oznaczeniem CNC', () => {
    const columns = buildCncColumns(CNC_PARTS, CNC_LINKS, '');

    expect(columns[0].title).toBe('Ł – Łopatki (CNC)');
    expect(columns[2].title).toBe('S – Spirala (CNC)');
    expect(columns[7].title).toBe('Kszt – Kształtka');
  });

  it('pomija przypisania niedomyślne', () => {
    const links = CNC_LINKS.map((link) => (link.fanTypeCode === 'WP' ? { ...link, isDefault: false } : link));

    expect(buildCncColumns(CNC_PARTS, links, 'WP').map((column) => column.label)).toEqual(all);
  });
});

describe('pickCell', () => {
  const columns = buildCncColumns(CNC_PARTS, CNC_LINKS, '');
  const column = (code: string) => columns.find((candidate) => candidate.label === code)!;

  it('zwraca część zamówienia odpowiadającą kolumnie wraz z tooltipem', () => {
    const cell = pickCell(column('Ł'), makeCncOrder('WP'));

    expect(cell?.part.code).toBe('Ł');
    expect(cell?.title).toBe('Ł – Łopatki (CNC)');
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
