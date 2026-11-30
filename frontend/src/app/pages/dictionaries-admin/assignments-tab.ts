import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { DictionariesService } from '../../services/dictionaries.service';
import { problemMessage } from '../../shared/problem';

@Component({
  selector: 'app-assignments-tab',
  templateUrl: './assignments-tab.html',
})
export class AssignmentsTab {
  private readonly service = inject(DictionariesService);
  private readonly pickedFanTypeId = signal<number | null>(null);
  private readonly edited = signal<ReadonlySet<number> | null>(null);

  protected readonly fanTypes = computed(() => [...(this.service.current()?.fanTypes ?? [])].sort((a, b) => a.displayOrder - b.displayOrder));
  protected readonly cncParts = computed(() =>
    (this.service.current()?.cuttingParts ?? []).filter((part) => part.isCnc).sort((a, b) => a.displayOrder - b.displayOrder),
  );
  protected readonly fanTypeId = computed(() => this.pickedFanTypeId() ?? this.fanTypes()[0]?.id ?? null);
  private readonly saved = computed<ReadonlySet<number>>(() => {
    const id = this.fanTypeId();
    return new Set((this.service.current()?.fanTypeParts ?? []).filter((x) => x.fanTypeId === id).map((x) => x.cuttingPartId));
  });
  protected readonly selected = computed(() => this.edited() ?? this.saved());
  protected readonly selectedCount = computed(() => this.cncParts().filter((part) => this.selected().has(part.id)).length);
  protected readonly dirty = computed(() => {
    const edited = this.edited();
    const saved = this.saved();
    return edited !== null && (edited.size !== saved.size || [...edited].some((id) => !saved.has(id)));
  });
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly success = signal<string | null>(null);

  protected selectFanType(value: string): void {
    this.pickedFanTypeId.set(Number(value));
    this.edited.set(null);
    this.error.set(null);
    this.success.set(null);
  }

  protected toggle(partId: number, checked: boolean): void {
    const next = new Set(this.selected());
    if (checked) {
      next.add(partId);
    } else {
      next.delete(partId);
    }
    this.edited.set(next);
    this.success.set(null);
  }

  protected save(): void {
    const fanTypeId = this.fanTypeId();
    if (fanTypeId === null || !this.dirty()) {
      return;
    }

    this.saving.set(true);
    this.error.set(null);
    const cncIds = new Set(this.cncParts().map((part) => part.id));
    const untouched = [...this.saved()].filter((id) => !cncIds.has(id));
    const ids = [...this.selected()].filter((id) => cncIds.has(id));
    this.service.saveFanTypeParts(fanTypeId, [...untouched, ...ids]).subscribe({
      next: () => {
        this.saving.set(false);
        this.edited.set(null);
        this.success.set('Przypisania zapisane. Dotyczą nowych zamówień; istniejące zamówienia nie zmieniają się.');
      },
      error: (error: HttpErrorResponse) => {
        this.saving.set(false);
        this.error.set(problemMessage(error, 'Nie udało się zapisać przypisań.'));
      },
    });
  }
}
