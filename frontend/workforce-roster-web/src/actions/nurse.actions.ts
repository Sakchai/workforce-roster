'use server';

import { revalidatePath } from 'next/cache';
import { apiFetch } from '@/lib/api';
import type {
  ActionResult,
  CreateNursePayload,
  ExperienceTier,
  NurseDto,
  NurseRole,
  PagedResultDto,
  UpdateNursePayload,
} from '@/types/roster';

export async function searchNursesAction(params?: {
  keyword?: string;
  department?: string;
  role?: NurseRole | '';
  experienceTier?: ExperienceTier | '';
  includeInactive?: boolean;
  page?: number;
  pageSize?: number;
  sortBy?: string;
  sortDir?: 'asc' | 'desc';
}): Promise<ActionResult<PagedResultDto<NurseDto>>> {
  const query = new URLSearchParams();
  if (params?.keyword?.trim()) query.set('keyword', params.keyword.trim());
  if (params?.department) query.set('department', params.department);
  if (params?.role) query.set('role', params.role);
  if (params?.experienceTier) query.set('experienceTier', params.experienceTier);
  if (params?.includeInactive) query.set('includeInactive', 'true');
  query.set('page', String(params?.page ?? 1));
  query.set('pageSize', String(params?.pageSize ?? 10));
  if (params?.sortBy) query.set('sortBy', params.sortBy);
  if (params?.sortDir) query.set('sortDir', params.sortDir);

  return apiFetch<PagedResultDto<NurseDto>>(`/nurses/search?${query.toString()}`);
}

export async function getDepartmentsAction(): Promise<ActionResult<string[]>> {
  return apiFetch<string[]>('/nurses/departments');
}

export async function createNurseAction(
  payload: CreateNursePayload
): Promise<ActionResult<NurseDto>> {
  const res = await apiFetch<NurseDto>('/nurses', {
    method: 'POST',
    body: payload,
  });
  if (res.ok) {
    revalidatePath('/nurses');
    revalidatePath('/capacity');
  }
  return res;
}

export async function updateNurseAction(
  id: string,
  payload: UpdateNursePayload
): Promise<ActionResult<NurseDto>> {
  const res = await apiFetch<NurseDto>(`/nurses/${id}`, {
    method: 'PUT',
    body: payload,
  });
  if (res.ok) {
    revalidatePath('/nurses');
    revalidatePath('/capacity');
  }
  return res;
}

export async function deleteNurseAction(
  id: string
): Promise<ActionResult<{ softDeleted: boolean; message: string }>> {
  const res = await apiFetch<{ softDeleted: boolean; message: string }>(`/nurses/${id}`, {
    method: 'DELETE',
  });
  if (res.ok) {
    revalidatePath('/nurses');
    revalidatePath('/capacity');
  }
  return res;
}
