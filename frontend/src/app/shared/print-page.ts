import { DOCUMENT } from '@angular/common';
import { DestroyRef, inject } from '@angular/core';

const MARGIN_BOXES = ['@top-left', '@top-right', '@bottom-left', '@bottom-right'];

export function printPageRule(orientation: 'portrait' | 'landscape'): string {
  const boxes = MARGIN_BOXES.map((box) => `${box} { content: none; }`).join(' ');
  return `@page { size: A4 ${orientation}; margin: 0; ${boxes} }`;
}

export function usePrintOrientation(orientation: 'portrait' | 'landscape'): void {
  const document = inject(DOCUMENT);
  const rule = document.createElement('style');
  rule.textContent = printPageRule(orientation);
  document.head.appendChild(rule);
  inject(DestroyRef).onDestroy(() => rule.remove());
}
