'use server';

import { apiFetch } from '@/lib/api';
import type { ActionResult, CapacityReportDto } from '@/types/roster';

export async function getCapacityReportAction(params?: {
  shiftsPerDay?: number;
  workingDaysPerMonth?: number;
  daysInMonth?: number;
  leaveBufferPercent?: number;
}): Promise<ActionResult<CapacityReportDto>> {
  const query = new URLSearchParams();
  if (params?.shiftsPerDay !== undefined) query.set('shiftsPerDay', String(params.shiftsPerDay));
  if (params?.workingDaysPerMonth !== undefined)
    query.set('workingDaysPerMonth', String(params.workingDaysPerMonth));
  if (params?.daysInMonth !== undefined) query.set('daysInMonth', String(params.daysInMonth));
  if (params?.leaveBufferPercent !== undefined)
    query.set('leaveBufferPercent', String(params.leaveBufferPercent));

  const qs = query.toString();
  return apiFetch<CapacityReportDto>(`/capacity${qs ? `?${qs}` : ''}`);
}
