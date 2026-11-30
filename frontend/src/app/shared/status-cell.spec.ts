import { TestBed } from '@angular/core/testing';
import { ProductionTaskStatus } from '../models/api.models';
import { StatusCell } from './status-cell';

describe('StatusCell', () => {
  function create(status: ProductionTaskStatus, disabled = false) {
    const fixture = TestBed.createComponent(StatusCell);
    fixture.componentRef.setInput('status', status);
    fixture.componentRef.setInput('label', 'Etap W');
    fixture.componentRef.setInput('disabled', disabled);
    fixture.detectChanges();
    const button = (fixture.nativeElement as HTMLElement).querySelector('button') as HTMLButtonElement;
    return { fixture, button };
  }

  it.each([
    ['Todo', '☐'],
    ['InProgress', '/'],
    ['Done', 'X'],
    ['NotApplicable', '—'],
  ] as const)('dla statusu %s pokazuje symbol %s', (status, symbol) => {
    expect(create(status).button.textContent?.trim()).toBe(symbol);
  });

  it('opisuje stan dla czytników ekranu po polsku', () => {
    expect(create('InProgress').button.getAttribute('aria-label')).toBe('Etap W: W trakcie');
  });

  it('po kliknięciu emituje następny status z cyklu', () => {
    const { fixture, button } = create('Done');
    const emitted: ProductionTaskStatus[] = [];
    fixture.componentInstance.changed.subscribe((status) => emitted.push(status));

    button.click();

    expect(emitted).toEqual(['NotApplicable']);
  });

  it('nie reaguje na kliknięcie, gdy jest wyłączony', () => {
    const { fixture, button } = create('Todo', true);
    const emitted: ProductionTaskStatus[] = [];
    fixture.componentInstance.changed.subscribe((status) => emitted.push(status));

    button.click();

    expect(emitted).toEqual([]);
  });
});
