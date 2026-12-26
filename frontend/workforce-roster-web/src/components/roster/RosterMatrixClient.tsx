'use client';

import { useEffect, useMemo, useState, useTransition } from 'react';
import { useRouter } from 'next/navigation';
import {
  clearRosterAssignmentsAction,
  ensureRosterPeriodAction,
  upsertShiftAssignmentAction,
} from '@/actions/roster.actions';
import { getSolverJobAction, triggerSolveAction } from '@/actions/solver.actions';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import type {
  AuthUserDto,
  DailyShiftCoverageDto,
  ExperienceTier,
  NurseDto,
  RosterMatrixDto,
  RosterPeriodDto,
  ShiftAssignmentDto,
  SolverJobDto,
  ValidationWarningDto,
} from '@/types/roster';

const MONTH_OPTIONS = [
  { value: 1, label: '01 - January' },
  { value: 2, label: '02 - February' },
  { value: 3, label: '03 - March' },
  { value: 4, label: '04 - April' },
  { value: 5, label: '05 - May' },
  { value: 6, label: '06 - June' },
  { value: 7, label: '07 - July' },
  { value: 8, label: '08 - August' },
  { value: 9, label: '09 - September' },
  { value: 10, label: '10 - October' },
  { value: 11, label: '11 - November' },
  { value: 12, label: '12 - December' },
];

const RN_TIER_GROUPS: { tier: ExperienceTier; label: string; badge: string }[] = [
  { tier: 'TenPlusYears', label: 'Registered Nurse — 10+ ปี (Shift Lead / หัวหน้าเวร)', badge: '10+y Lead' },
  { tier: 'FiveToTenYears', label: 'Registered Nurse — 5–10 ปี', badge: '5-10y' },
  { tier: 'ThreeToFourYears', label: 'Registered Nurse — 3–4 ปี', badge: '3-4y' },
  { tier: 'ZeroToTwoYears', label: 'Registered Nurse — 0–2 ปี', badge: '0-2y' },
];

const SHIFT_BADGE_STYLES: Record<string, string> = {
  DAY: 'bg-blue-100 text-blue-800 border-blue-200',
  EVE: 'bg-violet-100 text-violet-800 border-violet-200',
  NGT: 'bg-slate-800 text-white border-slate-900',
  D12: 'bg-sky-100 text-sky-800 border-sky-200',
  N12: 'bg-indigo-900 text-white border-indigo-950',
};

