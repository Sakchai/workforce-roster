import Link from 'next/link';
import { redirect } from 'next/navigation';
import { getCurrentUserAction } from '@/actions/auth.actions';
import { getRosterPeriodsAction } from '@/actions/roster.actions';
import { getLeavesAction } from '@/actions/leave.actions';
import { AppShell } from '@/components/AppShell';

export default async function DashboardPage() {
  const user = await getCurrentUserAction();
  if (!user) {
    redirect('/login');
  }

  const [periodsRes, leavesRes] = await Promise.all([
    getRosterPeriodsAction(),
    getLeavesAction(),
  ]);

  const periods = periodsRes.data ?? [];
  const leaves = leavesRes.data ?? [];
  const pendingLeaves = leaves.filter((l) => l.status === 'Pending').length;
  const defaultPeriod = periods[0];

  return (
    <AppShell user={user} activeNav="dashboard" defaultPeriodId={defaultPeriod?.id}>
      <div className="space-y-6">
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
          <div>
            <h1 className="text-2xl font-bold text-slate-900">Ward Scheduling Overview</h1>
            <p className="text-sm text-slate-500 mt-0.5">
              Head Nurse 01 (Mon–Fri Management only, Sat–Sun off) • Per Shift: 8 RN (incl. 10+y Shift Lead) + 2 NA • DAY 07:00–15:00 / EVE 15:00–23:00 / NGT 23:00–07:00.
            </p>
          </div>
          {defaultPeriod && (
            <Link
              href={`/rosters/${defaultPeriod.id}`}
              className="inline-flex items-center justify-center rounded-lg bg-blue-600 px-4 py-2 text-sm font-semibold text-white hover:bg-blue-700 transition-colors"
            >
              Open {defaultPeriod.name}
            </Link>
          )}
        </div>

        <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
          <div className="rounded-xl border border-slate-200 bg-white p-5">
            <div className="text-xs font-semibold uppercase tracking-wide text-slate-400">
              Minimum Per Shift
            </div>
            <div className="mt-2 text-3xl font-bold text-slate-900">10 Staff</div>
            <p className="mt-1 text-sm text-slate-600">8 RN (≥1 Shift Lead 10+y) • 2 NA</p>
          </div>

          <div className="rounded-xl border border-slate-200 bg-white p-5">
            <div className="text-xs font-semibold uppercase tracking-wide text-slate-400">
              Roster Periods
            </div>
            <div className="mt-2 text-3xl font-bold text-slate-900">{periods.length}</div>
            <p className="mt-1 text-sm text-slate-600">
              {defaultPeriod ? `Active: ${defaultPeriod.startDate} to ${defaultPeriod.endDate}` : 'No periods created yet'}
            </p>
          </div>

          <div className="rounded-xl border border-slate-200 bg-white p-5">
            <div className="text-xs font-semibold uppercase tracking-wide text-slate-400">
              Pending Leave Requests
            </div>
            <div className="mt-2 text-3xl font-bold text-amber-600">{pendingLeaves}</div>
            <Link href="/leaves" className="mt-1 inline-block text-sm font-medium text-blue-600 hover:underline">
              Manage leaves →
            </Link>
          </div>
        </div>

        <div className="rounded-xl border border-slate-200 bg-white overflow-hidden">
          <div className="px-5 py-4 border-b border-slate-200 flex items-center justify-between">
            <h2 className="text-base font-semibold text-slate-900">Monthly Roster Periods</h2>
            {user.isAdmin && (
              <Link
                href="/capacity"
                className="text-sm font-medium text-blue-600 hover:underline"
              >
                Check Ward Capacity →
              </Link>
            )}
          </div>
          <div className="divide-y divide-slate-100">
            {periods.map((p) => (
              <div key={p.id} className="px-5 py-4 flex items-center justify-between gap-4">
                <div>
                  <div className="font-medium text-slate-900">{p.name}</div>
                  <div className="text-xs text-slate-500">
                    {p.startDate} to {p.endDate}
                  </div>
                </div>
                <Link
                  href={`/rosters/${p.id}`}
                  className="rounded-lg border border-slate-300 bg-white px-3.5 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50 transition-colors"
                >
                  Open Matrix
                </Link>
              </div>
            ))}
            {periods.length === 0 && (
              <div className="px-5 py-8 text-center text-sm text-slate-500">
                No roster periods found. Ensure backend API is running and seeded.
              </div>
            )}
          </div>
        </div>
      </div>
    </AppShell>
  );
}
