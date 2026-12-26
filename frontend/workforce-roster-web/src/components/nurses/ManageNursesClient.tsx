'use client';

import { useCallback, useEffect, useMemo, useState, useTransition } from 'react';
import {
  createNurseAction,
  deleteNurseAction,
  searchNursesAction,
  updateNurseAction,
} from '@/actions/nurse.actions';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import type {
  ExperienceTier,
  NurseDto,
  NurseRole,
  PagedResultDto,
} from '@/types/roster';

const PAGE_SIZE = 10;

const TIER_LABELS: Record<ExperienceTier, { label: string; style: string }> = {
  TenPlusYears: { label: '10+ ปี (Shift Lead)', style: 'bg-amber-100 text-amber-800 border-amber-200' },
  FiveToTenYears: { label: '5–10 ปี', style: 'bg-blue-100 text-blue-800 border-blue-200' },
  ThreeToFourYears: { label: '3–4 ปี', style: 'bg-emerald-100 text-emerald-800 border-emerald-200' },
  ZeroToTwoYears: { label: '0–2 ปี', style: 'bg-slate-100 text-slate-700 border-slate-200' },
  None: { label: '-', style: 'bg-slate-100 text-slate-500 border-slate-200' },
};

function previewExperienceFromHireDate(hireDateStr: string): {
  years: number;
  tier: ExperienceTier;
} {
  if (!hireDateStr) return { years: 0, tier: 'ZeroToTwoYears' };
  const [y, m, d] = hireDateStr.split('-').map(Number);
  if (!y || !m || !d) return { years: 0, tier: 'ZeroToTwoYears' };

  const now = new Date();
  let years = now.getUTCFullYear() - y;
  const nowMonth = now.getUTCMonth() + 1;
  const nowDay = now.getUTCDate();
  if (nowMonth < m || (nowMonth === m && nowDay < d)) {
    years--;
  }
  years = Math.max(0, years);

  let tier: ExperienceTier = 'ZeroToTwoYears';
  if (years >= 10) tier = 'TenPlusYears';
  else if (years >= 5) tier = 'FiveToTenYears';
  else if (years >= 3) tier = 'ThreeToFourYears';

  return { years, tier };
}

interface ManageNursesClientProps {
  initialData: PagedResultDto<NurseDto>;
  initialDepartments: string[];
}

