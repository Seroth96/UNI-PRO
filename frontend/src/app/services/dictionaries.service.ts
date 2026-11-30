import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, map, shareReplay, switchMap, tap } from 'rxjs';
import {
  CuttingPartDto,
  CuttingPartRequest,
  DictionaryDto,
  FanTypeDto,
  FanTypePartDto,
  FanTypeRequest,
  MaterialDto,
  MaterialRequest,
} from '../models/api.models';

const BASE = '/api/dictionaries';

@Injectable({ providedIn: 'root' })
export class DictionariesService {
  private readonly http = inject(HttpClient);
  private cached$: Observable<DictionaryDto> | null = null;

  readonly current = signal<DictionaryDto | null>(null);

  load(): Observable<DictionaryDto> {
    this.cached$ ??= this.http.get<DictionaryDto>(BASE).pipe(
      tap((dictionary) => this.current.set(dictionary)),
      shareReplay({ bufferSize: 1, refCount: false }),
    );
    return this.cached$;
  }

  reload(): Observable<DictionaryDto> {
    this.cached$ = null;
    return this.load();
  }

  createFanType(request: FanTypeRequest): Observable<FanTypeDto> {
    return this.thenReload(this.http.post<FanTypeDto>(`${BASE}/fan-types`, request));
  }

  updateFanType(id: number, request: FanTypeRequest): Observable<FanTypeDto> {
    return this.thenReload(this.http.put<FanTypeDto>(`${BASE}/fan-types/${id}`, request));
  }

  deleteFanType(id: number): Observable<void> {
    return this.thenReload(this.http.delete<void>(`${BASE}/fan-types/${id}`));
  }

  saveFanTypeParts(fanTypeId: number, cuttingPartIds: readonly number[]): Observable<FanTypePartDto[]> {
    return this.thenReload(this.http.put<FanTypePartDto[]>(`${BASE}/fan-types/${fanTypeId}/parts`, { cuttingPartIds }));
  }

  createCuttingPart(request: CuttingPartRequest): Observable<CuttingPartDto> {
    return this.thenReload(this.http.post<CuttingPartDto>(`${BASE}/cutting-parts`, request));
  }

  updateCuttingPart(id: number, request: CuttingPartRequest): Observable<CuttingPartDto> {
    return this.thenReload(this.http.put<CuttingPartDto>(`${BASE}/cutting-parts/${id}`, request));
  }

  deleteCuttingPart(id: number): Observable<void> {
    return this.thenReload(this.http.delete<void>(`${BASE}/cutting-parts/${id}`));
  }

  createMaterial(request: MaterialRequest): Observable<MaterialDto> {
    return this.thenReload(this.http.post<MaterialDto>(`${BASE}/materials`, request));
  }

  updateMaterial(id: number, request: MaterialRequest): Observable<MaterialDto> {
    return this.thenReload(this.http.put<MaterialDto>(`${BASE}/materials/${id}`, request));
  }

  deleteMaterial(id: number): Observable<void> {
    return this.thenReload(this.http.delete<void>(`${BASE}/materials/${id}`));
  }

  private thenReload<T>(write: Observable<T>): Observable<T> {
    return write.pipe(switchMap((result) => this.reload().pipe(map(() => result))));
  }
}
