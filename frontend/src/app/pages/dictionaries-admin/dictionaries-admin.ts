import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, OnInit, signal } from '@angular/core';
import { DictionariesService } from '../../services/dictionaries.service';
import { problemMessage } from '../../shared/problem';
import { AssignmentsTab } from './assignments-tab';
import { FanTypesTab } from './fan-types-tab';
import { MaterialsTab } from './materials-tab';
import { PartsTab } from './parts-tab';
import { StagesTab } from './stages-tab';

type TabKey = 'assignments' | 'parts' | 'fan-types' | 'materials' | 'stages';

interface TabDefinition {
  readonly key: TabKey;
  readonly label: string;
}

@Component({
  selector: 'app-dictionaries-admin',
  imports: [AssignmentsTab, PartsTab, FanTypesTab, MaterialsTab, StagesTab],
  templateUrl: './dictionaries-admin.html',
  styleUrl: './dictionaries-admin.css',
})
export class DictionariesAdminPage implements OnInit {
  private readonly service = inject(DictionariesService);

  protected readonly tabs: readonly TabDefinition[] = [
    { key: 'assignments', label: 'Przypisania' },
    { key: 'parts', label: 'Części CNC' },
    { key: 'fan-types', label: 'Typy wentylatorów' },
    { key: 'materials', label: 'Materiały' },
    { key: 'stages', label: 'Etapy produkcji' },
  ];
  protected readonly active = signal<TabKey>('assignments');
  protected readonly loaded = this.service.current;
  protected readonly error = signal<string | null>(null);

  ngOnInit(): void {
    this.service.reload().subscribe({
      error: (error: HttpErrorResponse) => this.error.set(problemMessage(error, 'Nie udało się wczytać słowników.')),
    });
  }

  protected select(key: TabKey): void {
    this.active.set(key);
  }
}
