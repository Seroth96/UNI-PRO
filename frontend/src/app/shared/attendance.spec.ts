import { AttendanceEntryDto } from '../models/api.models';
import { absenceCode, cellClass, chunk, computeHours, daysOfMonth, formatHours, isValidTime, isValidTimeRange, shiftMonth } from './attendance';

const entry = (status: AttendanceEntryDto['status']): AttendanceEntryDto => ({
  date: '2026-12-01',
  status,
  hours: null,
  notes: null,
  startTime: null,
  endTime: null,
});

describe('attendance helpers', () => {
  it('wylicza dni miesiąca z nazwami dni tygodnia i weekendami', () => {
    const days = daysOfMonth('2026-02');

    expect(days).toHaveLength(28);
    expect(days[0]).toEqual({ date: '2026-02-01', day: 1, weekday: 'nd', weekend: true, holiday: null, dayOff: true });
    expect(days[1]).toEqual({ date: '2026-02-02', day: 2, weekday: 'pn', weekend: false, holiday: null, dayOff: false });
    expect(days[6].weekend).toBe(true);
  });

  it('uwzględnia lata przestępne', () => {
    expect(daysOfMonth('2028-02')).toHaveLength(29);
  });

  it('oznacza weekendy i święta jako dni wolne z nazwą święta', () => {
    const days = daysOfMonth('2026-06');
    expect(days.find((day) => day.day === 4)).toMatchObject({ holiday: 'Boże Ciało', dayOff: true, weekend: false });
    expect(days.find((day) => day.day === 6)).toMatchObject({ holiday: null, dayOff: true, weekend: true });
    expect(days.find((day) => day.day === 8)).toMatchObject({ holiday: null, dayOff: false });
  });

  it('zwraca oznaczenia nieobecności i klasy komórek', () => {
    expect(absenceCode(undefined)).toBe('');
    expect(absenceCode(entry('Present'))).toBe('');
    expect(absenceCode(entry('Vacation'))).toBe('U');
    expect(absenceCode(entry('SickLeave'))).toBe('L4');
    expect(absenceCode(entry('Absent'))).toBe('N');
    expect(absenceCode(entry('Excused'))).toBe('NU');
    expect(cellClass(entry('SickLeave'))).toBe('st-sickleave');
    expect(cellClass(undefined)).toBe('');
  });

  it('przesuwa miesiąc przez granicę roku', () => {
    expect(shiftMonth('2026-12', 1)).toBe('2027-01');
    expect(shiftMonth('2026-01', -1)).toBe('2025-12');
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

  it('liczy godziny jako różnicę Do i Od', () => {
    expect(computeHours('07:00', '15:00')).toBe(8);
    expect(computeHours('07:00', '15:30')).toBe(8.5);
    expect(computeHours('06:00', '16:45')).toBe(10.75);
    expect(computeHours('6:00', '14:20')).toBe(8.33);
    expect(computeHours('15:00', '07:00')).toBeNull();
    expect(computeHours('', '15:00')).toBeNull();
  });

  it('formatuje godziny po polsku', () => {
    expect(formatHours(8)).toBe('8 h');
    expect(formatHours(8.5)).toBe('8,5 h');
  });

  it('dzieli listę na porcje', () => {
    expect(chunk([1, 2, 3, 4, 5, 6, 7], 3)).toEqual([[1, 2, 3], [4, 5, 6], [7]]);
    expect(chunk([], 3)).toEqual([]);
  });
});
