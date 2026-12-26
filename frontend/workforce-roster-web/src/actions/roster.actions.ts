'use server';

import { revalidatePath } from 'next/cache';
import { apiFetch } from '@/lib/api';
import type {
  ActionResult,
  RosterMatrixDto,
  RosterPeriodDto,
  ShiftAssignmentDto,
} from '@/types/roster';

export async function getRosterPeriodsAction(): Promise<ActionResult<RosterPeriodDto[]>> {
  return apiFetch<RosterPeriodDto[]>('/rosters');
}

export async function createRosterPeriodAction(input: {
  year: number;
  month: number;
  name?: string;
}): Promise<ActionResult<RosterPeriodDto>> {
  const res = await apiFetch<RosterPeriodDto>('/rosters', {
    method: 'POST',
    body: input,
  });
  if (res.ok) {
    revalidatePath('/');
  }
  return res;
}

export async function ensureRosterPeriodAction(
  year: number,
  month: number
): Promise<ActionResult<RosterPeriodDto>> {
  const res = await apiFetch<RosterPeriodDto>('/rosters/ensure', {
    method: 'POST',
    body: { year, month },
  });
  if (res.ok) {
    revalidatePath('/');
  }
  return res;
}

export async function clearRosterAssignmentsAction(
  periodId: string,
  includeLocked = false
): Promise<ActionResult<{ deletedCount: number }>> {
  const res = await apiFetch<{ deletedCount: number }>(
    `/rosters/${periodId}/assignments?includeLocked=${includeLocked ? 'true' : 'false'}`,
    { method: 'DELETE' }
  );
  if (res.ok) {
    revalidatePath(`/rosters/${periodId}`);
  }
  return res;
}

export async function getRosterMatrixAction(
  periodId: string
): Promise<ActionResult<RosterMatrixDto>> {
  return apiFetch<RosterMatrixDto>(`/rosters/${periodId}`);
}

export async function upsertShiftAssignmentAction(
  periodId: string,
  payload: {
    nurseId: string;
    date: string;
    shiftTypeId: string | null;
    isLockedByAdmin: boolean;
    forceOverrule: boolean;
    overruleReason?: string | null;
    expectedRowVersion?: number | null;
  }
): Promise<ActionResult<ShiftAssignmentDto | null>> {
  const res = await apiFetch<ShiftAssignmentDto | null>(`/rosters/${periodId}/assignments`, {
    method: 'PUT',
    body: payload,
  });
  if (res.ok) {
    revalidatePath(`/rosters/${periodId}`);
  }
  return res;
}
