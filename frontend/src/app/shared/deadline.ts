export const MONTH_NAMES: readonly string[] = [
  'styczeń',
  'luty',
  'marzec',
  'kwiecień',
  'maj',
  'czerwiec',
  'lipiec',
  'sierpień',
  'wrzesień',
  'październik',
  'listopad',
  'grudzień',
];

const pad = (value: number): string => String(value).padStart(2, '0');

export function deadlineYear(productionMonth: string, month: number): number {
  const [year, productionMonthNumber] = productionMonth.split('-').map(Number);
  return month < productionMonthNumber ? year + 1 : year;
}

export function buildDeadline(productionMonth: string, day: number, month: number): string | null {
  const year = deadlineYear(productionMonth, month);
  const date = new Date(year, month - 1, day);
  const valid = date.getFullYear() === year && date.getMonth() === month - 1 && date.getDate() === day;
  return valid ? `${year}-${pad(month)}-${pad(day)}` : null;
}

export function splitDeadline(deadline: string): { readonly day: number; readonly month: number } {
  const [, month, day] = deadline.split('-').map(Number);
  return { day, month };
}
