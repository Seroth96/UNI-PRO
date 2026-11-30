import { TestBed } from '@angular/core/testing';
import { ProductionTaskStatus } from '../models/api.models';
import { StatusIcon } from './status-icon';

describe('StatusIcon', () => {
  function create(status: ProductionTaskStatus): HTMLElement {
    const fixture = TestBed.createComponent(StatusIcon);
    fixture.componentRef.setInput('status', status);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it.each(['Todo', 'InProgress', 'Done', 'NotApplicable'] as const)('oznacza element klasą statusu %s i ukrywa go przed czytnikami ekranu', (status) => {
    const element = create(status);

    expect(element.classList.contains(status)).toBe(true);
    expect(element.getAttribute('aria-hidden')).toBe('true');
    expect(element.querySelector('svg')).not.toBeNull();
  });

  it('rysuje dla każdego statusu inny kształt, czytelny także na wydruku czarno-białym', () => {
    const shapes = (['Todo', 'InProgress', 'Done', 'NotApplicable'] as const).map((status) => create(status).querySelector('svg')?.innerHTML.replace(/\s+/g, ' ') ?? '');

    expect(new Set(shapes).size).toBe(4);
  });

  it('pusty okrąg oznacza „Do zrobienia”, a wypełniony półokrąg „W trakcie”', () => {
    expect(create('Todo').querySelectorAll('path')).toHaveLength(0);
    expect(create('InProgress').querySelectorAll('path')).toHaveLength(1);
  });

  it('znacznik wyboru pojawia się tylko dla „Gotowe”', () => {
    expect(create('Done').querySelector('path[stroke="#fff"]')).not.toBeNull();
    expect(create('Todo').querySelector('path[stroke="#fff"]')).toBeNull();
    expect(create('NotApplicable').querySelector('path[stroke="#fff"]')).toBeNull();
  });

  it('„Nie dotyczy” to sama spokojna kreska, bez okręgu', () => {
    const element = create('NotApplicable');

    expect(element.querySelectorAll('circle')).toHaveLength(0);
    expect(element.querySelectorAll('path')).toHaveLength(1);
  });
});
