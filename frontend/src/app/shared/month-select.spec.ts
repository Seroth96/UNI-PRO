import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MonthSelect } from './month-select';

@Component({
  imports: [MonthSelect],
  template: `<app-month-select [value]="value()" [max]="max()" (changed)="chosen.push($event); value.set($event)" />`,
})
class Host {
  readonly value = signal('2026-12');
  readonly max = signal<string | null>(null);
  readonly chosen: string[] = [];
}

describe('MonthSelect', () => {
  function setup(max: string | null = null) {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.max.set(max);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const month = root.querySelector<HTMLSelectElement>('select[aria-label="Miesiąc"]')!;
    const year = root.querySelector<HTMLSelectElement>('select[aria-label="Rok"]')!;
    const pick = (select: HTMLSelectElement, value: string): void => {
      select.value = value;
      select.dispatchEvent(new Event('change'));
      fixture.detectChanges();
    };
    return { fixture, root, month, year, pick };
  }

  it('pokazuje wybrany miesiąc po polsku i rok', () => {
    const { month, year } = setup();

    expect(month.options[month.selectedIndex].textContent?.trim()).toBe('grudzień');
    expect(year.value).toBe('2026');
    expect(month.options).toHaveLength(12);
  });

  it('zwraca miesiąc w formacie RRRR-MM po zmianie miesiąca albo roku', () => {
    const { fixture, month, year, pick } = setup();

    pick(month, '3');
    pick(year, '2025');

    expect(fixture.componentInstance.chosen).toEqual(['2026-03', '2025-03']);
  });

  it('blokuje miesiące po limicie i przycina wybór przy zmianie roku', () => {
    const { fixture, month, year, pick } = setup('2026-05');
    fixture.componentInstance.value.set('2026-05');
    fixture.detectChanges();

    expect(Array.from(month.options).filter((option) => option.disabled)).toHaveLength(7);
    expect(Math.max(...Array.from(year.options).map((option) => Number(option.value)))).toBe(2026);
    pick(year, '2025');
    expect(Array.from(month.options).filter((option) => option.disabled)).toHaveLength(0);
    pick(month, '12');
    pick(year, '2026');
    expect(fixture.componentInstance.chosen.at(-1)).toBe('2026-05');
  });
});
