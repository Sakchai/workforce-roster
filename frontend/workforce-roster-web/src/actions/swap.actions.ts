'use server';

import { revalidatePath } from 'next/cache';
import { apiFetch } from '@/lib/api';
import type { ActionResult, ShiftSwapRequestDto } from '@/types/roster';

export async function getSwapsAction(
  periodId?: string
): Promise<ActionResult<ShiftSwapRequestDto[]>> {
  const qs = periodId ? `?periodId=${encodeURIComponent(periodId)}` : '';
  return apiFetch<ShiftSwapRequestDto[]>(`/swaps${qs}`);
}

export async function executeSwapAction(input: {
  rosterPeriodId: string;
  requesterAssignmentId: string;
  targetAssignmentId: string;
  forceOverrule: boolean;
  overruleReason?: string | null;
}): Promise<ActionResult<ShiftSwapRequestDto>> {
  const res = await apiFetch<ShiftSwapRequestDto>('/swaps', {
    method: 'POST',
    body: input,
  });
  if (res.ok) {
    revalidatePath('/swaps');
    revalidatePath(`/rosters/${input.rosterPeriodId}`);
  }
  return res;
}
