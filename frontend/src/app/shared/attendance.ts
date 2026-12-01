import { AttendanceEntryDto, AttendanceStatus } from '../models/api.models';

export const DEFAULT_WORK_HOURS = 8;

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
}

const WEEKDAYS = ['nd', 'pn', 'wt', 'śr', 'cz', 'pt', 'so'] as const;

const pad = (value: number): string => String(value).padStart(2, '0');

export function daysOfMonth(month: string): readonly MonthDay[] {
  const [year, monthNumber] = month.split('-').map(Number);
  const count = new Date(year, monthNumber, 0).getDate();
  return Array.from({ length: count }, (_, index) => {
    const day = index + 1;
    const weekdayIndex = new Date(year, monthNumber - 1, day).getDay();
    return {
      date: `${month}-${pad(day)}`,
      day,
      weekday: WEEKDAYS[weekdayIndex],
      weekend: weekdayIndex === 0 || weekdayIndex === 6,
    };
  });
}

export function statusLabel(status: AttendanceStatus): string {
  return STATUS_INFO.find((info) => info.status === status)?.label ?? status;
}

export function cellText(entry: AttendanceEntryDto | undefined): string {
  if (!entry) {
    return '';
  }
  if (entry.status === 'Present') {
    return String(entry.hours ?? DEFAULT_WORK_HOURS);
  }
  return STATUS_INFO.find((info) => info.status === entry.status)?.code ?? '';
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

export function parseHours(value: string): number | null {
  const trimmed = value.trim().replace(',', '.');
  if (trimmed === '') {
    return null;
  }
  const parsed = Number(trimmed);
  return Number.isFinite(parsed) ? parsed : null;
}
