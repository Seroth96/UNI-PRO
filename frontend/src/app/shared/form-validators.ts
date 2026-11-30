import { AbstractControl, FormControl, ValidationErrors, ValidatorFn } from '@angular/forms';

export const notBlank = (control: AbstractControl<string>): ValidationErrors | null =>
  control.value.trim() === '' ? { required: true } : null;

export const textControl = (validators: readonly ValidatorFn[] = []): FormControl<string> =>
  new FormControl('', { nonNullable: true, validators: [...validators] });

export function formFieldMessage(control: AbstractControl): string | null {
  if (control.valid) {
    return null;
  }

  const errors = control.errors ?? {};
  if (errors['required']) {
    return 'To pole jest wymagane.';
  }
  if (errors['min']) {
    return 'Wartość nie może być ujemna.';
  }
  return 'Nieprawidłowa wartość.';
}
