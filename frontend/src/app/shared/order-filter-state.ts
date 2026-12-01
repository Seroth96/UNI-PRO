import { computed, signal } from '@angular/core';
import { OrderDto, OrderFilters } from '../models/api.models';
import { currentMonth, isArchivedMonth } from './date-utils';

const SEARCH_DEBOUNCE_MS = 300;

export class OrderFilterState {
  readonly maxMonth = currentMonth(new Date());
  readonly month = signal(this.maxMonth);
  readonly fanTypeCode = signal('');
  readonly search = signal('');
  readonly hideDone = signal(false);

  readonly archived = computed(() => isArchivedMonth(this.month()));

  readonly value = computed<OrderFilters>(() => ({
    month: this.month(),
    fanTypeCode: this.fanTypeCode(),
    search: this.search(),
    hideDone: this.hideDone(),
    includeCarryOver: true,
  }));

  private searchTimer: ReturnType<typeof setTimeout> | undefined;

  matches(order: OrderDto): boolean {
    const fanTypeCode = this.fanTypeCode();
    const search = this.search().trim().toLowerCase();
    if (fanTypeCode && order.fanTypeCode !== fanTypeCode) {
      return false;
    }
    if (this.hideDone() && order.stages.some((stage) => stage.code === 'GOT' && stage.status === 'Done')) {
      return false;
    }
    return (
      search === '' ||
      [order.modelOrService, order.company, order.motorNote, order.notes].some((text) => text?.toLowerCase().includes(search))
    );
  }

  onFanTypeChange(event: Event): void {
    this.fanTypeCode.set(this.inputValue(event));
  }

  onSearchInput(event: Event): void {
    const value = this.inputValue(event);
    clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.search.set(value), SEARCH_DEBOUNCE_MS);
  }

  onHideDoneChange(event: Event): void {
    this.hideDone.set((event.target as HTMLInputElement).checked);
  }

  private inputValue(event: Event): string {
    return (event.target as HTMLInputElement | HTMLSelectElement).value;
  }
}
