import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import {
  DictionaryDto,
  MaterialDto,
  OrderDto,
  OrderFilters,
  ProductionStageDto,
  ProductionTaskStatus,
} from '../../models/api.models';
import { DictionariesService } from '../../services/dictionaries.service';
import { OrdersService } from '../../services/orders.service';
import { currentMonth, monthLabel } from '../../shared/date-utils';
import { OrderAlert, orderAlert } from '../../shared/order-alert';
import { StatusCell } from '../../shared/status-cell';
import { OrderFormModal } from '../order-form-modal/order-form-modal';

interface StageCell {
  readonly stage: ProductionStageDto;
  readonly status: ProductionTaskStatus | null;
}

interface OrderRow {
  readonly order: OrderDto;
  readonly cells: readonly StageCell[];
  readonly alert: OrderAlert | null;
  readonly material: MaterialDto | null;
}

const SEARCH_DEBOUNCE_MS = 300;

@Component({
  selector: 'app-production-table',
  imports: [DatePipe, StatusCell, OrderFormModal],
  templateUrl: './production-table.html',
  styleUrl: './production-table.css',
})
export class ProductionTablePage {
  private readonly dictionariesService = inject(DictionariesService);
  private readonly ordersService = inject(OrdersService);
  private readonly today = new Date();
  private requestSequence = 0;
  private searchTimer: ReturnType<typeof setTimeout> | undefined;

  protected readonly month = signal(currentMonth(this.today));
  protected readonly fanTypeCode = signal('');
  protected readonly search = signal('');
  protected readonly hideDone = signal(false);
  protected readonly includeArchived = signal(false);
  private readonly reloadTick = signal(0);

  protected readonly dictionary = signal<DictionaryDto | null>(null);
  protected readonly orders = signal<readonly OrderDto[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  protected readonly editorOpen = signal(false);
  protected readonly editedOrder = signal<OrderDto | null>(null);
  protected readonly orderToDelete = signal<OrderDto | null>(null);
  protected readonly deleting = signal(false);

  protected readonly stages = computed(() => this.dictionary()?.productionStages ?? []);
  protected readonly fanTypes = computed(() => this.dictionary()?.fanTypes ?? []);
  protected readonly materials = computed(() => this.dictionary()?.materials ?? []);
  protected readonly printTitle = computed(
    () => `Zbiorcza tabela produkcji – ${this.month() ? monthLabel(this.month()) : 'wszystkie miesiące'}`,
  );

  protected readonly rows = computed<readonly OrderRow[]>(() => {
    const stages = this.stages();
    const materials = this.materials();
    return this.orders().map((order) => ({
      order,
      alert: orderAlert(order, this.today),
      material: materials.find((material) => material.id === order.materialId && !material.isDefault) ?? null,
      cells: stages.map((stage) => ({
        stage,
        status: order.stages.find((orderStage) => orderStage.stageId === stage.id)?.status ?? null,
      })),
    }));
  });

  constructor() {
    this.dictionariesService.load().subscribe({
      next: (dictionary) => this.dictionary.set(dictionary),
      error: () => this.error.set('Nie udało się wczytać słowników.'),
    });

    effect(() => {
      const filters: OrderFilters = {
        month: this.month(),
        fanTypeCode: this.fanTypeCode(),
        search: this.search(),
        hideDone: this.hideDone(),
        includeArchived: this.includeArchived(),
      };
      this.reloadTick();
      untracked(() => this.loadOrders(filters));
    });
  }

  protected onMonthChange(event: Event): void {
    this.month.set(this.inputValue(event));
  }

  protected onFanTypeChange(event: Event): void {
    this.fanTypeCode.set(this.inputValue(event));
  }

  protected onSearchInput(event: Event): void {
    const value = this.inputValue(event);
    clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.search.set(value), SEARCH_DEBOUNCE_MS);
  }

  protected onHideDoneChange(event: Event): void {
    this.hideDone.set(this.isChecked(event));
  }

  protected onIncludeArchivedChange(event: Event): void {
    this.includeArchived.set(this.isChecked(event));
  }

  protected print(): void {
    window.print();
  }

  protected onStatusChange(order: OrderDto, stage: ProductionStageDto, status: ProductionTaskStatus): void {
    const previous = order.stages.find((orderStage) => orderStage.stageId === stage.id)?.status;
    if (previous === undefined) {
      return;
    }

    this.error.set(null);
    this.applyStageStatus(order.id, stage.id, status);
    this.ordersService.setStageStatus(order.id, stage.id, status).subscribe({
      next: (saved) => this.applyStageStatus(order.id, stage.id, saved.status),
      error: () => {
        this.applyStageStatus(order.id, stage.id, previous);
        this.error.set(`Nie udało się zapisać statusu etapu ${stage.code}. Zmiana została cofnięta.`);
      },
    });
  }

  protected openCreate(): void {
    this.editedOrder.set(null);
    this.editorOpen.set(true);
  }

  protected openEdit(order: OrderDto): void {
    this.editedOrder.set(order);
    this.editorOpen.set(true);
  }

  protected closeEditor(): void {
    this.editorOpen.set(false);
    this.editedOrder.set(null);
  }

  protected onOrderSaved(saved: OrderDto): void {
    this.closeEditor();
    if (this.month() && saved.productionMonth !== this.month()) {
      this.month.set(saved.productionMonth);
    } else {
      this.reloadTick.update((tick) => tick + 1);
    }
  }

  protected askDelete(order: OrderDto): void {
    this.orderToDelete.set(order);
  }

  protected cancelDelete(): void {
    this.orderToDelete.set(null);
  }

  protected confirmDelete(): void {
    const order = this.orderToDelete();
    if (order === null) {
      return;
    }

    this.deleting.set(true);
    this.ordersService.delete(order.id).subscribe({
      next: () => {
        this.deleting.set(false);
        this.orderToDelete.set(null);
        this.reloadTick.update((tick) => tick + 1);
      },
      error: () => {
        this.deleting.set(false);
        this.orderToDelete.set(null);
        this.error.set('Nie udało się usunąć zamówienia.');
      },
    });
  }

  private loadOrders(filters: OrderFilters): void {
    const sequence = ++this.requestSequence;
    this.loading.set(true);
    this.ordersService.list(filters).subscribe({
      next: (orders) => {
        if (sequence === this.requestSequence) {
          this.orders.set(orders);
          this.loading.set(false);
        }
      },
      error: () => {
        if (sequence === this.requestSequence) {
          this.loading.set(false);
          this.error.set('Nie udało się wczytać zamówień.');
        }
      },
    });
  }

  private applyStageStatus(orderId: number, stageId: number, status: ProductionTaskStatus): void {
    this.orders.update((orders) =>
      orders.map((order) =>
        order.id === orderId
          ? {
              ...order,
              stages: order.stages.map((stage) => (stage.stageId === stageId ? { ...stage, status } : stage)),
            }
          : order,
      ),
    );
  }

  private inputValue(event: Event): string {
    return (event.target as HTMLInputElement | HTMLSelectElement).value;
  }

  private isChecked(event: Event): boolean {
    return (event.target as HTMLInputElement).checked;
  }
}
