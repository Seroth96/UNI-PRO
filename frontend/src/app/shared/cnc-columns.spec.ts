import { CNC_LINKS, CNC_PARTS, makeCncOrder, withPartStatus } from '../testing/fixtures';
import { buildCncColumns, pickCell } from './cnc-columns';

describe('buildCncColumns', () => {
  const labels = (fanTypeCode: string): readonly string[] =>
    buildCncColumns(CNC_PARTS, CNC_LINKS, fanTypeCode).map((column) => column.label);

  const grouped = ['Ł', 'TW', 'S / TW2', 'TN', 'BN / PNK', 'Kszt'];

  it('w widoku „Wszystkie” grupuje części po columnGroup i zachowuje kolejność displayOrder', () => {
    expect(labels('')).toEqual(grouped);
  });

  it('dla WP pokazuje tylko części przypisane do WP, każdą w osobnej kolumnie', () => {
    expect(labels('WP')).toEqual(['Ł', 'TW', 'S', 'TN', 'BN', 'Kszt']);
  });

  it('dla WPM pokazuje tylko części przypisane do WPM, każdą w osobnej kolumnie', () => {
    expect(labels('WPM')).toEqual(['Ł', 'TW', 'TW2', 'TN', 'PNK', 'Kszt']);
  });

  it.each(['WT', 'USLUGA', 'XYZ'])('dla typu bez przypisanych części (%s) pokazuje kolumny zgrupowane jak dla „Wszystkie”', (code) => {
    expect(labels(code)).toEqual(grouped);
  });

  it('sortuje po displayOrder niezależnie od kolejności wejściowej', () => {
    const shuffled = [...CNC_PARTS].reverse();

    expect(buildCncColumns(shuffled, CNC_LINKS, '').map((column) => column.label)).toEqual(grouped);
    expect(buildCncColumns(shuffled, CNC_LINKS, 'WPM').map((column) => column.label)).toEqual(['Ł', 'TW', 'TW2', 'TN', 'PNK', 'Kszt']);
  });

  it('buduje tooltipy z pełnymi nazwami, a dla kolumny zgrupowanej z obiema częściami', () => {
    const columns = buildCncColumns(CNC_PARTS, CNC_LINKS, '');

    expect(columns[2].title).toBe('S – Spirala (CNC) / TW2 – Tarcza wlotowa druga WPM (CNC)');
    expect(columns[0].title).toBe('Ł – Łopatki (CNC)');
    expect(columns[5].title).toBe('Kszt – Kształtka');
  });

  it('pomija przypisania niedomyślne', () => {
    const links = CNC_LINKS.map((link) => (link.fanTypeCode === 'WP' ? { ...link, isDefault: false } : link));

    expect(buildCncColumns(CNC_PARTS, links, 'WP').map((column) => column.label)).toEqual(grouped);
  });
});

describe('pickCell', () => {
  const groupColumn = buildCncColumns(CNC_PARTS, CNC_LINKS, '')[2];
  const singleColumn = buildCncColumns(CNC_PARTS, CNC_LINKS, '')[0];

  it('dla WP wybiera w kolumnie zgrupowanej część przypisaną do WP', () => {
    expect(pickCell(groupColumn, makeCncOrder('WP'), CNC_LINKS)?.part.code).toBe('S');
  });

  it('dla WPM wybiera w kolumnie zgrupowanej część przypisaną do WPM', () => {
    expect(pickCell(groupColumn, makeCncOrder('WPM'), CNC_LINKS)?.part.code).toBe('TW2');
  });

  it('dla WT i USLUGA bez rozpoczętych części wybiera pierwszą część z grupy', () => {
    expect(pickCell(groupColumn, makeCncOrder('WT'), CNC_LINKS)?.part.code).toBe('S');
    expect(pickCell(groupColumn, makeCncOrder('USLUGA'), CNC_LINKS)?.part.code).toBe('S');
  });

  it('dla WT i USLUGA wybiera część z grupy, która ma już status inny niż NotApplicable', () => {
    const transport = withPartStatus(makeCncOrder('WT'), 'TW2', 'InProgress');
    const service = withPartStatus(makeCncOrder('USLUGA'), 'S', 'Done');

    expect(pickCell(groupColumn, transport, CNC_LINKS)?.part.code).toBe('TW2');
    expect(pickCell(groupColumn, service, CNC_LINKS)?.part.code).toBe('S');
  });

  it('w kolumnie pojedynczej zwraca tę część z tooltipem z pełną nazwą', () => {
    const cell = pickCell(singleColumn, makeCncOrder('WP'), CNC_LINKS);

    expect(cell?.part.code).toBe('Ł');
    expect(cell?.title).toBe('Ł – Łopatki (CNC)');
    expect(cell?.part.status).toBe('Todo');
  });

  it('zwraca null, gdy zamówienie nie ma żadnej części z kolumny', () => {
    expect(pickCell(groupColumn, makeCncOrder('WP', { cuttingParts: [] }), CNC_LINKS)).toBeNull();
  });
});