export function ManageNursesClient({
  initialData,
  initialDepartments,
}: ManageNursesClientProps) {
  const [data, setData] = useState<PagedResultDto<NurseDto>>(initialData);
  const [departments, setDepartments] = useState<string[]>(initialDepartments);

  // Search / Filter / Sort / Paging state (businessTool pattern)
  const [keyword, setKeyword] = useState('');
  const [debouncedKeyword, setDebouncedKeyword] = useState('');
  const [department, setDepartment] = useState('');
  const [role, setRole] = useState<NurseRole | ''>('');
  const [experienceTier, setExperienceTier] = useState<ExperienceTier | ''>('');
  const [includeInactive, setIncludeInactive] = useState(false);
  const [sortBy, setSortBy] = useState('employeeCode');
  const [sortDir, setSortDir] = useState<'asc' | 'desc'>('asc');
  const [page, setPage] = useState(1);

  const [statusMessage, setStatusMessage] = useState<string | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [isPending, startTransition] = useTransition();

  // Add / Edit Modal state
  const [modalMode, setModalMode] = useState<'create' | 'edit' | null>(null);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [formCode, setFormCode] = useState('');
  const [formName, setFormName] = useState('');
  const [formEmail, setFormEmail] = useState('');
  const [formPassword, setFormPassword] = useState('');
  const [formDept, setFormDept] = useState('IPD Ward 4A');
  const [formPosition, setFormPosition] = useState('Registered Nurse');
  const [formHireDate, setFormHireDate] = useState('2022-01-15');
  const [formRole, setFormRole] = useState<NurseRole>('RegisteredNurse');
  const [formShiftEligible, setFormShiftEligible] = useState(true);
  const [formIsAdmin, setFormIsAdmin] = useState(false);
  const [formTargetHours, setFormTargetHours] = useState(216);
  const [formIsActive, setFormIsActive] = useState(true);
  const [modalError, setModalError] = useState<string | null>(null);

  // Delete confirmation modal
  const [deletingNurse, setDeletingNurse] = useState<NurseDto | null>(null);

  // 300ms debounce on search keyword
  useEffect(() => {
    const t = setTimeout(() => {
      setDebouncedKeyword(keyword);
      setPage(1);
    }, 300);
    return () => clearTimeout(t);
  }, [keyword]);

  const fetchList = useCallback(
    (targetPage: number) => {
      startTransition(async () => {
        setErrorMessage(null);
        const res = await searchNursesAction({
          keyword: debouncedKeyword,
          department,
          role,
          experienceTier,
          includeInactive,
          page: targetPage,
          pageSize: PAGE_SIZE,
          sortBy,
          sortDir,
        });
        if (!res.ok || !res.data) {
          setErrorMessage(res.message ?? 'Failed to load nurses.');
          return;
        }
        setData(res.data);
      });
    },
    [debouncedKeyword, department, role, experienceTier, includeInactive, sortBy, sortDir]
  );

  useEffect(() => {
    let active = true;
    const load = async () => {
      const res = await searchNursesAction({
        keyword: debouncedKeyword,
        department,
        role,
        experienceTier,
        includeInactive,
        page,
        pageSize: PAGE_SIZE,
        sortBy,
        sortDir,
      });
      if (!active) return;
      if (!res.ok || !res.data) {
        setErrorMessage(res.message ?? 'Failed to load nurses.');
        return;
      }
      setErrorMessage(null);
      setData(res.data);
    };
    void load();
    return () => {
      active = false;
    };
  }, [debouncedKeyword, department, role, experienceTier, includeInactive, page, sortBy, sortDir]);

  const liveExpPreview = useMemo(
    () => previewExperienceFromHireDate(formHireDate),
    [formHireDate]
  );

  function handleSort(field: string) {
    if (sortBy === field) {
      setSortDir((prev) => (prev === 'asc' ? 'desc' : 'asc'));
    } else {
      setSortBy(field);
      setSortDir('asc');
    }
    setPage(1);
  }

  function handleClearFilters() {
    setKeyword('');
    setDebouncedKeyword('');
    setDepartment('');
    setRole('');
    setExperienceTier('');
    setIncludeInactive(false);
    setPage(1);
  }

  const hasActiveFilters = Boolean(
    keyword.trim() || department || role || experienceTier || includeInactive
  );

  function openCreateModal() {
    setModalMode('create');
    setEditingId(null);
    setFormCode('');
    setFormName('');
    setFormEmail('');
    setFormPassword('');
    setFormDept(departments[0] ?? 'IPD Ward 4A');
    setFormPosition('Registered Nurse');
    setFormHireDate(new Date().toISOString().slice(0, 10));
    setFormRole('RegisteredNurse');
    setFormShiftEligible(true);
    setFormIsAdmin(false);
    setFormTargetHours(216);
    setFormIsActive(true);
    setModalError(null);
  }

  function openEditModal(nurse: NurseDto) {
    setModalMode('edit');
    setEditingId(nurse.id);
    setFormCode(nurse.employeeCode);
    setFormName(nurse.fullName);
    setFormEmail(nurse.email);
    setFormPassword('');
    setFormDept(nurse.department);
    setFormPosition(nurse.position);
    setFormHireDate(nurse.hireDate);
    setFormRole(nurse.role);
    setFormShiftEligible(nurse.isShiftEligible);
    setFormIsAdmin(nurse.isAdmin);
    setFormTargetHours(nurse.targetMonthlyHours);
    setFormIsActive(nurse.isActive);
    setModalError(null);
  }

  function handleSaveModal(e: React.FormEvent) {
    e.preventDefault();
    setModalError(null);
    setStatusMessage(null);

    startTransition(async () => {
      if (modalMode === 'create') {
        const res = await createNurseAction({
          employeeCode: formCode,
          fullName: formName,
          email: formEmail,
          password: formPassword || undefined,
          department: formDept,
          position: formPosition,
          hireDate: formHireDate,
          role: formRole,
          isShiftEligible: formRole === 'HeadNurse' ? false : formShiftEligible,
          isAdmin: formRole === 'HeadNurse' ? true : formIsAdmin,
          targetMonthlyHours: formTargetHours,
        });
        if (!res.ok) {
          setModalError(res.message ?? 'Failed to create nurse.');
          return;
        }
        if (formDept && !departments.includes(formDept.trim())) {
          setDepartments((prev) => [...prev, formDept.trim()].sort());
        }
        setModalMode(null);
        setStatusMessage(`Added nurse ${res.data?.employeeCode} (${res.data?.yearsOfExperience}y • ${res.data?.experienceTier}).`);
        fetchList(1);
        setPage(1);
      } else if (modalMode === 'edit' && editingId) {
        const res = await updateNurseAction(editingId, {
          employeeCode: formCode,
          fullName: formName,
          email: formEmail,
          password: formPassword || undefined,
          department: formDept,
          position: formPosition,
          hireDate: formHireDate,
          role: formRole,
          isShiftEligible: formRole === 'HeadNurse' ? false : formShiftEligible,
          isAdmin: formRole === 'HeadNurse' ? true : formIsAdmin,
          targetMonthlyHours: formTargetHours,
          isActive: formIsActive,
        });
        if (!res.ok) {
          setModalError(res.message ?? 'Failed to update nurse.');
          return;
        }
        if (formDept && !departments.includes(formDept.trim())) {
          setDepartments((prev) => [...prev, formDept.trim()].sort());
        }
        setModalMode(null);
        setStatusMessage(`Updated ${res.data?.employeeCode} (${res.data?.yearsOfExperience}y • ${res.data?.experienceTier}).`);
        fetchList(page);
      }
    });
  }

  function handleConfirmDelete() {
    if (!deletingNurse) return;
    setErrorMessage(null);
    setStatusMessage(null);
    startTransition(async () => {
      const res = await deleteNurseAction(deletingNurse.id);
      if (!res.ok) {
        setErrorMessage(res.message ?? 'Failed to delete nurse.');
        setDeletingNurse(null);
        return;
      }
      setDeletingNurse(null);
      setStatusMessage(res.data?.message ?? 'Nurse deleted.');
      fetchList(page);
    });
  }

  const startIdx = data.totalItems === 0 ? 0 : (data.page - 1) * data.pageSize + 1;
  const endIdx = Math.min(data.page * data.pageSize, data.totalItems);

  const sortArrow = (field: string) =>
    sortBy === field ? (sortDir === 'asc' ? ' ▲' : ' ▼') : '';

  return (
    <div className="space-y-4">
      {/* Header Actions (businessTool concept) */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Manage Nurses</h1>
          <p className="text-sm text-slate-500 mt-0.5">
            Search, add, update, and manage ward staff. Years of experience and Experience Tier are auto-calculated from Hire Date.
          </p>
        </div>
        <div className="flex items-center gap-2">
          <button
            type="button"
            onClick={openCreateModal}
            className="rounded-lg bg-blue-600 px-3.5 py-2 text-sm font-semibold text-white hover:bg-blue-700 transition-colors cursor-pointer"
          >
            + Add Nurse
          </button>
          <button
            type="button"
            onClick={() => fetchList(page)}
            disabled={isPending}
            className="rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-50 cursor-pointer"
          >
            Refresh
          </button>
        </div>
      </div>

      {/* Filter & Search Bar */}
      <div className="rounded-xl border border-slate-200 bg-white p-3.5 flex flex-wrap items-center gap-2.5">
        <input
          type="text"
          value={keyword}
          onChange={(e) => setKeyword(e.target.value)}
          placeholder="Search code, name, email, position..."
          className="w-full sm:w-64 rounded-lg border border-slate-300 px-3 py-1.5 text-sm focus:border-blue-500 focus:outline-none"
        />

        <select
          value={department}
          onChange={(e) => {
            setDepartment(e.target.value);
            setPage(1);
          }}
          className="rounded-lg border border-slate-300 px-2.5 py-1.5 text-sm bg-white"
        >
          <option value="">All Departments</option>
          {departments.map((d) => (
            <option key={d} value={d}>
              {d}
            </option>
          ))}
        </select>

        <select
          value={role}
          onChange={(e) => {
            setRole(e.target.value as NurseRole | '');
            setPage(1);
          }}
          className="rounded-lg border border-slate-300 px-2.5 py-1.5 text-sm bg-white"
        >
          <option value="">All Roles</option>
          <option value="HeadNurse">HeadNurse</option>
          <option value="RegisteredNurse">RegisteredNurse</option>
          <option value="NursingAssistant">NursingAssistant</option>
        </select>

        <select
          value={experienceTier}
          onChange={(e) => {
            setExperienceTier(e.target.value as ExperienceTier | '');
            setPage(1);
          }}
          className="rounded-lg border border-slate-300 px-2.5 py-1.5 text-sm bg-white"
        >
          <option value="">All Experience Tiers</option>
          <option value="TenPlusYears">10+ ปี (Shift Lead)</option>
          <option value="FiveToTenYears">5–10 ปี</option>
          <option value="ThreeToFourYears">3–4 ปี</option>
          <option value="ZeroToTwoYears">0–2 ปี</option>
        </select>

        <label className="inline-flex items-center gap-1.5 text-xs text-slate-600 ml-1">
          <input
            type="checkbox"
            checked={includeInactive}
            onChange={(e) => {
              setIncludeInactive(e.target.checked);
              setPage(1);
            }}
          />
          Show inactive
        </label>

        <div className="ml-auto flex items-center gap-3">
          <span className="text-xs text-slate-500">
            {isPending ? 'Loading...' : `${data.totalItems} nurse(s) found`}
          </span>
          {hasActiveFilters && (
            <button
              type="button"
              onClick={handleClearFilters}
              className="text-xs font-medium text-blue-600 hover:underline cursor-pointer"
            >
              Clear Filters
            </button>
          )}
        </div>
      </div>

      {statusMessage && (
        <div className="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-2.5 text-sm text-emerald-800">
          {statusMessage}
        </div>
      )}
      {errorMessage && (
        <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-2.5 text-sm text-red-700">
          {errorMessage}
        </div>
      )}

      {/* Sortable Data Table */}
      <div className="rounded-xl border border-slate-200 bg-white overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm border-collapse">
            <thead className="bg-slate-50 text-xs uppercase text-slate-500 border-b border-slate-200">
              <tr>
                <th
                  onClick={() => handleSort('employeeCode')}
                  className="px-4 py-3 cursor-pointer hover:text-slate-900 select-none"
                >
                  Code{sortArrow('employeeCode')}
                </th>
                <th
                  onClick={() => handleSort('fullName')}
                  className="px-4 py-3 cursor-pointer hover:text-slate-900 select-none"
                >
                  Name / Email{sortArrow('fullName')}
                </th>
                <th
                  onClick={() => handleSort('department')}
                  className="px-4 py-3 cursor-pointer hover:text-slate-900 select-none"
                >
                  Department{sortArrow('department')}
                </th>
                <th
                  onClick={() => handleSort('position')}
                  className="px-4 py-3 cursor-pointer hover:text-slate-900 select-none"
                >
                  Position / Role{sortArrow('position')}
                </th>
                <th
                  onClick={() => handleSort('hireDate')}
                  className="px-4 py-3 cursor-pointer hover:text-slate-900 select-none"
                >
                  Hire Date{sortArrow('hireDate')}
                </th>
                <th
                  onClick={() => handleSort('experience')}
                  className="px-4 py-3 cursor-pointer hover:text-slate-900 select-none"
                >
                  Experience{sortArrow('experience')}
                </th>
                <th className="px-4 py-3 text-right">Actions</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {data.items.map((n) => {
                const tierInfo = TIER_LABELS[n.experienceTier] ?? TIER_LABELS.None;
                return (
                  <tr
                    key={n.id}
                    onClick={() => openEditModal(n)}
                    className={`hover:bg-slate-50 transition-colors cursor-pointer ${
                      !n.isActive ? 'opacity-55 bg-slate-50/50' : ''
                    }`}
                  >
                    <td className="px-4 py-2.5 font-mono text-xs font-semibold text-slate-700">
                      {n.employeeCode}
                      {!n.isActive && (
                        <span className="ml-1.5 rounded bg-slate-200 px-1.5 py-0.5 text-[10px] text-slate-600">
                          Inactive
                        </span>
                      )}
                    </td>
                    <td className="px-4 py-2.5">
                      <div className="font-medium text-slate-900">{n.fullName}</div>
                      <div className="text-xs text-slate-400">{n.email}</div>
                    </td>
                    <td className="px-4 py-2.5 text-xs text-slate-700">{n.department}</td>
                    <td className="px-4 py-2.5">
                      <div className="text-xs font-medium text-slate-800">{n.position}</div>
                      <div className="text-[11px] text-slate-500">
                        {n.role} {!n.isShiftEligible ? '• Management Only' : ''}
                      </div>
                    </td>
                    <td className="px-4 py-2.5 font-mono text-xs text-slate-700">
                      {n.hireDate}
                    </td>
                    <td className="px-4 py-2.5">
                      <div className="flex items-center gap-1.5">
                        <span className="font-semibold text-xs text-slate-800">
                          {n.yearsOfExperience}y
                        </span>
                        <span
                          className={`inline-flex rounded-full border px-2 py-0.5 text-[11px] font-medium ${tierInfo.style}`}
                        >
                          {tierInfo.label}
                        </span>
                      </div>
                    </td>
                    <td
                      className="px-4 py-2.5 text-right whitespace-nowrap space-x-1.5"
                      onClick={(e) => e.stopPropagation()}
                    >
                      <button
                        type="button"
                        onClick={() => openEditModal(n)}
                        className="rounded-md border border-slate-300 bg-white px-2.5 py-1 text-xs font-medium text-slate-700 hover:bg-slate-50 cursor-pointer"
                      >
                        Edit
                      </button>
                      <button
                        type="button"
                        onClick={() => setDeletingNurse(n)}
                        className="rounded-md border border-red-200 bg-red-50 px-2.5 py-1 text-xs font-medium text-red-700 hover:bg-red-100 cursor-pointer"
                      >
                        Delete
                      </button>
                    </td>
                  </tr>
                );
              })}

              {data.items.length === 0 && (
                <tr>
                  <td colSpan={7} className="px-4 py-10 text-center text-sm text-slate-500">
                    No nurses match your current filters.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>

        {/* Pagination Footer */}
        <div className="px-4 py-3 border-t border-slate-200 bg-slate-50 flex flex-wrap items-center justify-between gap-3 text-xs text-slate-600">
          <div>
            Showing <strong>{startIdx}</strong>–<strong>{endIdx}</strong> of{' '}
            <strong>{data.totalItems}</strong> nurses
          </div>
          <div className="flex items-center gap-1">
            <button
              type="button"
              disabled={page <= 1 || isPending}
              onClick={() => setPage((p) => Math.max(1, p - 1))}
              className="rounded-md border border-slate-300 bg-white px-2.5 py-1 font-medium hover:bg-slate-100 disabled:opacity-40 cursor-pointer"
            >
              Previous
            </button>
            {Array.from({ length: data.totalPages }, (_, i) => i + 1).map((pNum) => (
              <button
                key={pNum}
                type="button"
                onClick={() => setPage(pNum)}
                className={`rounded-md px-2.5 py-1 font-medium cursor-pointer ${
                  pNum === data.page
                    ? 'bg-blue-600 text-white'
                    : 'border border-slate-300 bg-white text-slate-700 hover:bg-slate-100'
                }`}
              >
                {pNum}
              </button>
            ))}
            <button
              type="button"
              disabled={page >= data.totalPages || isPending}
              onClick={() => setPage((p) => Math.min(data.totalPages, p + 1))}
              className="rounded-md border border-slate-300 bg-white px-2.5 py-1 font-medium hover:bg-slate-100 disabled:opacity-40 cursor-pointer"
            >
              Next
            </button>
          </div>
        </div>
      </div>

      {/* Add / Edit Nurse Modal Dialog */}
      {modalMode && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4">
          <div className="w-full max-w-2xl rounded-xl bg-white p-6 shadow-xl max-h-[92vh] overflow-y-auto">
            <h2 className="text-lg font-bold text-slate-900 mb-4">
              {modalMode === 'create' ? 'Add New Nurse' : `Edit Nurse — ${formCode}`}
            </h2>

            {modalError && (
              <div className="mb-4 rounded-lg border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-700">
                {modalError}
              </div>
            )}

            <form onSubmit={handleSaveModal} className="space-y-4">
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
                <div>
                  <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
                    Employee Code *
                  </label>
                  <input
                    type="text"
                    required
                    value={formCode}
                    onChange={(e) => setFormCode(e.target.value)}
                    placeholder="RN28"
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>

                <div>
                  <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
                    Full Name *
                  </label>
                  <input
                    type="text"
                    required
                    value={formName}
                    onChange={(e) => setFormName(e.target.value)}
                    placeholder="Registered Nurse 28"
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>

                <div>
                  <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
                    Email *
                  </label>
                  <input
                    type="email"
                    required
                    value={formEmail}
                    onChange={(e) => setFormEmail(e.target.value)}
                    placeholder="rn28@hospital.local"
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>

                <div>
                  <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
                    {modalMode === 'create' ? 'Password (default: Password123!)' : 'Reset Password (optional)'}
                  </label>
                  <input
                    type="password"
                    value={formPassword}
                    onChange={(e) => setFormPassword(e.target.value)}
                    placeholder={modalMode === 'create' ? 'Leave blank for default' : 'Leave blank to keep'}
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>

                <div>
                  <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
                    Department (แผนก) *
                  </label>
                  <input
                    type="text"
                    required
                    value={formDept}
                    onChange={(e) => setFormDept(e.target.value)}
                    placeholder="IPD Ward 4A"
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>

                <div>
                  <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
                    Position (ตำแหน่ง) *
                  </label>
                  <input
                    type="text"
                    required
                    value={formPosition}
                    onChange={(e) => setFormPosition(e.target.value)}
                    placeholder="Registered Nurse"
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>

                <div>
                  <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
                    Role *
                  </label>
                  <select
                    value={formRole}
                    onChange={(e) => {
                      const nextRole = e.target.value as NurseRole;
                      setFormRole(nextRole);
                      if (nextRole === 'HeadNurse') {
                        setFormShiftEligible(false);
                        setFormIsAdmin(true);
                      } else {
                        setFormShiftEligible(true);
                        setFormIsAdmin(false);
                      }
                    }}
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm bg-white"
                  >
                    <option value="HeadNurse">HeadNurse</option>
                    <option value="RegisteredNurse">RegisteredNurse</option>
                    <option value="NursingAssistant">NursingAssistant</option>
                  </select>
                </div>

                <div>
                  <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
                    Hire Date (วันเข้าทำงาน) *
                  </label>
                  <input
                    type="date"
                    required
                    value={formHireDate}
                    onChange={(e) => setFormHireDate(e.target.value)}
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>
              </div>

              {/* Auto-calculated Experience Preview */}
              <div className="rounded-lg border border-blue-200 bg-blue-50 px-3.5 py-2.5 flex items-center justify-between text-xs text-blue-900">
                <span>
                  Auto-calculated from Hire Date: <strong>{liveExpPreview.years} year(s)</strong>
                </span>
                <span
                  className={`inline-flex rounded-full border px-2.5 py-0.5 font-semibold ${
                    TIER_LABELS[liveExpPreview.tier].style
                  }`}
                >
                  {TIER_LABELS[liveExpPreview.tier].label}
                </span>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 items-center pt-1">
                <div>
                  <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
                    Target Monthly Hours
                  </label>
                  <input
                    type="number"
                    min={40}
                    max={300}
                    value={formTargetHours}
                    onChange={(e) => setFormTargetHours(Number(e.target.value))}
                    className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                  />
                </div>

                <label className="flex items-center gap-2 text-sm text-slate-700 pt-4">
                  <input
                    type="checkbox"
                    checked={formShiftEligible}
                    disabled={formRole === 'HeadNurse'}
                    onChange={(e) => setFormShiftEligible(e.target.checked)}
                  />
                  Shift Eligible
                </label>

                {modalMode === 'edit' && (
                  <label className="flex items-center gap-2 text-sm text-slate-700 pt-4">
                    <input
                      type="checkbox"
                      checked={formIsActive}
                      onChange={(e) => setFormIsActive(e.target.checked)}
                    />
                    Active
                  </label>
                )}
              </div>

              <div className="flex justify-end gap-2 pt-3 border-t border-slate-100">
                <button
                  type="button"
                  onClick={() => setModalMode(null)}
                  className="rounded-lg border border-slate-300 px-4 py-2 text-sm font-medium text-slate-700 cursor-pointer"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={isPending}
                  className="rounded-lg bg-blue-600 px-4 py-2 text-sm font-semibold text-white hover:bg-blue-700 disabled:opacity-50 cursor-pointer"
                >
                  {isPending ? 'Saving...' : modalMode === 'create' ? 'Create Nurse' : 'Save Changes'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Delete Confirmation Dialog (Yes / No) */}
      <ConfirmDialog
        open={Boolean(deletingNurse)}
        title="Confirm Delete Nurse"
        variant="danger"
        yesLabel="Yes"
        noLabel="No"
        isPending={isPending}
        onYes={handleConfirmDelete}
        onNo={() => setDeletingNurse(null)}
        message={
          deletingNurse ? (
            <>
              ต้องการลบพยาบาล <strong>{deletingNurse.fullName}</strong> (
              <span className="font-mono">{deletingNurse.employeeCode}</span>) ใช่หรือไม่?
              หากมีประวัติการขึ้นเวรหรือใบลา ระบบจะปิดการใช้งาน (Soft Delete) เพื่อรักษาประวัติการตรวจสอบ
            </>
          ) : null
        }
      />
    </div>
  );
}
