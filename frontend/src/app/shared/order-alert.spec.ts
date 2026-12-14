import { makeOrder, withStageStatus } from '../testing/fixtures';
import { currentMonth, monthLabel, toIsoDate } from './date-utils';
import { isLate, orderAlert } from './order-alert';

describe('orderAlert', () => {
  const today = new Date(2026, 10, 30);

  it('wyróżnia pilne zamówienie', () => {
    expect(orderAlert(makeOrder({ isUrgent: true }), today)).toBe('urgent');
  });

  it('wyróżnia pilne zamówienie nawet po zakończeniu', () => {
    const finished = withStageStatus(makeOrder({ isUrgent: true }), 'GOT', 'Done');

    expect(orderAlert(finished, today)).toBe('urgent');
  });

  it('wyróżnia zamówienie po terminie, gdy GOT nie jest gotowe', () => {
    expect(orderAlert(makeOrder({ deadline: '2026-11-29' }), today)).toBe('overdue');
    expect(orderAlert(withStageStatus(makeOrder({ deadline: '2026-11-29' }), 'GOT', 'InProgress'), today)).toBe('overdue');
  });

  it('nie wyróżnia zamówienia po terminie, gdy GOT jest gotowe', () => {
    const finished = withStageStatus(makeOrder({ deadline: '2026-01-01' }), 'GOT', 'Done');

    expect(orderAlert(finished, today)).toBeNull();
  });

  it('nie wyróżnia zamówienia z terminem dzisiejszym ani przyszłym', () => {
    expect(orderAlert(makeOrder({ deadline: '2026-11-30' }), today)).toBeNull();
    expect(orderAlert(makeOrder({ deadline: '2026-12-01' }), today)).toBeNull();
  });
});

describe('isLate', () => {
  const today = new Date(2026, 10, 30);
  const past = { deadline: '2026-11-29' };

  it.each(['None', 'ReadyToShip'] as const)('jest prawdą po terminie przy stanie %s, także po GOT i przy pilnym', (shippingStatus) => {
    const order = withStageStatus(makeOrder({ ...past, shippingStatus, isUrgent: true }), 'GOT', 'Done');

    expect(isLate(order, today)).toBe(true);
  });

  it.each(['Paid', 'Shipped'] as const)('jest fałszem przy stanie %s', (shippingStatus) => {
    expect(isLate(makeOrder({ ...past, shippingStatus }), today)).toBe(false);
  });

  it('jest fałszem dla terminu dzisiejszego i przyszłego', () => {
    expect(isLate(makeOrder({ deadline: '2026-11-30' }), today)).toBe(false);
    expect(isLate(makeOrder({ deadline: '2026-12-01' }), today)).toBe(false);
  });
});

describe('date-utils', () => {
  it('formatuje datę i miesiąc w czasie lokalnym', () => {
    const date = new Date(2026, 0, 5);

    expect(toIsoDate(date)).toBe('2026-01-05');
    expect(currentMonth(date)).toBe('2026-01');
  });

  it('zwraca polską nazwę miesiąca', () => {
    expect(monthLabel('2026-11')).toContain('listopad');
    expect(monthLabel('2026-11')).toContain('2026');
  });
});
