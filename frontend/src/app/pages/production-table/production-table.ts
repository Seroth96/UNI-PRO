import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import {
  DictionaryDto,
  OrderDto,
  ProductionStageDto,
  ProductionTaskStatus,
  ShippingStatus,
} from '../../models/api.models';
import { DictionariesService } from '../../services/dictionaries.service';
import { OrdersService } from '../../services/orders.service';
import { ConfirmDialog } from '../../shared/confirm-dialog';
import { ARCHIVE_NOTICE, isCarriedOver, monthLabel, monthShort } from '../../shared/date-utils';
import { MaterialBadge, materialBadge } from '../../shared/material-badge';
import { OrderAlert, isLate, orderAlert } from '../../shared/order-alert';
import { OrderFilterBar } from '../../shared/order-filter-bar';
import { OrderFilterState } from '../../shared/order-filter-state';
import { mergeSavedStage, replaceOrder, setStageStatus, setUnitStageStatus, showProgress } from '../../shared/order-units';
import {
  SHIPPING_LABELS,
  canEdit,
  canShowDelete,
  isFinalStageDone,
  isMainLocked,
  nextShippingStep,
  nextUnitShippingStep,
  previousShippingStatus,
  previousUnitShippingStatus,
  shippingSummary,
  ShippingStep,
  ShippingSummary,
} from '../../shared/order-shipping';
import { usePrintOrientation } from '../../shared/print-page';
import { fillerCount } from '../../shared/print-rows';
import { problemMessage } from '../../shared/problem';
import { UnitExpansion } from '../../shared/unit-expansion';
import { StatusCell } from '../../shared/status-cell';
import { OrderFormModal } from '../order-form-modal/order-form-modal';
import { ProductionLegend } from '../production-legend/production-legend';
import { RemovedOrders } from '../removed-orders/removed-orders';

interface StageCell {
  readonly stage: ProductionStageDto;
  readonly status: ProductionTaskStatus | null;
  readonly doneCount: number | null;
}

interface UnitRow {
  readonly unitNumber: number;
  readonly cells: readonly (ProductionTaskStatus | null)[];
  readonly shippingStatus: ShippingStatus;
  readonly next: ShippingStep | null;
  readonly previous: ShippingStatus | null;
}

interface Notice {
  readonly message: string;
  readonly restoreId: number | null;
}

interface OrderRow {
  readonly order: OrderDto;
  readonly visible: boolean;
  readonly cells: readonly StageCell[];
  readonly alert: OrderAlert | null;
  readonly late: boolean;
  readonly material: MaterialBadge | null;
  readonly carriedFrom: string | null;
  readonly units: readonly UnitRow[];
  readonly summary: readonly ShippingSummary[];
}

@Component({
  selector: 'app-production-table',
  imports: [DatePipe, StatusCell, OrderFilterBar, OrderFormModal, ProductionLegend, ConfirmDialog, RemovedOrders],
  templateUrl: './production-table.html',
  styleUrl: './production-table.css',
})
export class ProductionTablePage {
  private readonly dictionariesService = inject(DictionariesService);
  private readonly ordersService = inject(OrdersService);
  private readonly today = new Date();
  private requestSequence = 0;

  protected readonly filters = new OrderFilterState();
  protected readonly unitView = new UnitExpansion();
  protected readonly progressVisible = showProgress;
  protected readonly archived = this.filters.archived;
  protected readonly archiveNotice = ARCHIVE_NOTICE;
  protected readonly canEdit = canEdit;
  protected readonly canShowDelete = canShowDelete;
  protected readonly nextStep = nextShippingStep;
  protected readonly previousStatus = previousShippingStatus;
  protected readonly isLocked = isMainLocked;
  protected readonly isFinalStageDone = isFinalStageDone;
  protected readonly shippingLabels = SHIPPING_LABELS;
  private readonly reloadTick = signal(0);

