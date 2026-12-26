import { redirect } from 'next/navigation';
import { getCurrentUserAction } from '@/actions/auth.actions';
import { getDepartmentsAction, searchNursesAction } from '@/actions/nurse.actions';
import { getRosterPeriodsAction } from '@/actions/roster.actions';
import { AppShell } from '@/components/AppShell';
import { ManageNursesClient } from '@/components/nurses/ManageNursesClient';

export default async function NursesPage() {
  const user = await getCurrentUserAction();
  if (!user) redirect('/login');
  if (!user.isAdmin) redirect('/');

  const [nursesRes, deptRes, periodsRes] = await Promise.all([
    searchNursesAction({ page: 1, pageSize: 10, sortBy: 'employeeCode', sortDir: 'asc' }),
    getDepartmentsAction(),
    getRosterPeriodsAction(),
  ]);

  const defaultPeriodId = periodsRes.data?.[0]?.id;
  const initialData = nursesRes.data ?? {
    items: [],
    totalItems: 0,
    page: 1,
    pageSize: 10,
    totalPages: 1,
  };

  return (
    <AppShell user={user} activeNav="nurses" defaultPeriodId={defaultPeriodId}>
      <ManageNursesClient
        initialData={initialData}
        initialDepartments={deptRes.data ?? ['IPD Ward 4A']}
      />
    </AppShell>
  );
}
