import { NgTemplateOutlet } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MaterialDto } from '../../models/api.models';
import { DictionariesService } from '../../services/dictionaries.service';
import { ConfirmDialog } from '../../shared/confirm-dialog';
import { formFieldMessage, notBlank, textControl } from '../../shared/form-validators';
import { fieldErrorsOf, problemMessage } from '../../shared/problem';

@Component({
  selector: 'app-materials-tab',
  imports: [ReactiveFormsModule, NgTemplateOutlet, ConfirmDialog],
  templateUrl: './materials-tab.html',
})
export class MaterialsTab {
  private readonly service = inject(DictionariesService);

  readonly form = new FormGroup({
    code: textControl([notBlank]),
    name: textControl([notBlank]),
    isDefault: new FormControl(false, { nonNullable: true }),
    displayOrder: new FormControl<number | null>(0, [Validators.required, Validators.min(0)]),
  });

  protected readonly rows = computed(() => [...(this.service.current()?.materials ?? [])].sort((a, b) => a.displayOrder - b.displayOrder));
  protected readonly editing = signal<number | 'new' | null>(null);
  protected readonly saving = signal(false);
  protected readonly submitted = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly serverErrors = signal<Readonly<Record<string, readonly string[]>>>({});
  protected readonly toDelete = signal<MaterialDto | null>(null);
  protected readonly deleting = signal(false);

  protected startAdd(): void {
    const next = Math.max(0, ...this.rows().map((row) => row.displayOrder)) + 1;
    this.form.reset({ code: '', name: '', isDefault: false, displayOrder: next });
    this.open('new');
  }

  protected startEdit(row: MaterialDto): void {
    this.form.reset({ code: row.code, name: row.name, isDefault: row.isDefault, displayOrder: row.displayOrder });
    this.open(row.id);
  }

  protected cancel(): void {
    this.editing.set(null);
    this.error.set(null);
  }

  protected fieldError(name: 'code' | 'name' | 'displayOrder' | 'isDefault'): string | null {
    const server = this.serverErrors()[name];
    if (server?.length) {
      return server[0];
    }
    const control = this.form.controls[name];
    return control.touched || this.submitted() ? formFieldMessage(control) : null;
  }

  protected save(): void {
    this.submitted.set(true);
    this.serverErrors.set({});
    this.error.set(null);
    const value = this.form.getRawValue();
    if (this.form.invalid || value.displayOrder === null) {
      this.form.markAllAsTouched();
      return;
    }

    const request = { code: value.code.trim(), name: value.name.trim(), displayOrder: value.displayOrder, isDefault: value.isDefault };
    const id = this.editing();
    const call = id === 'new' || id === null ? this.service.createMaterial(request) : this.service.updateMaterial(id, request);
    this.saving.set(true);
    call.subscribe({
      next: () => {
        this.saving.set(false);
        this.editing.set(null);
      },
      error: (error: HttpErrorResponse) => {
        this.saving.set(false);
        this.serverErrors.set(fieldErrorsOf(error));
        this.error.set(problemMessage(error, 'Nie udało się zapisać materiału.'));
      },
    });
  }

  protected askDelete(row: MaterialDto): void {
    this.error.set(null);
    this.toDelete.set(row);
  }

  protected cancelDelete(): void {
    this.toDelete.set(null);
  }

  protected confirmDelete(): void {
    const row = this.toDelete();
    if (row === null) {
      return;
    }

    this.deleting.set(true);
    this.service.deleteMaterial(row.id).subscribe({
      next: () => {
        this.deleting.set(false);
        this.toDelete.set(null);
      },
      error: (error: HttpErrorResponse) => {
        this.deleting.set(false);
        this.toDelete.set(null);
        this.error.set(problemMessage(error, 'Nie udało się usunąć materiału.'));
      },
    });
  }

  private open(target: number | 'new'): void {
    this.submitted.set(false);
    this.serverErrors.set({});
    this.error.set(null);
    this.editing.set(target);
  }
}
