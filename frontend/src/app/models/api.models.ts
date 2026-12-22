export const PRODUCTION_TASK_STATUSES = ['Todo', 'InProgress', 'Done', 'NotApplicable'] as const;

export type ProductionTaskStatus = (typeof PRODUCTION_TASK_STATUSES)[number];

export type ShippingStatus = 'None' | 'ReadyToShip' | 'Paid' | 'Shipped';

export interface FanTypeDto {
  readonly id: number;
  readonly code: string;
  readonly name: string;
  readonly displayOrder: number;
}

export interface CuttingPartDto {
  readonly id: number;
  readonly code: string;
  readonly name: string;
  readonly displayOrder: number;
  readonly columnGroup: string | null;
}

export interface FanTypePartDto {
  readonly fanTypeId: number;
  readonly fanTypeCode: string;
  readonly cuttingPartId: number;
  readonly cuttingPartCode: string;
  readonly isDefault: boolean;
}

export interface ProductionStageDto {
  readonly id: number;
  readonly code: string;
  readonly name: string;
  readonly displayOrder: number;
}

export interface MaterialDto {
  readonly id: number;
  readonly code: string;
  readonly name: string;
  readonly displayOrder: number;
  readonly isDefault: boolean;
}

export interface DictionaryDto {
  readonly fanTypes: readonly FanTypeDto[];
  readonly cuttingParts: readonly CuttingPartDto[];
  readonly fanTypeParts: readonly FanTypePartDto[];
  readonly productionStages: readonly ProductionStageDto[];
  readonly materials: readonly MaterialDto[];
}

export interface OrderStageDto {
  readonly stageId: number;
  readonly code: string;
  readonly name: string;
  readonly displayOrder: number;
  readonly status: ProductionTaskStatus;
  readonly completedAt: string | null;
  readonly doneCount: number | null;
}

export interface OrderUnitStageDto {
  readonly stageId: number;
  readonly status: ProductionTaskStatus;
}

export interface OrderUnitCuttingPartDto {
  readonly cuttingPartId: number;
  readonly status: ProductionTaskStatus;
}

export interface OrderUnitDto {
  readonly unitNumber: number;
  readonly stages: readonly OrderUnitStageDto[];
  readonly cuttingParts: readonly OrderUnitCuttingPartDto[];
  readonly shippingStatus: ShippingStatus;
}

export interface UnitStageStatusDto {
  readonly unitNumber: number;
  readonly stageId: number;
  readonly status: ProductionTaskStatus;
  readonly main: OrderStageDto;
}

export interface UnitCuttingPartStatusDto {
  readonly unitNumber: number;
  readonly cuttingPartId: number;
  readonly status: ProductionTaskStatus;
  readonly main: OrderCuttingPartDto;
}

export interface OrderCuttingPartDto {
  readonly cuttingPartId: number;
  readonly code: string;
  readonly name: string;
  readonly displayOrder: number;
  readonly columnGroup: string | null;
  readonly status: ProductionTaskStatus;
  readonly isRemoved: boolean;
  readonly doneCount: number | null;
}

export interface OrderDto {
  readonly id: number;
  readonly orderNumber: number;
  readonly modelOrService: string;
  readonly fanTypeId: number;
  readonly fanTypeCode: string;
  readonly materialId: number;
  readonly materialCode: string;
  readonly materialName: string;
  readonly materialRemoved: boolean;
  readonly fanTypeRemoved: boolean;
  readonly company: string;
  readonly quantity: number;
  readonly deadline: string;
  readonly isUrgent: boolean;
  readonly motorNote: string | null;
  readonly notes: string | null;
  readonly productionMonth: string;
  readonly createdAt: string;
  readonly stages: readonly OrderStageDto[];
  readonly cuttingParts: readonly OrderCuttingPartDto[];
  readonly units: readonly OrderUnitDto[];
  readonly shippingStatus: ShippingStatus;
  readonly readyToShipAt: string | null;
  readonly paidAt: string | null;
  readonly shippedAt: string | null;
  readonly canDelete: boolean;
}

