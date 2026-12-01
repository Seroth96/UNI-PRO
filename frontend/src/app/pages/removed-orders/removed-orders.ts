import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, output, signal } from '@angular/core';
import { OrderDto, RemovedOrderDto } from '../../models/api.models';
import { OrdersService } from '../../services/orders.service';
import { monthLabel } from '../../shared/date-utils';
import { problemMessage } from '../../shared/problem';

@Component({
  selector: 'app-removed-orders',
  imports: [DatePipe],
  host: { '(document:keydown.escape)': 'closed.emit()' },
  templateUrl: './removed-orders.html',
  styleUrl: './removed-orders.css',
})
export class RemovedOrders implements OnInit {
  private readonly ordersService = inject(OrdersService);

  readonly restored = output<OrderDto>();
  readonly closed = output<void>();

  protected readonly orders = signal<readonly RemovedOrderDto[] | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busyId = signal<number | null>(null);
  protected readonly monthLabel = monthLabel;

  ngOnInit(): void {
    this.ordersService.listRemoved().subscribe({
      next: (orders) => this.orders.set(orders),
      error: (error: HttpErrorResponse) => {
        this.orders.set([]);
        this.error.set(problemMessage(error, 'Nie udało się wczytać usuniętych zamówień.'));
      },
    });
  }

  protected restore(order: RemovedOrderDto): void {
    this.error.set(null);
    this.busyId.set(order.id);
    this.ordersService.restore(order.id).subscribe({
      next: (restored) => {
        this.busyId.set(null);
        this.orders.update((orders) => (orders ?? []).filter((candidate) => candidate.id !== order.id));
        this.restored.emit(restored);
      },
      error: (error: HttpErrorResponse) => {
        this.busyId.set(null);
        this.error.set(problemMessage(error, `Nie udało się przywrócić zamówienia LP ${order.orderNumber}.`));
      },
    });
  }
}
