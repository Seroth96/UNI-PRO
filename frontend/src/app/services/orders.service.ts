import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  OrderCuttingPartDto,
  OrderDto,
  OrderFilters,
  OrderRequest,
  OrderStageDto,
  ProductionTaskStatus,
  RemovedOrderDto,
  ShippingStatus,
  UnitCuttingPartStatusDto,
  UnitStageStatusDto,
} from '../models/api.models';

@Injectable({ providedIn: 'root' })
export class OrdersService {
  private readonly http = inject(HttpClient);

  list(filters: OrderFilters): Observable<OrderDto[]> {
    let params = new HttpParams();
    if (filters.month) {
      params = params.set('month', filters.month);
    }
    if (filters.fanTypeCode) {
      params = params.set('fanTypeCode', filters.fanTypeCode);
    }
    if (filters.search.trim()) {
      params = params.set('search', filters.search.trim());
    }
    if (filters.hideDone) {
      params = params.set('hideDone', 'true');
    }
    if (filters.includeCarryOver) {
      params = params.set('includeCarryOver', 'true');
    }
    return this.http.get<OrderDto[]>('/api/orders', { params });
  }

  get(id: number): Observable<OrderDto> {
    return this.http.get<OrderDto>(`/api/orders/${id}`);
  }

  create(request: OrderRequest): Observable<OrderDto> {
    return this.http.post<OrderDto>('/api/orders', request);
  }

  update(id: number, request: OrderRequest): Observable<OrderDto> {
    return this.http.put<OrderDto>(`/api/orders/${id}`, request);
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`/api/orders/${id}`);
  }

  listRemoved(): Observable<RemovedOrderDto[]> {
    return this.http.get<RemovedOrderDto[]>('/api/orders/removed');
  }

  restore(id: number): Observable<OrderDto> {
    return this.http.post<OrderDto>(`/api/orders/${id}/restore`, null);
  }

  setShipping(orderId: number, status: ShippingStatus, month: string): Observable<OrderDto> {
    return this.http.patch<OrderDto>(`/api/orders/${orderId}/shipping`, { status, month });
  }

  setUnitShipping(orderId: number, unitNumber: number, status: ShippingStatus, month: string): Observable<OrderDto> {
    return this.http.patch<OrderDto>(`/api/orders/${orderId}/units/${unitNumber}/shipping`, { status, month });
  }

  setStageStatus(orderId: number, stageId: number, status: ProductionTaskStatus): Observable<OrderStageDto> {
    return this.http.patch<OrderStageDto>(`/api/orders/${orderId}/stages/${stageId}`, { status });
  }

  setCuttingPartStatus(orderId: number, cuttingPartId: number, status: ProductionTaskStatus): Observable<OrderCuttingPartDto> {
    return this.http.patch<OrderCuttingPartDto>(`/api/orders/${orderId}/cutting-parts/${cuttingPartId}`, { status });
  }

  setUnitStageStatus(orderId: number, unitNumber: number, stageId: number, status: ProductionTaskStatus): Observable<UnitStageStatusDto> {
    return this.http.patch<UnitStageStatusDto>(`/api/orders/${orderId}/units/${unitNumber}/stages/${stageId}`, { status });
  }

  setUnitCuttingPartStatus(
    orderId: number,
    unitNumber: number,
    cuttingPartId: number,
    status: ProductionTaskStatus,
  ): Observable<UnitCuttingPartStatusDto> {
    return this.http.patch<UnitCuttingPartStatusDto>(`/api/orders/${orderId}/units/${unitNumber}/cutting-parts/${cuttingPartId}`, { status });
  }
}