export function RosterMatrixClient({
  user,
  matrix,
  periods,
}: {
  user: AuthUserDto;
  matrix: RosterMatrixDto;
  periods: RosterPeriodDto[];
}) {
  const router = useRouter();
  const [selectedYear, setSelectedYear] = useState(matrix.period.year);
  const [selectedMonth, setSelectedMonth] = useState(matrix.period.month);
  const [showClearConfirm, setShowClearConfirm] = useState(false);
  const [clearIncludeLocked, setClearIncludeLocked] = useState(false);
  const [job, setJob] = useState<SolverJobDto | null>(matrix.latestSolverJob);
  const [editingCell, setEditingCell] = useState<{
    nurseId: string;
    nurseName: string;
    date: string;
    existing: ShiftAssignmentDto | null;
  } | null>(null);

  const [selectedShiftTypeId, setSelectedShiftTypeId] = useState<string>('');
  const [isLocked, setIsLocked] = useState(false);
  const [forceOverrule, setForceOverrule] = useState(false);
  const [overruleReason, setOverruleReason] = useState('');
  const [cellError, setCellError] = useState<string | null>(null);
  const [cellWarnings, setCellWarnings] = useState<ValidationWarningDto[]>([]);
  const [conflictBanner, setConflictBanner] = useState<string | null>(null);
  const [isPending, startTransition] = useTransition();

  // Build ordered dates array
  const dates = useMemo(() => {
    const list: string[] = [];
    const cur = new Date(`${matrix.period.startDate}T00:00:00Z`);
    const end = new Date(`${matrix.period.endDate}T00:00:00Z`);
    while (cur <= end) {
      list.push(cur.toISOString().slice(0, 10));
      cur.setUTCDate(cur.getUTCDate() + 1);
    }
    return list;
  }, [matrix.period.startDate, matrix.period.endDate]);

  // Lookup maps
  const assignmentMap = useMemo(() => {
    const map = new Map<string, ShiftAssignmentDto>();
    matrix.assignments.forEach((a) => map.set(`${a.nurseId}_${a.date}`, a));
    return map;
  }, [matrix.assignments]);

  const leaveSet = useMemo(() => {
    const set = new Set<string>();
    for (const l of matrix.approvedLeaves) {
      const cur = new Date(`${l.startDate}T00:00:00Z`);
      const end = new Date(`${l.endDate}T00:00:00Z`);
      while (cur <= end) {
        set.add(`${l.nurseId}_${cur.toISOString().slice(0, 10)}`);
        cur.setUTCDate(cur.getUTCDate() + 1);
      }
    }
    return set;
  }, [matrix.approvedLeaves]);

  const coverageMap = useMemo(() => {
    const map = new Map<string, DailyShiftCoverageDto>();
    matrix.coverage.forEach((c) => map.set(`${c.date}_${c.shiftCode}`, c));
    return map;
  }, [matrix.coverage]);

  // Poll solver job while Queued or Running
  useEffect(() => {
    if (!job || (job.status !== 'Queued' && job.status !== 'Running')) return;
    const timer = setInterval(async () => {
      const res = await getSolverJobAction(job.id, matrix.period.id);
      if (res.ok && res.data) {
        setJob(res.data);
        if (res.data.status !== 'Queued' && res.data.status !== 'Running') {
          router.refresh();
        }
      }
    }, 1500);
    return () => clearInterval(timer);
  }, [job, matrix.period.id, router]);

  const yearOptions = useMemo(() => {
    const baseYear = new Date().getUTCFullYear();
    const set = new Set<number>([baseYear - 1, baseYear, baseYear + 1, baseYear + 2, baseYear + 3, matrix.period.year]);
    periods.forEach((p) => set.add(p.year));
    return Array.from(set).sort((a, b) => a - b);
  }, [periods, matrix.period.year]);

  const periodKeyMap = useMemo(() => {
    const map = new Map<string, RosterPeriodDto>();
    periods.forEach((p) => map.set(`${p.year}-${p.month}`, p));
    return map;
  }, [periods]);

  function handlePeriodChange(nextYear: number, nextMonth: number) {
    setSelectedYear(nextYear);
    setSelectedMonth(nextMonth);
    setConflictBanner(null);

    const existing = periodKeyMap.get(`${nextYear}-${nextMonth}`);
    if (existing) {
      if (existing.id !== matrix.period.id) {
        router.push(`/rosters/${existing.id}`);
      }
      return;
    }

    if (!user.isAdmin) {
      setConflictBanner(
        `No saved roster plan exists yet for ${nextYear}-${String(nextMonth).padStart(2, '0')}.`
      );
      return;
    }

    startTransition(async () => {
      const res = await ensureRosterPeriodAction(nextYear, nextMonth);
      if (!res.ok || !res.data) {
        setConflictBanner(res.message ?? 'Unable to open selected month.');
        return;
      }
      router.push(`/rosters/${res.data.id}`);
    });
  }

  function runSolverNow(clearFirst: boolean) {
    setConflictBanner(null);
    startTransition(async () => {
      if (clearFirst) {
        const clearRes = await clearRosterAssignmentsAction(matrix.period.id, clearIncludeLocked);
        if (!clearRes.ok) {
          setShowClearConfirm(false);
          setConflictBanner(clearRes.message ?? 'Failed to clear existing assignments.');
          return;
        }
      }

      const res = await triggerSolveAction(matrix.period.id);
      setShowClearConfirm(false);
      if (!res.ok || !res.data) {
        setConflictBanner(res.message ?? 'Failed to start CP-SAT solver.');
        return;
      }
      setJob(res.data);
      if (clearFirst) {
        router.refresh();
      }
    });
  }

  function handleTriggerSolve() {
    if (matrix.assignments.length > 0) {
      setClearIncludeLocked(false);
      setShowClearConfirm(true);
      return;
    }
    runSolverNow(false);
  }

  function openCellModal(nurseId: string, nurseName: string, date: string) {
    if (!user.isAdmin) return;
    const existing = assignmentMap.get(`${nurseId}_${date}`) ?? null;
    setEditingCell({ nurseId, nurseName, date, existing });
    setSelectedShiftTypeId(existing?.shiftTypeId ?? '');
    setIsLocked(existing?.isLockedByAdmin ?? true);
    setForceOverrule(false);
    setOverruleReason(existing?.overruleReason ?? '');
    setCellError(null);
    setCellWarnings([]);
  }

  function saveCell() {
    if (!editingCell) return;
    setCellError(null);
    setCellWarnings([]);

    startTransition(async () => {
      const res = await upsertShiftAssignmentAction(matrix.period.id, {
        nurseId: editingCell.nurseId,
        date: editingCell.date,
        shiftTypeId: selectedShiftTypeId || null,
        isLockedByAdmin: isLocked,
        forceOverrule,
        overruleReason: forceOverrule ? overruleReason.trim() : null,
        expectedRowVersion: editingCell.existing?.rowVersion ?? null,
      });

      if (res.status === 409) {
        setEditingCell(null);
        setConflictBanner(res.message ?? 'Concurrency conflict detected. Refreshed latest roster.');
        router.refresh();
        return;
      }

      if (!res.ok) {
        setCellError(res.message ?? 'Unable to update cell.');
        if (res.validationWarnings) setCellWarnings(res.validationWarnings);
        return;
      }

      setEditingCell(null);
      router.refresh();
    });
  }

  return (
    <div className="space-y-4">
      {/* Year & Month Selector Bar */}
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-slate-200 bg-white px-4 py-3">
        <div className="flex flex-wrap items-center gap-3">
          <div className="flex items-center gap-2">
            <label className="text-xs font-semibold uppercase text-slate-500">Year</label>
            <select
              value={selectedYear}
              disabled={isPending}
              onChange={(e) => handlePeriodChange(Number(e.target.value), selectedMonth)}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-800"
            >
              {yearOptions.map((y) => (
                <option key={y} value={y}>
                  {y}
                </option>
              ))}
            </select>
          </div>

          <div className="flex items-center gap-2">
            <label className="text-xs font-semibold uppercase text-slate-500">Month</label>
            <select
              value={selectedMonth}
              disabled={isPending}
              onChange={(e) => handlePeriodChange(selectedYear, Number(e.target.value))}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-800"
            >
              {MONTH_OPTIONS.map((m) => {
                const matchedPeriod = periodKeyMap.get(`${selectedYear}-${m.value}`);
                const planned = (matchedPeriod?.assignmentCount ?? 0) > 0;
                return (
                  <option key={m.value} value={m.value}>
                    {m.label}
                    {planned ? ' ✓' : ''}
                  </option>
                );
              })}
            </select>
          </div>

          <span
            className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-semibold ${
              matrix.assignments.length > 0
                ? 'bg-emerald-100 text-emerald-800'
                : 'bg-slate-100 text-slate-600'
            }`}
          >
            {matrix.assignments.length > 0
              ? `Planned (${matrix.assignments.length} shifts)`
              : 'Not yet scheduled'}
          </span>
        </div>

        <div className="flex items-center gap-2">
          <a
            href={`/api/rosters/${matrix.period.id}/export`}
            className="rounded-lg border border-emerald-600 bg-emerald-50 px-3.5 py-2 text-sm font-semibold text-emerald-800 hover:bg-emerald-100 transition-colors"
          >
            Export Excel (.xlsx)
          </a>
          {user.isAdmin && (
            <button
              type="button"
              disabled={isPending || job?.status === 'Queued' || job?.status === 'Running'}
              onClick={handleTriggerSolve}
              className="rounded-lg bg-blue-600 px-4 py-2 text-sm font-semibold text-white hover:bg-blue-700 disabled:opacity-50 cursor-pointer"
            >
              {job?.status === 'Queued' || job?.status === 'Running'
                ? `Solving (${job.status})...`
                : matrix.assignments.length > 0
                ? 'Clear & Auto-Schedule (CP-SAT)'
                : 'Auto-Schedule (CP-SAT)'}
            </button>
          )}
        </div>
      </div>

      <div className="flex flex-wrap items-center gap-3 rounded-xl border border-slate-200 bg-white px-4 py-2.5 text-xs">
        {matrix.shiftTypes.map((st) => (
          <span
            key={st.id}
            className={`inline-flex items-center gap-1.5 rounded-md border px-2 py-1 font-semibold ${
              SHIFT_BADGE_STYLES[st.code] ?? 'bg-slate-100 text-slate-800'
            }`}
          >
            {st.code} ({st.startTime}-{st.endTime})
          </span>
        ))}
        <span className="inline-flex items-center gap-1 rounded-md border border-amber-300 bg-amber-50 px-2 py-1 font-semibold text-amber-800">
          ★ = Shift Lead (10+y RN)
        </span>
        <span className="inline-flex items-center gap-1 rounded-md border border-rose-200 bg-rose-50 px-2 py-1 font-medium text-rose-700">
          LV = Approved Leave
        </span>
        <span className="inline-flex items-center gap-1 rounded-md border border-orange-300 bg-orange-100 px-2 py-1 font-medium text-orange-800">
          ● Orange Badge = Admin Overruled
        </span>
      </div>

      {conflictBanner && (
        <div className="rounded-xl border border-amber-300 bg-amber-50 px-4 py-3 text-sm text-amber-900">
          {conflictBanner}
        </div>
      )}

      {job && (
        <div
          className={`rounded-xl border px-4 py-3 text-sm ${
            job.status === 'Optimal' || job.status === 'Feasible'
              ? 'border-emerald-200 bg-emerald-50 text-emerald-900'
              : job.status === 'Infeasible' || job.status === 'Failed'
              ? 'border-red-200 bg-red-50 text-red-900'
              : 'border-blue-200 bg-blue-50 text-blue-900'
          }`}
        >
          <div className="font-semibold">
            Latest CP-SAT Job: {job.status}
          </div>
          {job.summaryMessage && <div className="text-xs mt-0.5">{job.summaryMessage}</div>}
          {job.deficits.length > 0 && (
            <div className="mt-2 rounded-lg bg-white/80 p-2.5 text-xs space-y-1 border border-red-200">
              <div className="font-semibold text-red-800">Infeasibility Deficit Report:</div>
              {job.deficits.map((d, i) => (
                <div key={i}>
                  <span className="font-mono">{d.date}</span> [{d.shiftCode}] {d.role}: missing{' '}
                  <strong>{d.missingCount}</strong> ({d.availableCount}/{d.requiredCount}) — {d.reason}
                </div>
              ))}
            </div>
          )}
        </div>
      )}

      {/* Management-only Head Nurse banner (Mon-Fri Admin, Sat-Sun Off, no shift rotation) */}
      {matrix.nurses.some((n) => !n.isShiftEligible) && (
        <div className="rounded-xl border border-indigo-200 bg-indigo-50/70 px-4 py-3 flex flex-wrap items-center justify-between gap-2 text-xs text-indigo-900">
          <div className="font-semibold">
            Ward Management (Admin Only — ไม่เข้าเวร, หยุดเสาร์–อาทิตย์):
          </div>
          <div className="flex flex-wrap gap-2">
            {matrix.nurses
              .filter((n) => !n.isShiftEligible)
              .map((hn) => (
                <span
                  key={hn.id}
                  className="inline-flex items-center gap-1.5 rounded-full bg-white border border-indigo-200 px-2.5 py-0.5 font-medium text-indigo-800"
                >
                  {hn.employeeCode} • {hn.fullName} (Mon–Fri)
                </span>
              ))}
          </div>
        </div>
      )}

      <div className="rounded-xl border border-slate-200 bg-white overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full border-collapse text-xs">
            <thead>
              <tr className="bg-slate-100 border-b border-slate-200">
                <th className="sticky left-0 z-20 bg-slate-100 px-3 py-2.5 text-left font-semibold text-slate-700 min-w-[190px] border-r border-slate-200">
                  Nurse (Grouped by Role)
                </th>
                {dates.map((d) => {
                  const dt = new Date(`${d}T00:00:00Z`);
                  const dayNum = d.slice(8, 10);
                  const dow = dt.toLocaleDateString('en-US', { weekday: 'short', timeZone: 'UTC' });
                  const isWeekend = dt.getUTCDay() === 0 || dt.getUTCDay() === 6;
                  return (
                    <th
                      key={d}
                      className={`px-1.5 py-2 text-center font-semibold min-w-[44px] border-r border-slate-200 ${
                        isWeekend ? 'bg-amber-50 text-amber-800' : 'text-slate-600'
                      }`}
                    >
                      <div>{dayNum}</div>
                      <div className="text-[10px] font-normal">{dow}</div>
                    </th>
                  );
                })}
              </tr>
            </thead>

            <tbody>
              {[
                ...RN_TIER_GROUPS.map((g) => ({
                  key: `rn_${g.tier}`,
                  label: g.label,
                  nurses: matrix.nurses.filter(
                    (n) => n.isShiftEligible && n.role === 'RegisteredNurse' && n.experienceTier === g.tier
                  ),
                })),
                {
                  key: 'na_all',
                  label: 'Nursing Assistant (2 per shift)',
                  nurses: matrix.nurses.filter(
                    (n) => n.isShiftEligible && n.role === 'NursingAssistant'
                  ),
                },
              ].map((group) => [
                <tr key={`hdr_${group.key}`} className="bg-slate-50 border-y border-slate-200">
                  <td
                    colSpan={dates.length + 1}
                    className="sticky left-0 px-3 py-1.5 font-bold uppercase tracking-wide text-[11px] text-slate-600"
                  >
                    {group.label} ({group.nurses.length})
                  </td>
                </tr>,
                ...group.nurses.map((nurse: NurseDto) => (
                  <tr key={nurse.id} className="border-b border-slate-100 hover:bg-slate-50/70">
                    <td className="sticky left-0 z-10 bg-white px-3 py-1.5 border-r border-slate-200 whitespace-nowrap">
                      <div className="font-medium text-slate-900">{nurse.fullName}</div>
                      <div className="text-[10px] text-slate-400">
                        {nurse.employeeCode} • {nurse.yearsOfExperience}y exp
                      </div>
                    </td>
                    {dates.map((d) => {
                      const cell = assignmentMap.get(`${nurse.id}_${d}`);
                      const isLeave = leaveSet.has(`${nurse.id}_${d}`);
                      return (
                        <td
                          key={d}
                          onClick={() => openCellModal(nurse.id, nurse.fullName, d)}
                          title={
                            cell?.isOverruled
                              ? `Overruled by ${cell.overruledByAdminName ?? 'Admin'}: ${cell.overruleReason ?? ''}`
                              : cell?.isShiftLead
                              ? 'Shift Lead (หัวหน้าเวร 10+ ปี)'
                              : isLeave
                              ? 'Approved Leave'
                              : undefined
                          }
                          className={`p-1 text-center border-r border-slate-100 relative ${
                            user.isAdmin ? 'cursor-pointer hover:bg-blue-50/60' : ''
                          }`}
                        >
                          {cell ? (
                            <div
                              className={`relative rounded border px-1 py-0.5 font-semibold text-[11px] ${
                                SHIFT_BADGE_STYLES[cell.shiftCode] ?? 'bg-slate-100 text-slate-800'
                              }`}
                            >
                              {cell.isShiftLead && (
                                <span className="mr-0.5 text-amber-500" title="Shift Lead (หัวหน้าเวร)">
                                  ★
                                </span>
                              )}
                              {cell.shiftCode}
                              {cell.isLockedByAdmin && (
                                <span className="ml-0.5 text-[9px]" title="Locked by Admin">
                                  🔒
                                </span>
                              )}
                              {cell.isOverruled && (
                                <span
                                  className="absolute -top-1 -right-1 h-2.5 w-2.5 rounded-full bg-orange-500 ring-2 ring-white"
                                  title={`Overruled: ${cell.overruleReason}`}
                                />
                              )}
                            </div>
                          ) : isLeave ? (
                            <span className="inline-block rounded bg-rose-100 px-1 py-0.5 text-[10px] font-semibold text-rose-700">
                              LV
                            </span>
                          ) : (
                            <span className="text-slate-300">-</span>
                          )}
                        </td>
                      );
                    })}
                  </tr>
                )),
              ])}
            </tbody>

            {/* Coverage Footer: Lead >=1/1, RN 8/8, NA 2/2 per shift */}
            <tfoot className="bg-slate-100 border-t-2 border-slate-300">
              {matrix.shiftTypes.map((st) => (
                <tr key={`cov_${st.id}`} className="border-b border-slate-200">
                  <td className="sticky left-0 z-10 bg-slate-100 px-3 py-1.5 font-semibold text-slate-700 border-r border-slate-200">
                    Coverage {st.code} (Lead / RN / NA)
                  </td>
                  {dates.map((d) => {
                    const cov = coverageMap.get(`${d}_${st.code}`);
                    const ok =
                      cov &&
                      cov.shiftLeadAssigned >= cov.shiftLeadRequired &&
                      cov.rnAssigned === cov.rnRequired &&
                      cov.naAssigned === cov.naRequired;
                    return (
                      <td
                        key={d}
                        className={`px-1 py-1 text-center font-mono text-[10px] border-r border-slate-200 ${
                          ok ? 'text-emerald-700 bg-emerald-50/70' : 'text-red-700 bg-red-50/70 font-semibold'
                        }`}
                      >
                        {cov
                          ? `${cov.shiftLeadAssigned}/${cov.shiftLeadRequired} ${cov.rnAssigned}/${cov.rnRequired} ${cov.naAssigned}/${cov.naRequired}`
                          : '-'}
                      </td>
                    );
                  })}
                </tr>
              ))}
            </tfoot>
          </table>
        </div>
      </div>

      {/* Confirm Clear & Auto-Schedule Dialog (Yes / No) */}
      <ConfirmDialog
        open={showClearConfirm}
        title="Confirm Clear & Auto-Schedule"
        variant="warning"
        yesLabel="Yes"
        noLabel="No"
        isPending={isPending}
        onYes={() => runSolverNow(true)}
        onNo={() => setShowClearConfirm(false)}
        message={
          <>
            ตารางเวร <strong>{matrix.period.name}</strong> มีการวางแผนไว้แล้ว (
            <strong>{matrix.assignments.length}</strong> ช่องเวร) ต้องการลบแผนเดิม (Clear)
            แล้วจัดเวรอัตโนมัติ (CP-SAT) ใหม่ใช่หรือไม่?
          </>
        }
        extraContent={
          <label className="flex items-center gap-2 text-xs text-slate-700 pt-1">
            <input
              type="checkbox"
              checked={clearIncludeLocked}
              onChange={(e) => setClearIncludeLocked(e.target.checked)}
            />
            รวมถึงล้างช่องที่ Admin ล็อกไว้ด้วย (Include Admin-locked cells)
          </label>
        }
      />

      {/* Admin Cell Edit / Lock / Force Overrule Modal */}
      {editingCell && user.isAdmin && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4">
          <div className="w-full max-w-md rounded-xl bg-white p-6 shadow-xl space-y-4">
            <div>
              <h3 className="text-base font-bold text-slate-900">
                Edit Shift Cell — {editingCell.nurseName}
              </h3>
              <p className="text-xs text-slate-500">Date: {editingCell.date}</p>
            </div>

            {cellError && (
              <div className="rounded-lg border border-red-200 bg-red-50 p-3 text-xs text-red-700 space-y-1">
                <div className="font-semibold">{cellError}</div>
                {cellWarnings.map((w, i) => (
                  <div key={i}>
                    [{w.code}] {w.message}
                  </div>
                ))}
              </div>
            )}

            <div className="space-y-3">
              <div>
                <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
                  Shift Type
                </label>
                <select
                  value={selectedShiftTypeId}
                  onChange={(e) => setSelectedShiftTypeId(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                >
                  <option value="">OFF (Unassigned)</option>
                  {matrix.shiftTypes.map((st) => (
                    <option key={st.id} value={st.id}>
                      {st.code} — {st.name}
                    </option>
                  ))}
                </select>
              </div>

              <label className="flex items-center gap-2 text-sm text-slate-700">
                <input
                  type="checkbox"
                  checked={isLocked}
                  onChange={(e) => setIsLocked(e.target.checked)}
                />
                Lock cell for CP-SAT solver (IsLockedByAdmin)
              </label>

              <label className="flex items-center gap-2 text-sm text-orange-700 font-medium">
                <input
                  type="checkbox"
                  checked={forceOverrule}
                  onChange={(e) => setForceOverrule(e.target.checked)}
                />
                Admin Force Overrule (bypass leave/turnaround warnings)
              </label>

              {forceOverrule && (
                <div>
                  <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
                    Overrule Reason (Required)
                  </label>
                  <textarea
                    rows={2}
                    value={overruleReason}
                    onChange={(e) => setOverruleReason(e.target.value)}
                    placeholder="Reason for overriding constraint..."
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>
              )}
            </div>

            <div className="flex justify-end gap-2 pt-2">
              <button
                type="button"
                onClick={() => setEditingCell(null)}
                className="rounded-lg border border-slate-300 px-4 py-2 text-sm font-medium text-slate-700 cursor-pointer"
              >
                Cancel
              </button>
              <button
                type="button"
                disabled={isPending || (forceOverrule && !overruleReason.trim())}
                onClick={saveCell}
                className="rounded-lg bg-blue-600 px-4 py-2 text-sm font-semibold text-white hover:bg-blue-700 disabled:opacity-50 cursor-pointer"
              >
                {isPending ? 'Saving...' : 'Save Cell'}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
