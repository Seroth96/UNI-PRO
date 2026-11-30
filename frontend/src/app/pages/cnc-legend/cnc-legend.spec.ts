import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FanTypePartDto } from '../../models/api.models';
import { CNC_LINKS, CNC_PARTS, DICTIONARY } from '../../testing/fixtures';
import { CncLegend } from './cnc-legend';

describe('CncLegend', () => {
  function create(links: readonly FanTypePartDto[] = CNC_LINKS): ComponentFixture<CncLegend> {
    const fixture = TestBed.createComponent(CncLegend);
    fixture.componentRef.setInput('cuttingParts', CNC_PARTS);
    fixture.componentRef.setInput('fanTypeParts', links);
    fixture.componentRef.setInput('fanTypes', DICTIONARY.fanTypes);
    fixture.detectChanges();
    return fixture;
  }

  const root = (fixture: ComponentFixture<CncLegend>): HTMLElement => fixture.nativeElement as HTMLElement;
  const text = (element: Element | null | undefined): string => element?.textContent?.replace(/\s+/g, ' ').trim() ?? '';

  it('jest widoczna od razu, bez żadnego przycisku', () => {
    const fixture = create();

    expect(root(fixture).querySelector('.legend')).not.toBeNull();
    expect(root(fixture).querySelector('button')).toBeNull();
  });

  it('pokazuje cztery statusy z ikonami i polskimi opisami', () => {
    const fixture = create();

    const items = Array.from(root(fixture).querySelectorAll('.status'));

    expect(items.map(text)).toEqual(['Do zrobienia', 'Przygotowane do wycięcia', 'Gotowe', 'Nie dotyczy']);
    expect(items.map((item) => item.querySelector('app-status-icon')?.className)).toEqual(['Todo', 'InProgress', 'Done', 'NotApplicable']);
  });

  it('generuje wszystkie części ze słownika w kolejności displayOrder', () => {
    const fixture = create();

    const codes = Array.from(root(fixture).querySelectorAll('.parts li b')).map(text);

    expect(codes).toEqual(['Ł', 'TW', 'S', 'TW2', 'TN', 'BN', 'PNK', 'Kszt']);
  });

  it('pokazuje pełną nazwę i znacznik CNC tylko dla części CNC', () => {
    const fixture = create();

    const items = Array.from(root(fixture).querySelectorAll('.parts li'));

    expect(text(items[0])).toBe('Ł Łopatki CNC');
    expect(items[0].querySelector('.cnc')?.textContent?.trim()).toBe('CNC');
    expect(items[7].querySelector('.cnc')).toBeNull();
    expect(text(items[7])).toBe('Kszt Kształtka');
  });

  it('w tooltipie wskazuje typy, dla których część jest domyślna', () => {
    const fixture = create();

    const items = Array.from(root(fixture).querySelectorAll<HTMLElement>('.parts li'));

    expect(items[0].title).toBe('Domyślnie dla typów: WP, WPM');
    expect(items[2].title).toBe('Domyślnie dla typów: WP');
    expect(items[3].title).toBe('Domyślnie dla typów: WPM');
  });

  it('dla części bez przypisań pisze, że nie ma domyślnych typów', () => {
    const fixture = create([]);

    expect(root(fixture).querySelector<HTMLElement>('.parts li')?.title).toBe('Brak domyślnych typów');
  });
});
