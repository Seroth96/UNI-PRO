import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { MaterialBadge, materialBadge } from '../../shared/material-badge';
import { DictionaryDto, OrderDto, ProductionTaskStatus } from '../../models/api.models';
import { DictionariesService } from '../../services/dictionaries.service';
import { OrdersService } from '../../services/orders.service';
import { CncCell, CncColumn, buildCncColumns, pickCell, zoneSpans, zoneStarts } from '../../shared/cnc-columns';
import { ARCHIVE_NOTICE, isCarriedOver, monthLabel, monthShort } from '../../shared/date-utils';
import { OrderAlert, isLate, orderAlert } from '../../shared/order-alert';
import { OrderFilterBar } from '../../shared/order-filter-bar';
import { OrderFilterState } from '../../shared/order-filter-state';
import { fillerCount } from '../../shared/print-rows';
import { isCncDone, mergeSavedPart, replaceOrder, setPartStatus, setUnitPartStatus, showProgress } from '../../shared/order-units';
import { isMainLocked } from '../../shared/order-shipping';
import { UnitExpansion } from '../../shared/unit-expansion';
import { StatusCell } from '../../shared/status-cell';
import { CncLegend } from '../cnc-legend/cnc-legend';

interface ScreenColumn extends CncColumn {
  readonly hidden: boolean;
  readonly zoneStartScreen: boolean;
  readonly zoneStartPrint: boolean;
}

interface CncRow {
  readonly order: OrderDto;
  readonly visible: boolean;
  readonly alert: OrderAlert | null;
  readonly ready: boolean;
  readonly late: boolean;
  readonly material: MaterialBadge | null;
  readonly carriedFrom: string | null;
  readonly cells: readonly (CncCell | null)[];
  readonly units: readonly UnitRow[];
}

interface UnitRow {
  readonly unitNumber: number;
  readonly locked: boolean;
  readonly cells: readonly (ProductionTaskStatus | null)[];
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
  protected readonly unitView = new UnitExpansion();
  protected readonly progressVisible = showProgress;
  protected readonly archived = this.filters.archived;
  protected readonly archiveNotice = ARCHIVE_NOTICE;
  protected readonly isLocked = isMainLocked;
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

  protected readonly columns = computed<readonly ScreenColumn[]>(() => {
    const shown = new Set(buildCncColumns(this.cuttingParts(), this.fanTypeParts(), this.filters.fanTypeCode(), this.orders()).map((column) => column.part.id));
    const all = buildCncColumns(this.cuttingParts(), this.fanTypeParts(), '', this.orders());
    const screenStarts = zoneStarts(all.filter((column) => shown.has(column.part.id)));
    const printStarts = zoneStarts(all);
    return all.map((column) => ({
      ...column,
      hidden: !shown.has(column.part.id),
      zoneStartScreen: screenStarts.has(column.part.id),
      zoneStartPrint: printStarts.has(column.part.id),
    }));
  });

  protected readonly screenZones = computed(() => zoneSpans(this.columns().filter((column) => !column.hidden)));
  protected readonly printZones = computed(() => zoneSpans(this.columns()));

  protected readonly rows = computed<readonly CncRow[]>(() => {
    const columns = this.columns();
    const materials = this.materials();
    const selectedMonth = this.filters.month();
    return this.orders().map((order) => {
      const ready = isCncDone(order);
      return {
        order,
        visible: this.filters.matches(order),
        alert: ready ? null : orderAlert(order, this.today),
        ready,
        late: isLate(order, this.today),
        carriedFrom: isCarriedOver(order.productionMonth, selectedMonth) ? monthShort(order.productionMonth) : null,
        material: materialBadge(order, materials),
        cells: columns.map((column) => pickCell(column, order)),
        units: order.units.map((unit) => ({
          unitNumber: unit.unitNumber,
          locked: unit.shippingStatus !== 'None',
          cells: columns.map((column) => unit.cuttingParts.find((part) => part.cuttingPartId === column.part.id)?.status ?? null),
        })),
      };
    });
  });

  protected readonly fillerRows = computed(() => fillerCount(this.rows().length));
  protected readonly visibleCount = computed(() => this.rows().filter((row) => row.visible).length);

  protected readonly hasMultiUnitOrders = computed(() => this.orders().some((order) => order.units.length > 0));

  constructor() {
    this.dictionariesService.load().subscribe({
      next: (dictionary) => this.dictionary.set(dictionary),
      error: () => this.error.set('Nie udało się wczytać słowników.'),
    });

    effect(() => {
      const month = this.filters.month();
      untracked(() => this.loadOrders(month));
    });
  }

  protected print(): void {
    window.print();
  }

  protected onStatusChange(order: OrderDto, cell: CncCell, status: ProductionTaskStatus): void {
    const partId = cell.part.cuttingPartId;

    this.error.set(null);
    this.orders.update((orders) => replaceOrder(orders, setPartStatus(this.current(order), partId, status)));
    this.ordersService.setCuttingPartStatus(order.id, partId, status).subscribe({
      next: (saved) => this.orders.update((orders) => replaceOrder(orders, mergeSavedPart(this.current(order), saved))),
      error: () => {
        this.orders.update((orders) => replaceOrder(orders, order));
        this.error.set(`Nie udało się zapisać statusu detalu ${cell.part.code}. Zmiana została cofnięta.`);
      },
    });
  }

  protected onUnitStatusChange(order: OrderDto, unitNumber: number, column: CncColumn, status: ProductionTaskStatus): void {
    const partId = column.part.id;

    this.error.set(null);
    this.orders.update((orders) => replaceOrder(orders, setUnitPartStatus(this.current(order), unitNumber, partId, status)));
    this.ordersService.setUnitCuttingPartStatus(order.id, unitNumber, partId, status).subscribe({
      next: (saved) => this.orders.update((orders) => replaceOrder(orders, mergeSavedPart(this.current(order), saved.main))),
      error: () => {
        this.orders.update((orders) => replaceOrder(orders, order));
        this.error.set(`Nie udało się zapisać statusu detalu ${column.part.code} dla sztuki ${unitNumber}. Zmiana została cofnięta.`);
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
