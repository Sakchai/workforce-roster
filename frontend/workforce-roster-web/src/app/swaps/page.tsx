import { redirect } from 'next/navigation';
import { getCurrentUserAction } from '@/actions/auth.actions';
import { getRosterMatrixAction, getRosterPeriodsAction } from '@/actions/roster.actions';
import { getSwapsAction } from '@/actions/swap.actions';
import { AppShell } from '@/components/AppShell';
import { SwapsClient } from '@/components/swaps/SwapsClient';

export default async function SwapsPage() {
  const user = await getCurrentUserAction();
  if (!user) redirect('/login');

  const periodsRes = await getRosterPeriodsAction();
  const activePeriod = periodsRes.data?.[0];

  const [matrixRes, swapsRes] = activePeriod
    ? await Promise.all([
        getRosterMatrixAction(activePeriod.id),
        getSwapsAction(activePeriod.id),
      ])
    : [{ ok: false, status: 404, data: undefined }, { ok: true, status: 200, data: [] }];

  return (
    <AppShell user={user} activeNav="swaps" defaultPeriodId={activePeriod?.id}>
      <div className="space-y-6">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Shift Swaps</h1>
          <p className="text-sm text-slate-500 mt-0.5">
            Same-role swaps only (HeadNurse ↔ HeadNurse, RN ↔ RN, NA ↔ NA). Head Nurse Admins may force overrule with an audited reason.
          </p>
        </div>

        <SwapsClient
          user={user}
          matrix={matrixRes.data ?? null}
          initialSwaps={swapsRes.data ?? []}
        />
      </div>
    </AppShell>
  );
}
