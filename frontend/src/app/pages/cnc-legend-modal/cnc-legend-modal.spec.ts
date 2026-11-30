import { FanTypePartDto } from '../../models/api.models';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { CNC_LINKS, CNC_PARTS, DICTIONARY } from '../../testing/fixtures';
import { CncLegendModal } from './cnc-legend-modal';

describe('CncLegendModal', () => {
  function create(links: readonly FanTypePartDto[] = CNC_LINKS): ComponentFixture<CncLegendModal> {
    const fixture = TestBed.createComponent(CncLegendModal);
    fixture.componentRef.setInput('cuttingParts', CNC_PARTS);
    fixture.componentRef.setInput('fanTypeParts', links);
    fixture.componentRef.setInput('fanTypes', DICTIONARY.fanTypes);
    fixture.detectChanges();
    return fixture;
  }

  const root = (fixture: ComponentFixture<CncLegendModal>): HTMLElement => fixture.nativeElement as HTMLElement;

  const rowCells = (fixture: ComponentFixture<CncLegendModal>, code: string): string[] => {
    const row = Array.from(root(fixture).querySelectorAll('tbody tr')).find((candidate) => candidate.querySelector('td.code')?.textContent?.trim() === code);
    return Array.from(row?.querySelectorAll('td') ?? []).map((cell) => cell.textContent?.trim() ?? '');
  };

  it('generuje wiersze ze słownika w kolejności displayOrder', () => {
    const fixture = create();

    const codes = Array.from(root(fixture).querySelectorAll('tbody td.code')).map((cell) => cell.textContent?.trim());

    expect(codes).toEqual(['Ł', 'TW', 'S', 'TW2', 'TN', 'BN', 'PNK', 'Kszt']);
  });

  it('pokazuje pełną nazwę, oznaczenie CNC i typy, dla których część jest domyślna', () => {
    const fixture = create();

    expect(rowCells(fixture, 'Ł')).toEqual(['Ł', 'Łopatki', 'tak', 'WP, WPM']);
    expect(rowCells(fixture, 'S')).toEqual(['S', 'Spirala', 'tak', 'WP']);
    expect(rowCells(fixture, 'TW2')).toEqual(['TW2', 'Tarcza wlotowa druga WPM', 'tak', 'WPM']);
    expect(rowCells(fixture, 'Kszt')).toEqual(['Kszt', 'Kształtka', 'nie', 'WP, WPM']);
  });

  it('pokazuje myślnik dla części bez domyślnych przypisań', () => {
    const fixture = create([]);

    expect(rowCells(fixture, 'S')[3]).toBe('—');
  });

  it('opisuje cztery symbole statusu po polsku', () => {
    const fixture = create();

    const items = Array.from(root(fixture).querySelectorAll('.statuses li')).map((item) => item.textContent?.replace(/\s+/g, ' ').trim());

    expect(items).toEqual(['☐ Do zrobienia', '/ W trakcie', 'X Gotowe', '— Nie dotyczy']);
  });

  it('emituje zamknięcie przyciskiem i klawiszem Escape', () => {
    const fixture = create();
    let closed = 0;
    fixture.componentInstance.closed.subscribe(() => closed++);

    root(fixture).querySelector<HTMLButtonElement>('header button')?.click();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));

    expect(closed).toBe(2);
  });
});
