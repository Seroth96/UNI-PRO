import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AttendanceEntryDto,
  AttendanceEntryRequest,
  EmployeeDto,
  EmployeeRateDto,
  EmployeeRateRequest,
  EmployeeRequest,
  MonthAttendanceDto,
} from '../models/api.models';

@Injectable({ providedIn: 'root' })
export class AttendanceService {
  private readonly http = inject(HttpClient);

  month(month: string): Observable<MonthAttendanceDto> {
    return this.http.get<MonthAttendanceDto>('/api/attendance', { params: { month } });
  }

  saveEntry(employeeId: number, date: string, request: AttendanceEntryRequest): Observable<AttendanceEntryDto> {
    return this.http.put<AttendanceEntryDto>(`/api/attendance/${employeeId}/${date}`, request);
  }

  clearEntry(employeeId: number, date: string): Observable<void> {
    return this.http.delete<void>(`/api/attendance/${employeeId}/${date}`);
  }

  employees(): Observable<EmployeeDto[]> {
    return this.http.get<EmployeeDto[]>('/api/employees');
  }

  createEmployee(request: EmployeeRequest): Observable<EmployeeDto> {
    return this.http.post<EmployeeDto>('/api/employees', request);
  }

  updateEmployee(id: number, request: EmployeeRequest): Observable<EmployeeDto> {
    return this.http.put<EmployeeDto>(`/api/employees/${id}`, request);
  }

  reorderEmployees(ids: readonly number[]): Observable<void> {
    return this.http.put<void>('/api/employees/order', { ids });
  }

  deleteEmployee(id: number): Observable<void> {
    return this.http.delete<void>(`/api/employees/${id}`);
  }

  rates(employeeId: number): Observable<EmployeeRateDto[]> {
    return this.http.get<EmployeeRateDto[]>(`/api/employees/${employeeId}/rates`);
  }

  addRate(employeeId: number, request: EmployeeRateRequest): Observable<EmployeeRateDto> {
    return this.http.post<EmployeeRateDto>(`/api/employees/${employeeId}/rates`, request);
  }

  updateRate(employeeId: number, rateId: number, request: EmployeeRateRequest): Observable<EmployeeRateDto> {
    return this.http.put<EmployeeRateDto>(`/api/employees/${employeeId}/rates/${rateId}`, request);
  }

  deleteRate(employeeId: number, rateId: number): Observable<void> {
    return this.http.delete<void>(`/api/employees/${employeeId}/rates/${rateId}`);
  }
}
