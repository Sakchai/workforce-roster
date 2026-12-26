'use client';

import { useState, useTransition } from 'react';
import { useRouter } from 'next/navigation';
import { loginAction } from '@/actions/auth.actions';

const DEMO_ACCOUNTS = [
  { label: 'Head Nurse (Admin)', email: 'hn01@hospital.local', password: 'Password123!' },
  { label: 'Registered Nurse (RN)', email: 'rn01@hospital.local', password: 'Password123!' },
  { label: 'Nursing Assistant (NA)', email: 'na01@hospital.local', password: 'Password123!' },
];

export function LoginFormClient() {
  const router = useRouter();
  const [email, setEmail] = useState('hn01@hospital.local');
  const [password, setPassword] = useState('Password123!');
  const [error, setError] = useState<string | null>(null);
  const [isPending, startTransition] = useTransition();

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    startTransition(async () => {
      const res = await loginAction(email, password);
      if (!res.ok) {
        setError(res.message ?? 'Login failed.');
        return;
      }
      router.push('/');
      router.refresh();
    });
  }

  return (
    <div className="w-full max-w-md rounded-2xl border border-slate-200 bg-white p-8 shadow-sm">
      <div className="mb-6">
        <div className="inline-flex h-10 w-10 items-center justify-center rounded-xl bg-blue-600 text-white font-bold mb-3">
          WR
        </div>
        <h1 className="text-2xl font-bold text-slate-900">Workforce Roster</h1>
        <p className="text-sm text-slate-500 mt-1">
          Sign in with your hospital account (JWT + API Key secured).
        </p>
      </div>

      {error && (
        <div className="mb-4 rounded-lg border border-red-200 bg-red-50 px-3.5 py-2.5 text-sm text-red-700">
          {error}
        </div>
      )}

      <form onSubmit={handleSubmit} className="space-y-4">
        <div>
          <label className="block text-sm font-medium text-slate-700 mb-1">Email</label>
          <input
            type="email"
            required
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-blue-500 focus:outline-none focus:ring-2 focus:ring-blue-500/20"
            placeholder="hn01@hospital.local"
          />
        </div>

        <div>
          <label className="block text-sm font-medium text-slate-700 mb-1">Password</label>
          <input
            type="password"
            required
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-blue-500 focus:outline-none focus:ring-2 focus:ring-blue-500/20"
          />
        </div>

        <button
          type="submit"
          disabled={isPending}
          className="w-full rounded-lg bg-blue-600 px-4 py-2.5 text-sm font-semibold text-white hover:bg-blue-700 disabled:opacity-50 transition-colors cursor-pointer"
        >
          {isPending ? 'Signing in...' : 'Sign in'}
        </button>
      </form>

      <div className="mt-6 border-t border-slate-100 pt-5">
        <p className="text-xs font-semibold uppercase tracking-wide text-slate-400 mb-2.5">
          Quick-Fill Seeded Demo Accounts
        </p>
        <div className="space-y-2">
          {DEMO_ACCOUNTS.map((acc) => (
            <button
              key={acc.email}
              type="button"
              onClick={() => {
                setEmail(acc.email);
                setPassword(acc.password);
              }}
              className="w-full flex items-center justify-between rounded-lg border border-slate-200 px-3 py-2 text-left text-xs hover:bg-slate-50 transition-colors cursor-pointer"
            >
              <span className="font-medium text-slate-800">{acc.label}</span>
              <span className="font-mono text-slate-500">{acc.email}</span>
            </button>
          ))}
        </div>
      </div>
    </div>
  );
}
