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

  it.each(['Todo', 'InProgress', 'Done', 'NotApplicable'] as const)('dla statusu %s pokazuje ikonę tego statusu zamiast tekstu', (status) => {
    const { button } = create(status);

    expect(button.dataset['status']).toBe(status);
    expect(button.querySelector(`app-status-icon.${status} svg`)).not.toBeNull();
    expect(button.textContent?.trim()).toBe('');
  });

  it('opisuje stan dla czytników ekranu po polsku', () => {
    expect(create('InProgress').button.getAttribute('aria-label')).toBe('Etap W: W trakcie');
  });

  it('dla detali nazywa pośredni status „Przygotowane do wycięcia”, a dla etapów „W trakcie”', () => {
    const fixture = TestBed.createComponent(StatusCell);
    fixture.componentRef.setInput('status', 'InProgress');
    fixture.componentRef.setInput('kind', 'part');
    fixture.detectChanges();
    const button = (fixture.nativeElement as HTMLElement).querySelector('button') as HTMLButtonElement;

    expect(button.title).toBe('Przygotowane do wycięcia');

    fixture.componentRef.setInput('kind', 'stage');
    fixture.detectChanges();

    expect(button.title).toBe('W trakcie');
  });

  it('dodaje opis części do tooltipu, gdy jest podany', () => {
    const fixture = TestBed.createComponent(StatusCell);
    fixture.componentRef.setInput('status', 'Done');
    fixture.componentRef.setInput('tooltip', 'S – Spirala (CNC)');
    fixture.detectChanges();

    const button = (fixture.nativeElement as HTMLElement).querySelector('button') as HTMLButtonElement;

    expect(button.title).toBe('S – Spirala (CNC): Gotowe');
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
