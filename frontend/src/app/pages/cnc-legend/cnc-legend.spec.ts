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

  it('generuje wszystkie części ze słownika w strefach jak w tabeli', () => {
    const fixture = create();

    const codes = Array.from(root(fixture).querySelectorAll('.parts li b')).map(text);

    expect(codes).toEqual(['Ł', 'TW', 'TN', 'Kszt', 'S', 'BN', 'TW2', 'PNK']);
    expect(Array.from(root(fixture).querySelectorAll('.zone-group h3')).map(text)).toEqual(['Wspólne', 'WP / inne', 'WPM']);
  });

  it('pokazuje kod i pełną nazwę części bez znacznika CNC', () => {
    const fixture = create();

    const items = Array.from(root(fixture).querySelectorAll('.parts li'));

    expect(text(items[0])).toContain('Łopatki');
    expect(text(items[0])).not.toContain('CNC');
    expect(items[0].querySelector('.cnc')).toBeNull();
    expect(text(items[3])).toBe('KsztKształtka');
  });

  it('w tooltipie wskazuje typy, dla których część jest domyślna', () => {
    const fixture = create();

    const items = Array.from(root(fixture).querySelectorAll<HTMLElement>('.parts li'));

    expect(items[0].title).toBe('Domyślnie dla typów: WP, WPM');
    expect(items[4].title).toBe('Domyślnie dla typów: WP');
    expect(items[6].title).toBe('Domyślnie dla typów: WPM');
  });

  it('dla części bez przypisań pisze, że nie ma domyślnych typów', () => {
    const fixture = create([]);

    expect(root(fixture).querySelector<HTMLElement>('.parts li')?.title).toBe('Brak domyślnych typów');
  });
});
