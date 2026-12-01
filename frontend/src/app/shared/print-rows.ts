export const PRINT_MIN_ROWS = 30;

export function fillerCount(rowCount: number): readonly number[] {
  return Array.from({ length: Math.max(0, PRINT_MIN_ROWS - rowCount) }, (_, index) => index);
}
