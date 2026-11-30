import { Component, input } from '@angular/core';

@Component({
  selector: 'app-placeholder-page',
  template: `
    <section class="placeholder">
      <h1>{{ title() }}</h1>
      <p>W przygotowaniu</p>
    </section>
  `,
  styles: `
    .placeholder {
      max-width: 40rem;
      margin: 3rem auto;
      padding: 0 1rem;
      text-align: center;
      color: var(--muted);
    }

    h1 {
      color: var(--primary);
    }
  `,
})
export class PlaceholderPage {
  readonly title = input.required<string>();
}
