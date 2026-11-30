import { ProductionTaskStatus } from '../models/api.models';
import { STATUS_LABELS, nextStatus } from './status';

describe('nextStatus', () => {
  const transitions: readonly (readonly [ProductionTaskStatus, ProductionTaskStatus])[] = [
    ['Todo', 'InProgress'],
    ['InProgress', 'Done'],
    ['Done', 'NotApplicable'],
    ['NotApplicable', 'Todo'],
  ];

  it.each(transitions)('przełącza %s na %s', (current, expected) => {
    expect(nextStatus(current)).toBe(expected);
  });

  it('wraca do stanu początkowego po czterech kliknięciach', () => {
    let status: ProductionTaskStatus = 'Todo';
    for (let click = 0; click < 4; click++) {
      status = nextStatus(status);
    }

    expect(status).toBe('Todo');
  });

  it('opisuje statusy po polsku', () => {
    expect(STATUS_LABELS).toEqual({
      Todo: 'Do zrobienia',
      InProgress: 'W trakcie',
      Done: 'Gotowe',
      NotApplicable: 'Nie dotyczy',
    });
  });
});
