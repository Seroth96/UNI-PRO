import { buildDeadline, deadlineYear, splitDeadline } from './deadline';

describe('deadline', () => {
  it('używa roku miesiąca produkcji, gdy miesiąc terminu nie jest wcześniejszy', () => {
    expect(buildDeadline('2026-12', 15, 12)).toBe('2026-12-15');
    expect(buildDeadline('2026-11', 3, 12)).toBe('2026-12-03');
  });

  it('przenosi termin z wcześniejszego miesiąca na następny rok', () => {
    expect(deadlineYear('2026-12', 1)).toBe(2027);
    expect(buildDeadline('2026-12', 15, 1)).toBe('2027-01-15');
  });

  it('odrzuca nieistniejące daty i uwzględnia lata przestępne', () => {
    expect(buildDeadline('2026-04', 31, 4)).toBeNull();
    expect(buildDeadline('2026-02', 29, 2)).toBeNull();
    expect(buildDeadline('2027-12', 29, 2)).toBe('2028-02-29');
  });

  it('rozbija datę na dzień i miesiąc', () => {
    expect(splitDeadline('2026-12-05')).toEqual({ day: 5, month: 12 });
  });
});
