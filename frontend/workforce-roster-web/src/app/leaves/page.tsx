import { redirect } from 'next/navigation';
import { getCurrentUserAction } from '@/actions/auth.actions';
import { getLeavesAction } from '@/actions/leave.actions';
import { getRosterPeriodsAction } from '@/actions/roster.actions';
import { AppShell } from '@/components/AppShell';
import { LeavesClient } from '@/components/leaves/LeavesClient';

export default async function LeavesPage() {
  const user = await getCurrentUserAction();
  if (!user) redirect('/login');

  const [leavesRes, periodsRes] = await Promise.all([
    getLeavesAction(),
    getRosterPeriodsAction(),
  ]);

  const defaultPeriodId = periodsRes.data?.[0]?.id;

  return (
    <AppShell user={user} activeNav="leaves" defaultPeriodId={defaultPeriodId}>
      <div className="space-y-6">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Leave Management</h1>
          <p className="text-sm text-slate-500 mt-0.5">
            Submit Sick, Personal, Vacation, Maternity, or Emergency leaves. Approved leaves are enforced as hard constraints by CP-SAT.
          </p>
        </div>

        <LeavesClient user={user} initialLeaves={leavesRes.data ?? []} />
      </div>
    </AppShell>
  );
}
