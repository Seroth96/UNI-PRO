import { computed, signal } from '@angular/core';
import { OrderFilters } from '../models/api.models';
import { currentMonth } from './date-utils';

const SEARCH_DEBOUNCE_MS = 300;

export class OrderFilterState {
  readonly month = signal(currentMonth(new Date()));
  readonly fanTypeCode = signal('');
  readonly search = signal('');
  readonly hideDone = signal(false);
  readonly includeArchived = signal(false);

  readonly value = computed<OrderFilters>(() => ({
    month: this.month(),
    fanTypeCode: this.fanTypeCode(),
    search: this.search(),
    hideDone: this.hideDone(),
    includeArchived: this.includeArchived(),
    includeCarryOver: true,
  }));

  private searchTimer: ReturnType<typeof setTimeout> | undefined;

  onMonthChange(event: Event): void {
    this.month.set(this.inputValue(event));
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

  onIncludeArchivedChange(event: Event): void {
    this.includeArchived.set((event.target as HTMLInputElement).checked);
  }

  private inputValue(event: Event): string {
    return (event.target as HTMLInputElement | HTMLSelectElement).value;
  }
}
