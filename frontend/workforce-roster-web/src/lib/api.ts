import { cookies } from 'next/headers';
import type { ActionResult, ValidationWarningDto } from '@/types/roster';

export const AUTH_COOKIE_NAME = 'workforce_jwt';

function getApiBaseUrl(): string {
  const raw = process.env.API_BASE_URL ?? 'http://localhost:5175';
  return raw.trim().replace(/\/+$/, '');
}

function getApiKey(): string {
  return process.env.WORKFORCE_API_KEY ?? 'dev-local-api-key-change-me';
}

export async function apiFetch<T>(
  path: string,
  options: {
    method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE';
    body?: unknown;
    requireAuth?: boolean;
  } = {}
): Promise<ActionResult<T>> {
  const { method = 'GET', body, requireAuth = true } = options;

  const headers: Record<string, string> = {
    'x-functions-key': getApiKey(),
    'X-Api-Version': '1.0',
  };

  if (body !== undefined) {
    headers['Content-Type'] = 'application/json';
  }

  if (requireAuth) {
    const cookieStore = await cookies();
    const token = cookieStore.get(AUTH_COOKIE_NAME)?.value;
    if (!token) {
      return { ok: false, status: 401, message: 'Please sign in to continue.' };
    }
    headers['Authorization'] = `Bearer ${token}`;
  }

  const normalizedPath = path.startsWith('/') ? path : `/${path}`;
  const url = `${getApiBaseUrl()}/api/v1${normalizedPath}`;

  try {
    const res = await fetch(url, {
      method,
      headers,
      body: body !== undefined ? JSON.stringify(body) : undefined,
      cache: 'no-store',
    });

    if (res.status === 204) {
      return { ok: true, status: 204 };
    }

    const text = await res.text();
    let parsed: Record<string, unknown> | null = null;
    if (text) {
      try {
        parsed = JSON.parse(text);
      } catch {
        parsed = { message: text };
      }
    }

    if (!res.ok) {
      return {
        ok: false,
        status: res.status,
        message:
          (parsed?.message as string | undefined) ??
          `API request failed (${res.status})`,
        validationWarnings: parsed?.validationWarnings as
          | ValidationWarningDto[]
          | undefined,
      };
    }

    return {
      ok: true,
      status: res.status,
      data: parsed as T,
    };
  } catch (err) {
    const msg = err instanceof Error ? err.message : 'Unable to reach backend API.';
    return { ok: false, status: 503, message: msg };
  }
}
