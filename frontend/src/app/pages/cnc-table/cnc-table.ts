import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { MaterialBadge, materialBadge } from '../../shared/material-badge';
import { DictionaryDto, OrderDto, OrderFilters, ProductionTaskStatus } from '../../models/api.models';
import { DictionariesService } from '../../services/dictionaries.service';
import { OrdersService } from '../../services/orders.service';
import { CncCell, buildCncColumns, pickCell } from '../../shared/cnc-columns';
import { isCarriedOver, monthLabel, monthShort } from '../../shared/date-utils';
import { OrderAlert, orderAlert } from '../../shared/order-alert';
import { OrderFilterBar } from '../../shared/order-filter-bar';
import { OrderFilterState } from '../../shared/order-filter-state';
import { StatusCell } from '../../shared/status-cell';
import { CncLegend } from '../cnc-legend/cnc-legend';

interface CncRow {
  readonly order: OrderDto;
  readonly alert: OrderAlert | null;
  readonly material: MaterialBadge | null;
  readonly carriedFrom: string | null;
  readonly cells: readonly (CncCell | null)[];
}

@Component({
  selector: 'app-cnc-table',
  imports: [DatePipe, StatusCell, OrderFilterBar, CncLegend],
  templateUrl: './cnc-table.html',
  styleUrl: './cnc-table.css',
})
export class CncTablePage {
  private readonly dictionariesService = inject(DictionariesService);
  private readonly ordersService = inject(OrdersService);
  private readonly today = new Date();
  private requestSequence = 0;

  protected readonly filters = new OrderFilterState();
  protected readonly dictionary = signal<DictionaryDto | null>(null);
  protected readonly orders = signal<readonly OrderDto[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  protected readonly fanTypes = computed(() => this.dictionary()?.fanTypes ?? []);
  protected readonly materials = computed(() => this.dictionary()?.materials ?? []);
  protected readonly cuttingParts = computed(() => this.dictionary()?.cuttingParts ?? []);
  protected readonly fanTypeParts = computed(() => this.dictionary()?.fanTypeParts ?? []);
  protected readonly printTitle = computed(
    () =>
      `Zbiorcza tabela produkcji wentylatorów – detale CNC – ${this.filters.month() ? monthLabel(this.filters.month()) : 'wszystkie miesiące'}`,
  );

  protected readonly columns = computed(() =>
    buildCncColumns(this.cuttingParts(), this.fanTypeParts(), this.filters.fanTypeCode(), this.orders()),
  );

  protected readonly rows = computed<readonly CncRow[]>(() => {
    const columns = this.columns();
    const materials = this.materials();
    const selectedMonth = this.filters.month();
    return this.orders().map((order) => ({
      order,
      alert: orderAlert(order, this.today),
      carriedFrom: isCarriedOver(order.productionMonth, selectedMonth) ? monthShort(order.productionMonth) : null,
      material: materialBadge(order, materials),
      cells: columns.map((column) => pickCell(column, order)),
    }));
  });

  constructor() {
    this.dictionariesService.load().subscribe({
      next: (dictionary) => this.dictionary.set(dictionary),
      error: () => this.error.set('Nie udało się wczytać słowników.'),
    });

    effect(() => {
      const filters = this.filters.value();
      untracked(() => this.loadOrders(filters));
    });
  }

  protected print(): void {
    window.print();
  }

  protected onStatusChange(order: OrderDto, cell: CncCell, status: ProductionTaskStatus): void {
    const previous = cell.part.status;
    const partId = cell.part.cuttingPartId;

    this.error.set(null);
    this.applyPartStatus(order.id, partId, status);
    this.ordersService.setCuttingPartStatus(order.id, partId, status).subscribe({
      next: (saved) => this.applyPartStatus(order.id, partId, saved.status),
      error: () => {
        this.applyPartStatus(order.id, partId, previous);
        this.error.set(`Nie udało się zapisać statusu detalu ${cell.part.code}. Zmiana została cofnięta.`);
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

  private applyPartStatus(orderId: number, cuttingPartId: number, status: ProductionTaskStatus): void {
    this.orders.update((orders) =>
      orders.map((order) =>
        order.id === orderId
          ? {
              ...order,
              cuttingParts: order.cuttingParts.map((part) =>
                part.cuttingPartId === cuttingPartId ? { ...part, status } : part,
              ),
            }
          : order,
      ),
    );
  }
}
