const pad = (value: number): string => String(value).padStart(2, '0');

const FIXED_HOLIDAYS: readonly (readonly [number, number, string])[] = [
  [1, 1, 'Nowy Rok'],
  [1, 6, 'Święto Trzech Króli'],
  [5, 1, 'Święto Pracy'],
  [5, 3, 'Święto Konstytucji 3 Maja'],
  [8, 15, 'Wniebowzięcie Najświętszej Maryi Panny'],
  [11, 1, 'Wszystkich Świętych'],
  [11, 11, 'Narodowe Święto Niepodległości'],
  [12, 24, 'Wigilia Bożego Narodzenia'],
  [12, 25, 'Boże Narodzenie (pierwszy dzień)'],
  [12, 26, 'Boże Narodzenie (drugi dzień)'],
];

function easterSunday(year: number): Date {
  const a = year % 19;
  const b = Math.floor(year / 100);
  const c = year % 100;
  const d = Math.floor(b / 4);
  const e = b % 4;
  const f = Math.floor((b + 8) / 25);
  const g = Math.floor((b - f + 1) / 3);
  const h = (19 * a + b - d - g + 15) % 30;
  const i = Math.floor(c / 4);
  const k = c % 4;
  const l = (32 + 2 * e + 2 * i - h - k) % 7;
  const m = Math.floor((a + 11 * h + 22 * l) / 451);
  const month = Math.floor((h + l - 7 * m + 114) / 31);
  const day = ((h + l - 7 * m + 114) % 31) + 1;
  return new Date(year, month - 1, day);
}

function iso(date: Date): string {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

export function polishHolidays(year: number): ReadonlyMap<string, string> {
  const easter = easterSunday(year);
  const shifted = (days: number): string => iso(new Date(year, easter.getMonth(), easter.getDate() + days));
  const holidays = new Map<string, string>(FIXED_HOLIDAYS.map(([month, day, name]) => [`${year}-${pad(month)}-${pad(day)}`, name]));
  holidays.set(iso(easter), 'Wielkanoc');
  holidays.set(shifted(1), 'Poniedziałek Wielkanocny');
  holidays.set(shifted(49), 'Zielone Świątki');
  holidays.set(shifted(60), 'Boże Ciało');
  return holidays;
}

export function holidayName(date: string): string | null {
  return polishHolidays(Number(date.slice(0, 4))).get(date) ?? null;
}
