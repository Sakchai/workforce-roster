'use server';

import { revalidatePath } from 'next/cache';
import { apiFetch } from '@/lib/api';
import type { ActionResult, SolverJobDto } from '@/types/roster';

export async function triggerSolveAction(
  periodId: string
): Promise<ActionResult<SolverJobDto>> {
  const res = await apiFetch<SolverJobDto>(`/solver/periods/${periodId}/run`, {
    method: 'POST',
  });
  if (res.ok) {
    revalidatePath(`/rosters/${periodId}`);
  }
  return res;
}

export async function getSolverJobAction(
  jobId: string,
  periodId?: string
): Promise<ActionResult<SolverJobDto>> {
  const res = await apiFetch<SolverJobDto>(`/solver/jobs/${jobId}`);
  if (
    res.ok &&
    periodId &&
    res.data &&
    (res.data.status === 'Optimal' ||
      res.data.status === 'Feasible' ||
      res.data.status === 'Infeasible')
  ) {
    revalidatePath(`/rosters/${periodId}`);
  }
  return res;
}