  protected readonly dictionary = signal<DictionaryDto | null>(null);
  protected readonly orders = signal<readonly OrderDto[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  protected readonly editorOpen = signal(false);
  protected readonly editedOrder = signal<OrderDto | null>(null);
  protected readonly orderToDelete = signal<OrderDto | null>(null);
  protected readonly deleting = signal(false);
  protected readonly trashOpen = signal(false);
  protected readonly notice = signal<Notice | null>(null);

  protected readonly stages = computed(() => this.dictionary()?.productionStages ?? []);
  protected readonly fanTypes = computed(() => this.dictionary()?.fanTypes ?? []);
  protected readonly materials = computed(() => this.dictionary()?.materials ?? []);
  protected readonly hasMultiUnitOrders = computed(() => this.orders().some((order) => order.units.length > 0));
  protected readonly printTitle = computed(
    () => `Zbiorcza tabela produkcji – ${this.filters.month() ? monthLabel(this.filters.month()) : 'wszystkie miesiące'}`,
  );

  protected readonly rows = computed<readonly OrderRow[]>(() => {
    const stages = this.stages();
    const materials = this.materials();
    const selectedMonth = this.filters.month();
    return this.orders().map((order) => ({
      order,
      visible: this.filters.matches(order),
      alert: orderAlert(order, this.today),
      late: isLate(order, this.today),
      carriedFrom: isCarriedOver(order.productionMonth, selectedMonth) ? monthShort(order.productionMonth) : null,
      material: materialBadge(order, materials),
      cells: stages.map((stage) => {
        const orderStage = order.stages.find((candidate) => candidate.stageId === stage.id);
        return { stage, status: orderStage?.status ?? null, doneCount: orderStage?.doneCount ?? null };
      }),
      units: order.units.map((unit) => ({
        unitNumber: unit.unitNumber,
        cells: stages.map((stage) => unit.stages.find((unitStage) => unitStage.stageId === stage.id)?.status ?? null),
        shippingStatus: unit.shippingStatus,
        next: nextUnitShippingStep(order, unit),
        previous: previousUnitShippingStatus(unit),
      })),
      summary: shippingSummary(order),
    }));
  });

  protected readonly fillerRows = computed(() => fillerCount(this.rows().length));
  protected readonly visibleCount = computed(() => this.rows().filter((row) => row.visible).length);

  constructor() {
    usePrintOrientation('portrait');
    this.dictionariesService.load().subscribe({
      next: (dictionary) => this.dictionary.set(dictionary),
      error: () => this.error.set('Nie udało się wczytać słowników.'),
    });

    effect(() => {
      const month = this.filters.month();
      this.reloadTick();
      untracked(() => this.loadOrders(month));
    });
  }

  protected print(): void {
    window.print();
  }

  protected onStatusChange(order: OrderDto, stage: ProductionStageDto, status: ProductionTaskStatus): void {
    if (!order.stages.some((orderStage) => orderStage.stageId === stage.id)) {
      return;
    }

    this.error.set(null);
    this.orders.update((orders) => replaceOrder(orders, setStageStatus(this.current(order), stage.id, status)));
    this.ordersService.setStageStatus(order.id, stage.id, status).subscribe({
      next: (saved) => this.orders.update((orders) => replaceOrder(orders, mergeSavedStage(this.current(order), saved))),
      error: () => {
        this.orders.update((orders) => replaceOrder(orders, order));
        this.error.set(`Nie udało się zapisać statusu etapu ${stage.code}. Zmiana została cofnięta.`);
      },
    });
  }

  protected onUnitStatusChange(order: OrderDto, unitNumber: number, stage: ProductionStageDto, status: ProductionTaskStatus): void {
    this.error.set(null);
    this.orders.update((orders) => replaceOrder(orders, setUnitStageStatus(this.current(order), unitNumber, stage.id, status)));
    this.ordersService.setUnitStageStatus(order.id, unitNumber, stage.id, status).subscribe({
      next: (saved) => this.orders.update((orders) => replaceOrder(orders, mergeSavedStage(this.current(order), saved.main))),
      error: () => {
        this.orders.update((orders) => replaceOrder(orders, order));
        this.error.set(`Nie udało się zapisać statusu etapu ${stage.code} dla sztuki ${unitNumber}. Zmiana została cofnięta.`);
      },
    });
  }

  protected moveShipping(order: OrderDto, status: ShippingStatus): void {
    this.error.set(null);
    this.ordersService.setShipping(order.id, status, this.filters.month()).subscribe({
      next: (saved) => this.orders.update((orders) => replaceOrder(orders, saved)),
      error: (error: HttpErrorResponse) => this.error.set(problemMessage(error, 'Nie udało się zmienić statusu wysyłki.')),
    });
  }

  protected moveUnitShipping(order: OrderDto, unitNumber: number, status: ShippingStatus): void {
    this.error.set(null);
    this.ordersService.setUnitShipping(order.id, unitNumber, status, this.filters.month()).subscribe({
      next: (saved) => this.orders.update((orders) => replaceOrder(orders, saved)),
      error: (error: HttpErrorResponse) => this.error.set(problemMessage(error, 'Nie udało się zmienić statusu wysyłki sztuki.')),
    });
  }

  protected openTrash(): void {
    this.trashOpen.set(true);
  }

  protected closeTrash(): void {
    this.trashOpen.set(false);
  }

  protected onRestored(restored: OrderDto): void {
    this.notice.set({ message: `Przywrócono zamówienie ${restored.modelOrService} (${restored.company}).`, restoreId: null });
    this.reloadTick.update((tick) => tick + 1);
  }

  protected undoDelete(restoreId: number): void {
    this.error.set(null);
    this.ordersService.restore(restoreId).subscribe({
      next: (restored) => this.onRestored(restored),
      error: (error: HttpErrorResponse) => this.error.set(problemMessage(error, 'Nie udało się przywrócić zamówienia.')),
    });
  }

  protected dismissNotice(): void {
    this.notice.set(null);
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
    if (this.filters.month() && saved.productionMonth !== this.filters.month()) {
      this.filters.month.set(saved.productionMonth);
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
        this.notice.set({ message: `Usunięto zamówienie ${order.modelOrService} (${order.company}).`, restoreId: order.id });
        this.reloadTick.update((tick) => tick + 1);
      },
      error: (error: HttpErrorResponse) => {
        this.deleting.set(false);
        this.orderToDelete.set(null);
        this.error.set(problemMessage(error, 'Nie udało się usunąć zamówienia.'));
        this.reloadTick.update((tick) => tick + 1);
      },
    });
  }

  private loadOrders(month: string): void {
    const sequence = ++this.requestSequence;
    this.loading.set(true);
    this.ordersService.list({ month, fanTypeCode: '', search: '', hideDone: false, includeCarryOver: true }).subscribe({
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

  private current(order: OrderDto): OrderDto {
    return this.orders().find((candidate) => candidate.id === order.id) ?? order;
  }
}
