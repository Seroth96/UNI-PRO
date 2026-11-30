import { HttpErrorResponse } from '@angular/common/http';
import { ValidationProblem } from '../models/api.models';

export function problemOf(error: HttpErrorResponse): ValidationProblem | null {
  const problem: ValidationProblem | null = error.error;
  return problem && typeof problem === 'object' ? problem : null;
}

export function fieldErrorsOf(error: HttpErrorResponse): Readonly<Record<string, readonly string[]>> {
  return error.status === 400 ? (problemOf(error)?.errors ?? {}) : {};
}

export function problemMessage(error: HttpErrorResponse, fallback: string): string {
  const problem = problemOf(error);
  if (problem?.detail) {
    return problem.detail;
  }

  const firstFieldError = Object.values(fieldErrorsOf(error))[0]?.[0];
  return firstFieldError ?? fallback;
}
