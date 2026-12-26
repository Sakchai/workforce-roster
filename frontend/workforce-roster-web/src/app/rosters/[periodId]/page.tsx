import { redirect } from 'next/navigation';
import { getCurrentUserAction } from '@/actions/auth.actions';
import { getRosterMatrixAction, getRosterPeriodsAction } from '@/actions/roster.actions';
import { AppShell } from '@/components/AppShell';
import { RosterMatrixClient } from '@/components/roster/RosterMatrixClient';

export default async function RosterPeriodPage({
  params,
}: {
  params: Promise<{ periodId: string }>;
}) {
  const user = await getCurrentUserAction();
  if (!user) redirect('/login');

  const { periodId } = await params;
  const [matrixRes, periodsRes] = await Promise.all([
    getRosterMatrixAction(periodId),
    getRosterPeriodsAction(),
  ]);

  return (
    <AppShell user={user} activeNav="roster" defaultPeriodId={periodId}>
      <div className="space-y-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">
            {matrixRes.data?.period.name ?? 'Roster Matrix'}
          </h1>
          <p className="text-sm text-slate-500 mt-0.5">
            {matrixRes.data
              ? `${matrixRes.data.period.startDate} to ${matrixRes.data.period.endDate} — Select Year/Month to view saved plans or run CP-SAT Auto-Schedule.`
              : 'Interactive ward nurse scheduling matrix.'}
          </p>
        </div>

        {matrixRes.ok && matrixRes.data ? (
          <RosterMatrixClient
            user={user}
            matrix={matrixRes.data}
            periods={periodsRes.data ?? []}
          />
        ) : (
          <div className="rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
            {matrixRes.message ?? 'Roster period not found.'}
          </div>
        )}
      </div>
    </AppShell>
  );
}
