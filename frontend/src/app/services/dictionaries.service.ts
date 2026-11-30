import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, shareReplay } from 'rxjs';
import { DictionaryDto } from '../models/api.models';

@Injectable({ providedIn: 'root' })
export class DictionariesService {
  private readonly http = inject(HttpClient);
  private cached$: Observable<DictionaryDto> | null = null;

  load(): Observable<DictionaryDto> {
    this.cached$ ??= this.http.get<DictionaryDto>('/api/dictionaries').pipe(shareReplay({ bufferSize: 1, refCount: false }));
    return this.cached$;
  }
}
