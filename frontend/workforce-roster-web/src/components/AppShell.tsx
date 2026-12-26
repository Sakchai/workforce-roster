import Link from 'next/link';
import { logoutAction } from '@/actions/auth.actions';
import type { AuthUserDto } from '@/types/roster';

interface AppShellProps {
  user: AuthUserDto;
  activeNav: 'dashboard' | 'capacity' | 'roster' | 'leaves' | 'swaps' | 'nurses';
  defaultPeriodId?: string;
  children: React.ReactNode;
}

export function AppShell({ user, activeNav, defaultPeriodId, children }: AppShellProps) {
  const navItems = [
    { key: 'dashboard', label: 'Dashboard', href: '/', adminOnly: false },
    {
      key: 'roster',
      label: 'Roster Matrix',
      href: defaultPeriodId ? `/rosters/${defaultPeriodId}` : '/',
      adminOnly: false,
    },
    { key: 'capacity', label: 'Capacity', href: '/capacity', adminOnly: true },
    { key: 'nurses', label: 'Manage Nurses', href: '/nurses', adminOnly: true },
    { key: 'leaves', label: 'Leaves', href: '/leaves', adminOnly: false },
    { key: 'swaps', label: 'Shift Swaps', href: '/swaps', adminOnly: false },
  ] as const;

  return (
    <div className="min-h-screen flex flex-col">
      <header className="sticky top-0 z-30 border-b border-slate-200 bg-white/95 backdrop-blur">
        <div className="mx-auto max-w-[1440px] px-4 sm:px-6 h-16 flex items-center justify-between gap-4">
          <div className="flex items-center gap-6">
            <Link href="/" className="flex items-center gap-2.5 font-semibold text-slate-900">
              <span className="inline-flex h-8 w-8 items-center justify-center rounded-lg bg-blue-600 text-white text-sm font-bold">
                WR
              </span>
              <span className="hidden sm:inline">Workforce Roster</span>
            </Link>

            <nav className="flex items-center gap-1">
              {navItems
                .filter((item) => !item.adminOnly || user.isAdmin)
                .map((item) => {
                  const isActive = activeNav === item.key;
                  return (
                    <Link
                      key={item.key}
                      href={item.href}
                      className={`px-3 py-1.5 rounded-md text-sm font-medium transition-colors ${
                        isActive
                          ? 'bg-blue-50 text-blue-700'
                          : 'text-slate-600 hover:bg-slate-100 hover:text-slate-900'
                      }`}
                    >
                      {item.label}
                    </Link>
                  );
                })}
            </nav>
          </div>

          <div className="flex items-center gap-3">
            <div className="text-right hidden md:block">
              <div className="text-sm font-medium text-slate-900">{user.fullName}</div>
              <div className="text-xs text-slate-500 flex items-center justify-end gap-1.5">
                <span>{user.employeeCode}</span>
                <span>•</span>
                <span
                  className={`inline-flex items-center rounded-full px-2 py-0.5 text-[11px] font-medium ${
                    user.isAdmin
                      ? 'bg-amber-100 text-amber-800'
                      : 'bg-slate-100 text-slate-700'
                  }`}
                >
                  {user.isAdmin ? 'Head Nurse (Admin)' : user.role}
                </span>
              </div>
            </div>

            <form action={logoutAction}>
              <button
                type="submit"
                className="rounded-md border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50 transition-colors cursor-pointer"
              >
                Sign out
              </button>
            </form>
          </div>
        </div>
      </header>

      <main className="flex-1 mx-auto w-full max-w-[1440px] px-4 sm:px-6 py-6">
        {children}
      </main>
    </div>
  );
}
