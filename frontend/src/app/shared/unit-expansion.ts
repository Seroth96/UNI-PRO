import { signal } from '@angular/core';
import { OrderDto } from '../models/api.models';

export class UnitExpansion {
  readonly expanded = signal<ReadonlySet<number>>(new Set());
  readonly printUnits = signal(false);

  isExpanded(orderId: number): boolean {
    return this.expanded().has(orderId);
  }

  toggle(orderId: number): void {
    this.expanded.update((current) => {
      const next = new Set(current);
      if (!next.delete(orderId)) {
        next.add(orderId);
      }
      return next;
    });
  }

  allExpanded(orders: readonly OrderDto[]): boolean {
    const multi = orders.filter((order) => order.units.length > 0);
    return multi.length > 0 && multi.every((order) => this.expanded().has(order.id));
  }

  toggleAll(orders: readonly OrderDto[]): void {
    const multi = orders.filter((order) => order.units.length > 0);
    this.expanded.set(this.allExpanded(orders) ? new Set() : new Set(multi.map((order) => order.id)));
  }

  onPrintUnitsChange(event: Event): void {
    this.printUnits.set((event.target as HTMLInputElement).checked);
  }
}
