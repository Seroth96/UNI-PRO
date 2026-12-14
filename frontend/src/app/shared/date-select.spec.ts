import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DateSelect } from './date-select';

describe('DateSelect', () => {
  let fixture: ComponentFixture<DateSelect>;
  let emitted: string[];

  const list = (label: string): HTMLSelectElement =>
    (fixture.nativeElement as HTMLElement).querySelector<HTMLSelectElement>(`select[aria-label="${label}"]`)!;
  const choose = (label: string, value: string): void => {
    list(label).value = value;
    list(label).dispatchEvent(new Event('change'));
  };

  beforeEach(() => {
    fixture = TestBed.createComponent(DateSelect);
    fixture.componentRef.setInput('value', '2026-01-31');
    emitted = [];
    fixture.componentInstance.changed.subscribe((value) => emitted.push(value));
    fixture.detectChanges();
  });

  it('pokazuje dzień, miesiąc i rok jako listy bez natywnego pola daty', () => {
    expect([list('Dzień').value, list('Miesiąc').value, list('Rok').value]).toEqual(['31', '1', '2026']);
    expect(list('Dzień').options).toHaveLength(31);
    expect((fixture.nativeElement as HTMLElement).querySelector('input')).toBeNull();
  });

  it('po zmianie miesiąca skraca dzień do końca miesiąca', () => {
    choose('Miesiąc', '2');
    choose('Dzień', '5');

    expect(emitted).toEqual(['2026-02-28', '2026-01-05']);
  });
});
