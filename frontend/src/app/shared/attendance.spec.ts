import { AttendanceEntryDto } from '../models/api.models';
import { cellClass, cellText, chunk, computeHours, daysOfMonth, isValidTime, isValidTimeRange, parseHours, shiftMonth } from './attendance';

const entry = (status: AttendanceEntryDto['status'], hours: number | null = null): AttendanceEntryDto => ({
  date: '2026-12-01',
  status,
  hours,
  notes: null,
  startTime: null,
  endTime: null,
});

describe('attendance helpers', () => {
  it('wylicza dni miesiąca z nazwami dni tygodnia i weekendami', () => {
    const days = daysOfMonth('2026-02');

    expect(days).toHaveLength(28);
    expect(days[0]).toEqual({ date: '2026-02-01', day: 1, weekday: 'nd', weekend: true });
    expect(days[1]).toEqual({ date: '2026-02-02', day: 2, weekday: 'pn', weekend: false });
    expect(days[6].weekend).toBe(true);
  });

  it('uwzględnia lata przestępne', () => {
    expect(daysOfMonth('2028-02')).toHaveLength(29);
  });

  it('zwraca krótkie oznaczenia komórek', () => {
    expect(cellText(undefined)).toBe('');
    expect(cellText(entry('Present', 10))).toBe('10');
    expect(cellText(entry('Present'))).toBe('8');
    expect(cellText(entry('Vacation'))).toBe('U');
    expect(cellText(entry('SickLeave'))).toBe('L4');
    expect(cellText(entry('Absent'))).toBe('N');
    expect(cellText(entry('Excused'))).toBe('NU');
    expect(cellClass(entry('SickLeave'))).toBe('st-sickleave');
    expect(cellClass(undefined)).toBe('');
  });

  it('przesuwa miesiąc przez granicę roku', () => {
    expect(shiftMonth('2026-12', 1)).toBe('2027-01');
    expect(shiftMonth('2026-01', -1)).toBe('2025-12');
  });

  it('parsuje godziny z przecinkiem i pustą wartość', () => {
    expect(parseHours('10,5')).toBe(10.5);
    expect(parseHours(' ')).toBeNull();
    expect(parseHours('abc')).toBeNull();
  });

  it('sprawdza format godzin pracy i zakres', () => {
    expect(isValidTime('7:00')).toBe(true);
    expect(isValidTime('07:30')).toBe(true);
    expect(isValidTime('24:00')).toBe(false);
    expect(isValidTime('8')).toBe(false);
    expect(isValidTimeRange('07:00', '15:30')).toBe(true);
    expect(isValidTimeRange('15:00', '08:00')).toBe(false);
    expect(isValidTimeRange('08:00', '08:00')).toBe(false);
  });

  it('liczy godziny z różnicy czasów i zwraca null dla błędnego zakresu', () => {
    expect(computeHours('07:00', '15:30')).toBe(8.5);
    expect(computeHours('6:00', '14:20')).toBe(8.33);
    expect(computeHours('16:00', '08:00')).toBeNull();
    expect(computeHours('', '08:00')).toBeNull();
  });

  it('dzieli listę na porcje', () => {
    expect(chunk([1, 2, 3, 4, 5, 6, 7], 3)).toEqual([[1, 2, 3], [4, 5, 6], [7]]);
    expect(chunk([], 3)).toEqual([]);
  });
});
