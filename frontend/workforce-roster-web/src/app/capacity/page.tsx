import { redirect } from 'next/navigation';
import { getCurrentUserAction } from '@/actions/auth.actions';
import { getCapacityReportAction } from '@/actions/capacity.actions';
import { getRosterPeriodsAction } from '@/actions/roster.actions';
import { AppShell } from '@/components/AppShell';
import { CapacityCalculatorClient } from '@/components/capacity/CapacityCalculatorClient';

export default async function CapacityPage() {
  const user = await getCurrentUserAction();
  if (!user) redirect('/login');
  if (!user.isAdmin) redirect('/');

  const [capRes, periodsRes] = await Promise.all([
    getCapacityReportAction(),
    getRosterPeriodsAction(),
  ]);

  const defaultPeriodId = periodsRes.data?.[0]?.id;

  return (
    <AppShell user={user} activeNav="capacity" defaultPeriodId={defaultPeriodId}>
      <div className="space-y-6">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Ward Headcount Capacity Calculator</h1>
          <p className="text-sm text-slate-500 mt-0.5">
            Admin-only pre-scheduling check: 1 Head Nurse (Mon–Fri Admin), 8 RN/shift (incl. ≥1 Shift Lead 10+y), and 2 NA/shift across DAY (07:00–15:00), EVE (15:00–23:00), NGT (23:00–07:00).
          </p>
        </div>

        {capRes.ok && capRes.data ? (
          <CapacityCalculatorClient initialReport={capRes.data} />
        ) : (
          <div className="rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
            {capRes.message ?? 'Unable to load capacity report.'}
          </div>
        )}
      </div>
    </AppShell>
  );
}
