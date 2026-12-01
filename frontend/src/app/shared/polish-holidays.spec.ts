import { holidayName, polishHolidays } from './polish-holidays';

describe('polishHolidays', () => {
  const dates = (year: number): string[] => Array.from(polishHolidays(year).keys()).sort();

  it('zawiera stałe święta ustawowe, w tym Wigilię', () => {
    for (const year of [2025, 2026, 2027]) {
      for (const [month, day] of [[1, 1], [1, 6], [5, 1], [5, 3], [8, 15], [11, 1], [11, 11], [12, 24], [12, 25], [12, 26]]) {
        const date = `${year}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
        expect(polishHolidays(year).has(date), date).toBe(true);
      }
    }
  });

  it('liczy święta ruchome od Wielkanocy w 2025 roku', () => {
    const holidays = polishHolidays(2025);
    expect(holidays.get('2025-04-20')).toBe('Wielkanoc');
    expect(holidays.get('2025-04-21')).toBe('Poniedziałek Wielkanocny');
    expect(holidays.get('2025-06-08')).toBe('Zielone Świątki');
    expect(holidays.get('2025-06-19')).toBe('Boże Ciało');
  });

  it('liczy święta ruchome od Wielkanocy w 2026 roku', () => {
    const holidays = polishHolidays(2026);
    expect(holidays.get('2026-04-05')).toBe('Wielkanoc');
    expect(holidays.get('2026-04-06')).toBe('Poniedziałek Wielkanocny');
    expect(holidays.get('2026-05-24')).toBe('Zielone Świątki');
    expect(holidays.get('2026-06-04')).toBe('Boże Ciało');
  });

  it('liczy święta ruchome od Wielkanocy w 2027 roku, gdy Wielkanoc wypada w marcu', () => {
    const holidays = polishHolidays(2027);
    expect(holidays.get('2027-03-28')).toBe('Wielkanoc');
    expect(holidays.get('2027-03-29')).toBe('Poniedziałek Wielkanocny');
    expect(holidays.get('2027-05-16')).toBe('Zielone Świątki');
    expect(holidays.get('2027-05-27')).toBe('Boże Ciało');
  });

  it('daje czternaście świąt w roku', () => {
    expect(dates(2026)).toHaveLength(14);
  });

  it('zwraca nazwę święta dla daty albo null', () => {
    expect(holidayName('2026-12-24')).toBe('Wigilia Bożego Narodzenia');
    expect(holidayName('2026-12-23')).toBeNull();
  });
});