export interface RemovedOrderDto {
  readonly id: number;
  readonly orderNumber: number;
  readonly modelOrService: string;
  readonly fanTypeCode: string;
  readonly company: string;
  readonly quantity: number;
  readonly deadline: string;
  readonly productionMonth: string;
  readonly removedAt: string;
}

export interface OrderRequest {
  readonly modelOrService: string;
  readonly fanTypeId: number;
  readonly materialId: number;
  readonly company: string;
  readonly quantity: number;
  readonly deadline: string;
  readonly isUrgent: boolean;
  readonly motorNote: string | null;
  readonly notes: string | null;
  readonly productionMonth: string;
}

export interface OrderFilters {
  readonly month: string;
  readonly fanTypeCode: string;
  readonly search: string;
  readonly hideDone: boolean;
  readonly includeCarryOver: boolean;
}

export interface FanTypeRequest {
  readonly code: string;
  readonly name: string;
  readonly displayOrder: number;
}

export interface CuttingPartRequest {
  readonly code: string;
  readonly name: string;
  readonly displayOrder: number;
  readonly columnGroup: string | null;
}

export interface MaterialRequest {
  readonly code: string;
  readonly name: string;
  readonly displayOrder: number;
  readonly isDefault: boolean;
}

export interface ValidationProblem {
  readonly title?: string;
  readonly detail?: string;
  readonly errors?: Readonly<Record<string, readonly string[]>>;
}

export const ATTENDANCE_STATUSES = ['Present', 'Vacation', 'SickLeave', 'Absent', 'Excused'] as const;

export type AttendanceStatus = (typeof ATTENDANCE_STATUSES)[number];

export interface EmployeeDto {
  readonly id: number;
  readonly firstName: string;
  readonly lastName: string;
  readonly isActive: boolean;
  readonly displayOrder: number;
}

export interface EmployeeRequest {
  readonly firstName: string;
  readonly lastName: string;
  readonly displayOrder: number;
  readonly isActive: boolean;
}

export interface AttendanceEntryDto {
  readonly date: string;
  readonly status: AttendanceStatus;
  readonly hours: number | null;
  readonly notes: string | null;
  readonly startTime: string | null;
  readonly endTime: string | null;
}

export interface AttendanceEntryRequest {
  readonly status: AttendanceStatus;
  readonly notes: string | null;
  readonly startTime: string | null;
  readonly endTime: string | null;
}

export interface AttendanceSummaryDto {
  readonly presentDays: number;
  readonly totalHours: number;
  readonly vacationDays: number;
  readonly sickLeaveDays: number;
  readonly absentDays: number;
}

export interface EmployeeAttendanceDto {
  readonly id: number;
  readonly firstName: string;
  readonly lastName: string;
  readonly isActive: boolean;
  readonly entries: readonly AttendanceEntryDto[];
  readonly summary: AttendanceSummaryDto;
  readonly pay: EmployeePayDto;
}

export interface EmployeePayDto {
  readonly hourlyRate: number;
  readonly hourlyBonusRate: number;
  readonly workHours: number;
  readonly presentDays: number;
  readonly vacationDays: number;
  readonly vacationHours: number;
  readonly sickLeaveDays: number;
  readonly sickLeaveHours: number;
  readonly basePay: number;
  readonly bonusPay: number;
  readonly vacationPay: number;
  readonly sickLeavePay: number;
  readonly total: number;
}

export interface EmployeeRateDto {
  readonly id: number;
  readonly effectiveFrom: string;
  readonly hourlyRate: number;
  readonly hourlyBonusRate: number;
}

export interface EmployeeRateRequest {
  readonly effectiveFrom: string;
  readonly hourlyRate: number;
  readonly hourlyBonusRate: number;
}

export interface MonthAttendanceDto {
  readonly month: string;
  readonly employees: readonly EmployeeAttendanceDto[];
}
