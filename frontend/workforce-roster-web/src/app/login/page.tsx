import { redirect } from 'next/navigation';
import { getCurrentUserAction } from '@/actions/auth.actions';
import { LoginFormClient } from '@/components/auth/LoginFormClient';

export default async function LoginPage() {
  const user = await getCurrentUserAction();
  if (user) {
    redirect('/');
  }

  return (
    <div className="min-h-screen flex items-center justify-center bg-slate-100 px-4 py-12">
      <LoginFormClient />
    </div>
  );
}
