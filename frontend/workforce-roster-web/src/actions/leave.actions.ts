'use server';

import { revalidatePath } from 'next/cache';
import { apiFetch } from '@/lib/api';
import type { ActionResult, LeaveRequestDto, LeaveType } from '@/types/roster';

export async function getLeavesAction(): Promise<ActionResult<LeaveRequestDto[]>> {
  return apiFetch<LeaveRequestDto[]>('/leaves');
}

export async function submitLeaveAction(input: {
  nurseId?: string;
  leaveType: LeaveType;
  startDate: string;
  endDate: string;
  reason: string;
}): Promise<ActionResult<LeaveRequestDto>> {
  const res = await apiFetch<LeaveRequestDto>('/leaves', {
    method: 'POST',
    body: input,
  });
  if (res.ok) {
    revalidatePath('/leaves');
  }
  return res;
}

export async function reviewLeaveAction(
  leaveId: string,
  approve: boolean
): Promise<ActionResult<LeaveRequestDto>> {
  const res = await apiFetch<LeaveRequestDto>(`/leaves/${leaveId}/review`, {
    method: 'PATCH',
    body: { approve },
  });
  if (res.ok) {
    revalidatePath('/leaves');
  }
  return res;
}
