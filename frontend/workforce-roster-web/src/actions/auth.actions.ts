'use server';

import { cookies } from 'next/headers';
import { redirect } from 'next/navigation';
import { apiFetch, AUTH_COOKIE_NAME } from '@/lib/api';
import type { ActionResult, AuthUserDto, LoginResponseDto } from '@/types/roster';

export async function loginAction(
  email: string,
  password: string
): Promise<ActionResult<AuthUserDto>> {
  const result = await apiFetch<LoginResponseDto>('/auth/login', {
    method: 'POST',
    body: { email, password },
    requireAuth: false,
  });

  if (!result.ok || !result.data) {
    return {
      ok: false,
      status: result.status,
      message: result.message ?? 'Invalid credentials.',
    };
  }

  const cookieStore = await cookies();
  cookieStore.set(AUTH_COOKIE_NAME, result.data.token, {
    httpOnly: true,
    sameSite: 'lax',
    secure: process.env.NODE_ENV === 'production' && process.env.COOKIE_SECURE === 'true',
    path: '/',
    expires: new Date(result.data.expiresAt),
  });

  return {
    ok: true,
    status: 200,
    data: result.data.user,
  };
}

export async function logoutAction(): Promise<void> {
  const cookieStore = await cookies();
  cookieStore.delete(AUTH_COOKIE_NAME);
  redirect('/login');
}

export async function getCurrentUserAction(): Promise<AuthUserDto | null> {
  const result = await apiFetch<AuthUserDto>('/auth/me', {
    method: 'GET',
    requireAuth: true,
  });
  return result.ok && result.data ? result.data : null;
}
