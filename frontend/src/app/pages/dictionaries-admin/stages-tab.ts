import { Component, computed, inject } from '@angular/core';
import { DictionariesService } from '../../services/dictionaries.service';

@Component({
  selector: 'app-stages-tab',
  template: `
    <p class="admin-note">Etapy produkcji są stałe i nie podlegają edycji w tej wersji aplikacji.</p>
    <table class="admin-table">
      <thead>
        <tr>
          <th>Kod</th>
          <th>Nazwa</th>
          <th>Kolejność</th>
        </tr>
      </thead>
      <tbody>
        @for (stage of stages(); track stage.id) {
          <tr>
            <td>
              <b>{{ stage.code }}</b>
            </td>
            <td>{{ stage.name }}</td>
            <td>{{ stage.displayOrder }}</td>
          </tr>
        }
      </tbody>
    </table>
  `,
})
export class StagesTab {
  private readonly service = inject(DictionariesService);

  protected readonly stages = computed(() => [...(this.service.current()?.productionStages ?? [])].sort((a, b) => a.displayOrder - b.displayOrder));
}
