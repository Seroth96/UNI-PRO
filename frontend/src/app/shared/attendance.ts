import { AttendanceEntryDto, AttendanceStatus } from '../models/api.models';
import { polishHolidays } from './polish-holidays';

export const DEFAULT_START = '07:00';
export const DEFAULT_END = '15:00';
export const PRINT_EMPLOYEES_PER_PAGE = 4;

export interface StatusInfo {
  readonly status: AttendanceStatus;
  readonly label: string;
  readonly code: string;
}

export const STATUS_INFO: readonly StatusInfo[] = [
  { status: 'Present', label: 'Obecny', code: '' },
  { status: 'Vacation', label: 'Urlop', code: 'U' },
  { status: 'SickLeave', label: 'L4', code: 'L4' },
  { status: 'Absent', label: 'Nieobecny', code: 'N' },
  { status: 'Excused', label: 'Usprawiedliwiony', code: 'NU' },
];

export interface MonthDay {
  readonly date: string;
  readonly day: number;
  readonly weekday: string;
  readonly weekend: boolean;
  readonly holiday: string | null;
  readonly dayOff: boolean;
}

const WEEKDAYS = ['nd', 'pn', 'wt', 'śr', 'cz', 'pt', 'so'] as const;

const pad = (value: number): string => String(value).padStart(2, '0');

export function daysOfMonth(month: string): readonly MonthDay[] {
  const [year, monthNumber] = month.split('-').map(Number);
  const count = new Date(year, monthNumber, 0).getDate();
  const holidays = polishHolidays(year);
  return Array.from({ length: count }, (_, index) => {
    const day = index + 1;
    const weekdayIndex = new Date(year, monthNumber - 1, day).getDay();
    const date = `${month}-${pad(day)}`;
    const holiday = holidays.get(date) ?? null;
    const weekend = weekdayIndex === 0 || weekdayIndex === 6;
    return {
      date,
      day,
      weekday: WEEKDAYS[weekdayIndex],
      weekend,
      holiday,
      dayOff: weekend || holiday !== null,
    };
  });
}

export function statusLabel(status: AttendanceStatus): string {
  return STATUS_INFO.find((info) => info.status === status)?.label ?? status;
}

export function absenceCode(entry: AttendanceEntryDto | undefined): string {
  if (!entry || entry.status === 'Present') {
    return '';
  }
  return STATUS_INFO.find((info) => info.status === entry.status)?.code ?? '';
}

export function formatHours(hours: number): string {
  return `${String(hours).replace('.', ',')} h`;
}

export function formatDays(days: number): string {
  return `${days} ${days === 1 ? 'dzień' : 'dni'}`;
}

export function formatAmount(value: number): string {
  return value.toLocaleString('pl-PL', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

export function formatMoney(value: number): string {
  return `${formatAmount(value)} zł`;
}

export function parseAmount(value: string): number | null {
  const text = value.trim().replace(',', '.');
  return /^\d{1,8}(\.\d{1,2})?$/.test(text) ? Number(text) : null;
}

export function cellClass(entry: AttendanceEntryDto | undefined): string {
  if (!entry) {
    return '';
  }
  return `st-${entry.status.toLowerCase()}`;
}

export function shiftMonth(month: string, delta: number): string {
  const [year, monthNumber] = month.split('-').map(Number);
  const date = new Date(year, monthNumber - 1 + delta, 1);
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}`;
}

const TIME_PATTERN = /^([01]?\d|2[0-3]):[0-5]\d$/;

export function isValidTime(value: string): boolean {
  return TIME_PATTERN.test(value.trim());
}

function minutesOf(value: string): number {
  const [hours, minutes] = value.trim().split(':').map(Number);
  return hours * 60 + minutes;
}

export function isValidTimeRange(start: string, end: string): boolean {
  return isValidTime(start) && isValidTime(end) && minutesOf(end) > minutesOf(start);
}

export function computeHours(start: string, end: string): number | null {
  return isValidTimeRange(start, end) ? Math.round(((minutesOf(end) - minutesOf(start)) / 60) * 100) / 100 : null;
}

export function chunk<T>(items: readonly T[], size: number): readonly (readonly T[])[] {
  return Array.from({ length: Math.ceil(items.length / size) }, (_, index) => items.slice(index * size, (index + 1) * size));
}
