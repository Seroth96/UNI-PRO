import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { FanTypeDto, MaterialDto, OrderDto, OrderRequest, ValidationProblem } from '../../models/api.models';
import { OrdersService } from '../../services/orders.service';
import { currentMonth, monthLabel } from '../../shared/date-utils';
import { MONTH_NAMES, buildDeadline, deadlineYear, splitDeadline } from '../../shared/deadline';

interface SelectOption {
  readonly id: number;
  readonly label: string;
  readonly removed: boolean;
}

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
    modelOrService: textControl([notBlank]),
    fanTypeId: new FormControl<number | null>(null, [Validators.required]),
    materialId: new FormControl<number | null>(null, [Validators.required]),
    company: textControl([notBlank]),
    quantity: new FormControl<number | null>(1, [Validators.required, Validators.min(1), Validators.max(500)]),
    deadlineDay: new FormControl<number | null>(null, [Validators.required, Validators.min(1), Validators.max(31)]),
    deadlineMonth: new FormControl(1, { nonNullable: true }),
    isUrgent: new FormControl(false, { nonNullable: true }),
    motorNote: textControl(),
    notes: textControl(),
  });

  protected readonly monthNames = MONTH_NAMES;
  protected readonly isEdit = computed(() => this.order() !== null);
  protected readonly productionMonth = computed(() => this.order()?.productionMonth ?? (this.defaultMonth() || currentMonth(new Date())));
  protected readonly productionMonthLabel = computed(() => monthLabel(this.productionMonth()));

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
    if (order === null) {
      this.form.reset({
        quantity: 1,
        materialId: this.materials().find((material) => material.isDefault)?.id ?? null,
        deadlineMonth: Number(this.productionMonth().split('-')[1]),
      });
      return;
    }

    const deadline = splitDeadline(order.deadline);
    this.form.reset({
      modelOrService: order.modelOrService,
      fanTypeId: order.fanTypeId,
      materialId: order.materialId,
      company: order.company,
      quantity: order.quantity,
      deadlineDay: deadline.day,
      deadlineMonth: deadline.month,
      isUrgent: order.isUrgent,
      motorNote: order.motorNote ?? '',
      notes: order.notes ?? '',
    });
  }

  protected fieldError(name: keyof typeof this.form.controls): string | null {
    const server = this.serverErrors()[name === 'deadlineDay' ? 'deadline' : name];
    if (server?.length) {
      return server[0];
    }

    const control = this.form.controls[name];
    if (!(control.touched || this.submitted())) {
      return null;
    }

    if (control.valid) {
      return name === 'deadlineDay' && this.resolveDeadline() === null ? 'Taki dzień nie istnieje w wybranym miesiącu.' : null;
    }

    const errors = control.errors ?? {};
    if (errors['required']) {
      return 'To pole jest wymagane.';
    }
    if (errors['min']) {
      return name === 'quantity' ? 'Ilość musi być większa lub równa 1.' : 'Dzień musi być liczbą od 1 do 31.';
    }
    if (errors['max']) {
      return name === 'quantity' ? 'Ilość nie może być większa niż 500.' : 'Dzień musi być liczbą od 1 do 31.';
    }
    return 'Nieprawidłowa wartość.';
  }

  protected deadlineHint(): string | null {
    const value = this.form.getRawValue();
    const year = deadlineYear(this.productionMonth(), value.deadlineMonth);
    const productionYear = Number(this.productionMonth().split('-')[0]);
    return year !== productionYear && value.deadlineDay !== null ? `Termin przypada w ${year} roku.` : null;
  }

  protected cancel(): void {
    this.closed.emit();
  }

  protected submit(): void {
    this.submitted.set(true);
    this.serverErrors.set({});
    this.formError.set(null);
    const deadline = this.resolveDeadline();
    if (this.form.invalid || deadline === null) {
      this.form.markAllAsTouched();
      return;
    }

    const request = this.toRequest(deadline);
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

  private resolveDeadline(): string | null {
    const value = this.form.getRawValue();
    if (value.deadlineDay === null) {
      return null;
    }

    const order = this.order();
    if (order !== null) {
      const original = splitDeadline(order.deadline);
      if (original.day === value.deadlineDay && original.month === value.deadlineMonth) {
        return order.deadline;
      }
    }

    return buildDeadline(this.productionMonth(), value.deadlineDay, value.deadlineMonth);
  }

  private toRequest(deadline: string): OrderRequest | null {
    const value = this.form.getRawValue();
    if (value.fanTypeId === null || value.materialId === null || value.quantity === null) {
      return null;
    }

    return {
      modelOrService: value.modelOrService.trim(),
      fanTypeId: value.fanTypeId,
      materialId: value.materialId,
      company: value.company.trim(),
      quantity: value.quantity,
      deadline,
      isUrgent: value.isUrgent,
      motorNote: value.motorNote.trim() || null,
      notes: value.notes.trim() || null,
      productionMonth: this.productionMonth(),
    };
  }
}
