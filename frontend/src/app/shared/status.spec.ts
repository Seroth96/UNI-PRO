import { ProductionTaskStatus } from '../models/api.models';
import { STATUS_SYMBOLS, nextStatus } from './status';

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

  it('używa symboli z papierowej tabeli', () => {
    expect(STATUS_SYMBOLS).toEqual({ Todo: '☐', InProgress: '/', Done: 'X', NotApplicable: '—' });
  });
});
