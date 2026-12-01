const pad = (value: number): string => String(value).padStart(2, '0');

export function toIsoDate(date: Date): string {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

export function currentMonth(date: Date): string {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}`;
}

const EDITABLE_MONTHS_BACK = 2;

export function isArchivedMonth(month: string, today: Date = new Date()): boolean {
  const [year, monthNumber] = month.split('-').map(Number);
  const limit = new Date(today.getFullYear(), today.getMonth() - EDITABLE_MONTHS_BACK, 1);
  return new Date(year, monthNumber - 1, 1) < limit;
}

export const ARCHIVE_NOTICE = 'Widok archiwalny (tylko do odczytu) — edycja jest zablokowana dla miesięcy starszych niż 2 miesiące.';

export function monthShort(month: string): string {
  const [year, monthNumber] = month.split('-').map(Number);
  return new Date(year, monthNumber - 1, 1).toLocaleDateString('pl-PL', { month: 'short' });
}

export function isCarriedOver(orderMonth: string, selectedMonth: string): boolean {
  return selectedMonth !== '' && orderMonth < selectedMonth;
}

export function monthLabel(month: string): string {
  const [year, monthNumber] = month.split('-').map(Number);
  return new Date(year, monthNumber - 1, 1).toLocaleDateString('pl-PL', { month: 'long', year: 'numeric' });
}
