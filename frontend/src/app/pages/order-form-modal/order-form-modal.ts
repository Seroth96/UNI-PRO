import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { FanTypeDto, MaterialDto, OrderDto, OrderRequest, ValidationProblem } from '../../models/api.models';
import { OrdersService } from '../../services/orders.service';

interface SelectOption {
  readonly id: number;
  readonly label: string;
  readonly removed: boolean;
}

const MONTH_PATTERN = /^\d{4}-(0[1-9]|1[0-2])$/;

const notBlank = (control: AbstractControl<string>): ValidationErrors | null =>
  control.value.trim() === '' ? { required: true } : null;

const textControl = (validators: typeof notBlank[] = []) => new FormControl('', { nonNullable: true, validators });

@Component({
  selector: 'app-order-form-modal',
  imports: [ReactiveFormsModule],
  templateUrl: './order-form-modal.html',
  styleUrl: './order-form-modal.css',
  host: { '(document:keydown.escape)': 'cancel()' },
})
export class OrderFormModal implements OnInit {
  private readonly ordersService = inject(OrdersService);

  readonly order = input<OrderDto | null>(null);
  readonly fanTypes = input.required<readonly FanTypeDto[]>();
  readonly materials = input.required<readonly MaterialDto[]>();
  readonly defaultMonth = input.required<string>();
  readonly saved = output<OrderDto>();
  readonly closed = output<void>();

  readonly form = new FormGroup({
    orderNumber: new FormControl<number | null>(null, [Validators.min(1)]),
    modelOrService: textControl([notBlank]),
    fanTypeId: new FormControl<number | null>(null, [Validators.required]),
    materialId: new FormControl<number | null>(null, [Validators.required]),
    company: textControl([notBlank]),
    quantity: new FormControl<number | null>(1, [Validators.required, Validators.min(1)]),
    deadline: textControl([notBlank]),
    productionMonth: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(MONTH_PATTERN)] }),
    isUrgent: new FormControl(false, { nonNullable: true }),
    motorNote: textControl(),
    notes: textControl(),
    isArchived: new FormControl(false, { nonNullable: true }),
  });

  protected readonly isEdit = computed(() => this.order() !== null);

  protected readonly fanTypeOptions = computed<readonly SelectOption[]>(() => {
    const options = this.fanTypes().map((fanType) => ({ id: fanType.id, label: `${fanType.code} – ${fanType.name}`, removed: false }));
    const order = this.order();
    return order?.fanTypeRemoved
      ? [{ id: order.fanTypeId, label: `${order.fanTypeCode} (usunięty)`, removed: true }, ...options]
      : options;
  });

  protected readonly materialOptions = computed<readonly SelectOption[]>(() => {
    const options = this.materials().map((material) => ({ id: material.id, label: material.name, removed: false }));
    const order = this.order();
    return order?.materialRemoved
      ? [{ id: order.materialId, label: `${order.materialName} (usunięty)`, removed: true }, ...options]
      : options;
  });
  protected readonly submitting = signal(false);
  protected readonly submitted = signal(false);
  protected readonly serverErrors = signal<Readonly<Record<string, readonly string[]>>>({});
  protected readonly formError = signal<string | null>(null);

  ngOnInit(): void {
    const order = this.order();
    this.form.reset(
      order === null
        ? {
            productionMonth: this.defaultMonth(),
            quantity: 1,
            materialId: this.materials().find((material) => material.isDefault)?.id ?? null,
          }
        : {
            orderNumber: order.orderNumber,
            modelOrService: order.modelOrService,
            fanTypeId: order.fanTypeId,
            materialId: order.materialId,
            company: order.company,
            quantity: order.quantity,
            deadline: order.deadline,
            productionMonth: order.productionMonth,
            isUrgent: order.isUrgent,
            motorNote: order.motorNote ?? '',
            notes: order.notes ?? '',
            isArchived: order.isArchived,
          },
    );
  }

  protected fieldError(name: keyof typeof this.form.controls): string | null {
    const server = this.serverErrors()[name];
    if (server?.length) {
      return server[0];
    }

    const control = this.form.controls[name];
    if (!(control.touched || this.submitted()) || control.valid) {
      return null;
    }

    const errors = control.errors ?? {};
    if (errors['required']) {
      return 'To pole jest wymagane.';
    }
    if (errors['min']) {
      return name === 'quantity' ? 'Ilość musi być większa lub równa 1.' : 'Wartość musi być większa lub równa 1.';
    }
    if (errors['pattern']) {
      return 'Format miesiąca: RRRR-MM, np. 2026-11.';
    }
    return 'Nieprawidłowa wartość.';
  }

  protected cancel(): void {
    this.closed.emit();
  }

  protected submit(): void {
    this.submitted.set(true);
    this.serverErrors.set({});
    this.formError.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const request = this.toRequest();
    if (request === null) {
      return;
    }

    const order = this.order();
    const call = order === null ? this.ordersService.create(request) : this.ordersService.update(order.id, request);
    this.submitting.set(true);
    call.subscribe({
      next: (saved) => {
        this.submitting.set(false);
        this.saved.emit(saved);
      },
      error: (error: HttpErrorResponse) => {
        this.submitting.set(false);
        const problem: ValidationProblem | null = error.error;
        if (error.status === 400 && problem?.errors) {
          this.serverErrors.set(problem.errors);
        } else {
          this.formError.set('Nie udało się zapisać zamówienia. Spróbuj ponownie.');
        }
      },
    });
  }

  private toRequest(): OrderRequest | null {
    const value = this.form.getRawValue();
    if (value.fanTypeId === null || value.materialId === null || value.quantity === null) {
      return null;
    }

    return {
      orderNumber: value.orderNumber,
      modelOrService: value.modelOrService.trim(),
      fanTypeId: value.fanTypeId,
      materialId: value.materialId,
      company: value.company.trim(),
      quantity: value.quantity,
      deadline: value.deadline,
      isUrgent: value.isUrgent,
      motorNote: value.motorNote.trim() || null,
      notes: value.notes.trim() || null,
      productionMonth: value.productionMonth,
      isArchived: this.isEdit() ? value.isArchived : false,
    };
  }
}
