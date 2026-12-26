export type NurseRole = 'HeadNurse' | 'RegisteredNurse' | 'NursingAssistant';

export type ExperienceTier =
  | 'None'
  | 'ZeroToTwoYears'
  | 'ThreeToFourYears'
  | 'FiveToTenYears'
  | 'TenPlusYears';

export type LeaveType = 'Sick' | 'Personal' | 'Vacation' | 'Maternity' | 'Emergency';

export type LeaveStatus = 'Pending' | 'Approved' | 'Rejected';

export type SolverJobStatus =
  | 'Queued'
  | 'Running'
  | 'Optimal'
  | 'Feasible'
  | 'Infeasible'
  | 'Failed';

export interface AuthUserDto {
  id: string;
  employeeCode: string;
  fullName: string;
  email: string;
  role: NurseRole;
  isAdmin: boolean;
}

export interface LoginResponseDto {
  token: string;
  expiresAt: string;
  user: AuthUserDto;
}

export interface NurseDto {
  id: string;
  employeeCode: string;
  fullName: string;
  email: string;
  department: string;
  position: string;
  hireDate: string;
  role: NurseRole;
  experienceTier: ExperienceTier;
  yearsOfExperience: number;
  isShiftEligible: boolean;
  isAdmin: boolean;
  targetMonthlyHours: number;
  isActive: boolean;
}

export interface PagedResultDto<T> {
  items: T[];
  totalItems: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface CreateNursePayload {
  employeeCode: string;
  fullName: string;
  email: string;
  password?: string;
  department: string;
  position: string;
  hireDate: string;
  role: NurseRole;
  isShiftEligible: boolean;
  isAdmin: boolean;
  targetMonthlyHours: number;
}

export interface UpdateNursePayload extends CreateNursePayload {
  isActive: boolean;
}

export interface RoleCapacityDto {
  role: string;
  requiredPerShift: number;
  shiftsPerDay: number;
  dailySlotsRequired: number;
  currentHeadcount: number;
  minimumHeadcount: number;
  recommendedHeadcount: number;
  deficitAgainstMinimum: number;
  deficitAgainstRecommended: number;
  isSufficient: boolean;
}

export interface CapacityReportDto {
  shiftsPerDay: number;
  workingDaysPerMonthPerNurse: number;
  daysInMonth: number;
  leaveBufferPercent: number;
  totalRequiredPerShift: number;
  roles: RoleCapacityDto[];
  isOverallSufficient: boolean;
}

export interface ShiftTypeDto {
  id: string;
  code: string;
  name: string;
  startTime: string;
  endTime: string;
  durationHours: number;
  isNightShift: boolean;
  colorHex: string;
}

export interface RosterPeriodDto {
  id: string;
  name: string;
  year: number;
  month: number;
  startDate: string;
  endDate: string;
  createdAt: string;
  assignmentCount: number;
}

export interface ShiftAssignmentDto {
  id: string;
  rosterPeriodId: string;
  nurseId: string;
  shiftTypeId: string;
  shiftCode: string;
  date: string;
  isShiftLead: boolean;
  isLockedByAdmin: boolean;
  isOverruled: boolean;
  overruleReason: string | null;
  overruledByAdminId: string | null;
  overruledByAdminName: string | null;
  overruledAt: string | null;
  rowVersion: number;
}

export interface DailyShiftCoverageDto {
  date: string;
  shiftCode: string;
  shiftLeadAssigned: number;
  shiftLeadRequired: number;
  rnAssigned: number;
  rnRequired: number;
  naAssigned: number;
  naRequired: number;
}

export interface ValidationWarningDto {
  code: string;
  message: string;
  nurseId: string | null;
  date: string | null;
}

export interface LeaveRequestDto {
  id: string;
  nurseId: string;
  nurseName: string;
  nurseEmployeeCode: string;
  nurseRole: NurseRole;
  leaveType: LeaveType;
  startDate: string;
  endDate: string;
  reason: string;
  status: LeaveStatus;
  reviewedByAdminId: string | null;
  reviewedAt: string | null;
  createdAt: string;
}

export interface ShiftSwapRequestDto {
  id: string;
  rosterPeriodId: string;
  requesterNurseId: string;
  requesterNurseName: string;
  requesterRole: NurseRole;
  targetNurseId: string;
  targetNurseName: string;
  targetRole: NurseRole;
  requesterAssignmentId: string;
  targetAssignmentId: string;
  status: string;
  isOverruled: boolean;
  overruleReason: string | null;
  overruledByAdminId: string | null;
  overruledAt: string | null;
  createdAt: string;
}

export interface DeficitItemDto {
  date: string;
  shiftCode: string;
  role: string;
  requiredCount: number;
  availableCount: number;
  missingCount: number;
  reason: string;
}

export interface SolverJobDto {
  id: string;
  rosterPeriodId: string;
  requestedByAdminId: string;
  status: SolverJobStatus;
  summaryMessage: string | null;
  deficits: DeficitItemDto[];
  createdAt: string;
  startedAt: string | null;
  completedAt: string | null;
}

export interface RosterMatrixDto {
  period: RosterPeriodDto;
  shiftTypes: ShiftTypeDto[];
  nurses: NurseDto[];
  assignments: ShiftAssignmentDto[];
  approvedLeaves: LeaveRequestDto[];
  coverage: DailyShiftCoverageDto[];
  latestSolverJob: SolverJobDto | null;
}

export interface ActionResult<T = unknown> {
  ok: boolean;
  status: number;
  data?: T;
  message?: string;
  validationWarnings?: ValidationWarningDto[];
}
