import { cookies } from 'next/headers';
import { NextResponse } from 'next/server';
import { AUTH_COOKIE_NAME } from '@/lib/api';

export async function GET(
  _request: Request,
  context: { params: Promise<{ periodId: string }> }
) {
  const { periodId } = await context.params;
  const cookieStore = await cookies();
  const token = cookieStore.get(AUTH_COOKIE_NAME)?.value;

  if (!token) {
    return NextResponse.json({ message: 'Unauthorized' }, { status: 401 });
  }

  const baseUrl = (process.env.API_BASE_URL ?? 'http://localhost:5175').trim().replace(/\/+$/, '');
  const apiKey = process.env.WORKFORCE_API_KEY ?? 'dev-local-api-key-change-me';

  const backendRes = await fetch(`${baseUrl}/api/v1/rosters/${periodId}/export`, {
    method: 'GET',
    headers: {
      'x-functions-key': apiKey,
      'X-Api-Version': '1.0',
      Authorization: `Bearer ${token}`,
    },
    cache: 'no-store',
  });

  if (!backendRes.ok) {
    const errText = await backendRes.text();
    return NextResponse.json(
      { message: errText || 'Failed to export roster Excel.' },
      { status: backendRes.status }
    );
  }

  const buffer = await backendRes.arrayBuffer();
  const contentDisposition =
    backendRes.headers.get('content-disposition') ??
    `attachment; filename="roster-${periodId}.xlsx"`;

  return new NextResponse(buffer, {
    status: 200,
    headers: {
      'Content-Type':
        'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
      'Content-Disposition': contentDisposition,
      'Cache-Control': 'no-store',
    },
  });
}
