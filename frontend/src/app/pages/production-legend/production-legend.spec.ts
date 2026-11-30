import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DICTIONARY, STAGES } from '../../testing/fixtures';
import { ProductionLegend } from './production-legend';

describe('ProductionLegend', () => {
  function create(stages = DICTIONARY.productionStages): ComponentFixture<ProductionLegend> {
    const fixture = TestBed.createComponent(ProductionLegend);
    fixture.componentRef.setInput('stages', stages);
    fixture.detectChanges();
    return fixture;
  }

  const root = (fixture: ComponentFixture<ProductionLegend>): HTMLElement => fixture.nativeElement as HTMLElement;
  const text = (element: Element | null | undefined): string => element?.textContent?.replace(/\s+/g, ' ').trim() ?? '';

  it('jest widoczna od razu, bez przycisków', () => {
    const fixture = create();

    expect(root(fixture).querySelector('.legend')).not.toBeNull();
    expect(root(fixture).querySelector('button')).toBeNull();
  });

  it('pokazuje cztery statusy z ikonami i polskimi opisami', () => {
    const items = Array.from(root(create()).querySelectorAll('.status'));

    expect(items.map(text)).toEqual(['Do zrobienia', 'W trakcie', 'Gotowe', 'Nie dotyczy']);
    expect(items.map((item) => item.querySelector('app-status-icon')?.className)).toEqual(['Todo', 'InProgress', 'Done', 'NotApplicable']);
  });

  it('wypisuje wszystkie etapy ze słownika ze skrótem i pełną nazwą', () => {
    const items = Array.from(root(create()).querySelectorAll('.stages li'));

    expect(items.map((item) => [text(item.querySelector('b')), text(item.querySelector('span'))])).toEqual(
      STAGES.map((stage) => [stage.code, stage.name]),
    );
  });

  it('sortuje etapy według displayOrder', () => {
    const reversed = [...STAGES].reverse();

    const codes = Array.from(root(create(reversed)).querySelectorAll('.stages li b')).map(text);

    expect(codes).toEqual(STAGES.map((stage) => stage.code));
  });
});
