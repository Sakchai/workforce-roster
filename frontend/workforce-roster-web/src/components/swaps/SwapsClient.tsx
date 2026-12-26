'use client';

import { useMemo, useState, useTransition } from 'react';
import { executeSwapAction } from '@/actions/swap.actions';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import type {
  AuthUserDto,
  RosterMatrixDto,
  ShiftSwapRequestDto,
  ValidationWarningDto,
} from '@/types/roster';

export function SwapsClient({
  user,
  matrix,
  initialSwaps,
}: {
  user: AuthUserDto;
  matrix: RosterMatrixDto | null;
  initialSwaps: ShiftSwapRequestDto[];
}) {
  const [swaps, setSwaps] = useState<ShiftSwapRequestDto[]>(initialSwaps);
  const [requesterAssignmentId, setRequesterAssignmentId] = useState('');
  const [targetAssignmentId, setTargetAssignmentId] = useState('');
  const [warnings, setWarnings] = useState<ValidationWarningDto[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  const [showOverruleModal, setShowOverruleModal] = useState(false);
  const [showOverruleConfirm, setShowOverruleConfirm] = useState(false);
  const [overruleReason, setOverruleReason] = useState('');
  const [isPending, startTransition] = useTransition();

  const nurseMap = useMemo(() => {
    const map = new Map<string, (typeof matrix extends null ? never : NonNullable<typeof matrix>['nurses'][number])>();
    matrix?.nurses.forEach((n) => map.set(n.id, n));
    return map;
  }, [matrix]);

  const requesterOptions = useMemo(() => {
    if (!matrix) return [];
    return matrix.assignments
      .filter((a) => user.isAdmin || a.nurseId === user.id)
      .sort((a, b) => a.date.localeCompare(b.date));
  }, [matrix, user]);

  const selectedRequesterAssignment = useMemo(
    () => matrix?.assignments.find((a) => a.id === requesterAssignmentId) ?? null,
    [matrix, requesterAssignmentId]
  );

  const requesterRole = selectedRequesterAssignment
    ? nurseMap.get(selectedRequesterAssignment.nurseId)?.role ?? null
    : null;

  // Strictly filter target assignments to nurses with the IDENTICAL role
  const sameRoleTargetOptions = useMemo(() => {
    if (!matrix || !selectedRequesterAssignment || !requesterRole) return [];
    return matrix.assignments
      .filter((a) => {
        if (a.nurseId === selectedRequesterAssignment.nurseId) return false;
        const targetNurse = nurseMap.get(a.nurseId);
        return targetNurse?.role === requesterRole;
      })
      .sort((a, b) => a.date.localeCompare(b.date));
  }, [matrix, selectedRequesterAssignment, requesterRole, nurseMap]);

  function submitSwap(forceOverrule: boolean) {
    if (!matrix || !requesterAssignmentId || !targetAssignmentId) return;
    if (forceOverrule && !overruleReason.trim()) {
      setError('Overrule reason is required.');
      return;
    }

    setError(null);
    setSuccess(null);
    setWarnings([]);

    startTransition(async () => {
      const res = await executeSwapAction({
        rosterPeriodId: matrix.period.id,
        requesterAssignmentId,
        targetAssignmentId,
        forceOverrule,
        overruleReason: forceOverrule ? overruleReason.trim() : undefined,
      });

      if (!res.ok || !res.data) {
        setError(res.message ?? 'Swap failed.');
        if (res.validationWarnings && res.validationWarnings.length > 0) {
          setWarnings(res.validationWarnings);
        }
        return;
      }

      setSwaps((prev) => [res.data!, ...prev]);
      setShowOverruleConfirm(false);
      setShowOverruleModal(false);
      setOverruleReason('');
      setRequesterAssignmentId('');
      setTargetAssignmentId('');
      setSuccess(
        res.data.isOverruled
          ? 'Shift swap completed with Admin Force Overrule (audit logged).'
          : 'Same-role shift swap completed successfully.'
      );
    });
  }

  if (!matrix) {
    return (
      <div className="rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-800">
        No active roster period found. Run the CP-SAT solver on a roster period first so shifts exist to swap.
      </div>
    );
  }

  return (
    <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
      <div className="rounded-xl border border-slate-200 bg-white p-5 h-fit space-y-4">
        <div>
          <h2 className="text-base font-semibold text-slate-900">Request Same-Role Swap</h2>
          <p className="text-xs text-slate-500 mt-0.5">
            Period: {matrix.period.name}. Target nurse list is strictly filtered to identical role.
          </p>
        </div>

        {error && (
          <div className="rounded-lg border border-red-200 bg-red-50 p-3 text-sm text-red-700 space-y-2">
            <div className="font-medium">{error}</div>
            {warnings.length > 0 && (
              <ul className="list-disc pl-4 text-xs space-y-1">
                {warnings.map((w, idx) => (
                  <li key={idx}>
                    <strong>[{w.code}]</strong> {w.message}
                  </li>
                ))}
              </ul>
            )}
            {user.isAdmin && warnings.length > 0 && !warnings.some((w) => w.code === 'CROSS_ROLE_FORBIDDEN') && (
              <button
                type="button"
                onClick={() => setShowOverruleModal(true)}
                className="mt-2 rounded-md bg-orange-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-orange-700 cursor-pointer"
              >
                Admin Force Overrule...
              </button>
            )}
          </div>
        )}

        {success && (
          <div className="rounded-lg border border-emerald-200 bg-emerald-50 p-3 text-sm text-emerald-800">
            {success}
          </div>
        )}

        <div className="space-y-3">
          <div>
            <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
              1. Source Shift Assignment
            </label>
            <select
              value={requesterAssignmentId}
              onChange={(e) => {
                setRequesterAssignmentId(e.target.value);
                setTargetAssignmentId('');
              }}
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            >
              <option value="">Select shift to swap...</option>
              {requesterOptions.map((a) => {
                const n = nurseMap.get(a.nurseId);
                return (
                  <option key={a.id} value={a.id}>
                    {a.date} • {a.shiftCode} — {n?.employeeCode} {n?.fullName} ({n?.role})
                  </option>
                );
              })}
            </select>
          </div>

          <div>
            <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
              2. Target Shift (Same Role{requesterRole ? `: ${requesterRole}` : ''})
            </label>
            <select
              value={targetAssignmentId}
              onChange={(e) => setTargetAssignmentId(e.target.value)}
              disabled={!requesterRole}
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:bg-slate-100"
            >
              <option value="">
                {requesterRole ? `Select ${requesterRole} shift...` : 'Choose source shift first'}
              </option>
              {sameRoleTargetOptions.map((a) => {
                const n = nurseMap.get(a.nurseId);
                return (
                  <option key={a.id} value={a.id}>
                    {a.date} • {a.shiftCode}{a.isShiftLead ? ' ★Lead' : ''} — {n?.employeeCode} {n?.fullName}
                  </option>
                );
              })}
            </select>
          </div>

          <button
            type="button"
            disabled={isPending || !requesterAssignmentId || !targetAssignmentId}
            onClick={() => submitSwap(false)}
            className="w-full rounded-lg bg-blue-600 px-4 py-2 text-sm font-semibold text-white hover:bg-blue-700 disabled:opacity-50 cursor-pointer"
          >
            {isPending ? 'Validating & Swapping...' : 'Execute Same-Role Swap'}
          </button>
        </div>
      </div>

      <div className="lg:col-span-2 rounded-xl border border-slate-200 bg-white overflow-hidden">
        <div className="px-5 py-4 border-b border-slate-200">
          <h2 className="text-base font-semibold text-slate-900">Swap History ({swaps.length})</h2>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-sm text-left">
            <thead className="bg-slate-50 text-xs uppercase text-slate-500 border-b border-slate-200">
              <tr>
                <th className="px-4 py-3">Requester</th>
                <th className="px-4 py-3">Target</th>
                <th className="px-4 py-3">Role</th>
                <th className="px-4 py-3">Audit</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {swaps.map((s) => (
                <tr key={s.id}>
                  <td className="px-4 py-3 font-medium text-slate-900">{s.requesterNurseName}</td>
                  <td className="px-4 py-3 font-medium text-slate-900">{s.targetNurseName}</td>
                  <td className="px-4 py-3 text-xs text-slate-600">{s.requesterRole}</td>
                  <td className="px-4 py-3">
                    {s.isOverruled ? (
                      <span className="inline-flex items-center gap-1 rounded-full bg-orange-100 px-2.5 py-0.5 text-xs font-semibold text-orange-800">
                        Overruled: {s.overruleReason}
                      </span>
                    ) : (
                      <span className="inline-flex rounded-full bg-emerald-100 px-2.5 py-0.5 text-xs font-semibold text-emerald-800">
                        Compliant
                      </span>
                    )}
                  </td>
                </tr>
              ))}
              {swaps.length === 0 && (
                <tr>
                  <td colSpan={4} className="px-4 py-8 text-center text-slate-500">
                    No shift swaps recorded yet.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </div>

      {showOverruleModal && user.isAdmin && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4">
          <div className="w-full max-w-md rounded-xl bg-white p-6 shadow-xl space-y-4">
            <h3 className="text-lg font-bold text-orange-700">Admin Force Overrule</h3>
            <p className="text-sm text-slate-600">
              You are bypassing scheduling warnings. Every overrule is audited with your Admin ID, timestamp, and mandatory reason.
            </p>
            <div>
              <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
                Overrule Reason (Required)
              </label>
              <textarea
                rows={3}
                value={overruleReason}
                onChange={(e) => setOverruleReason(e.target.value)}
                placeholder="e.g., Emergency ward staffing coverage approved by Head Nurse"
                className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>
            <div className="flex justify-end gap-2">
              <button
                type="button"
                onClick={() => setShowOverruleModal(false)}
                className="rounded-lg border border-slate-300 px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50 cursor-pointer"
              >
                Cancel
              </button>
              <button
                type="button"
                disabled={isPending || !overruleReason.trim()}
                onClick={() => setShowOverruleConfirm(true)}
                className="rounded-lg bg-orange-600 px-4 py-2 text-sm font-semibold text-white hover:bg-orange-700 disabled:opacity-50 cursor-pointer"
              >
                Confirm Force Overrule
              </button>
            </div>
          </div>
        </div>
      )}

      <ConfirmDialog
        open={showOverruleConfirm}
        title="Confirm Admin Force Overrule"
        variant="warning"
        yesLabel="Yes"
        noLabel="No"
        isPending={isPending}
        onYes={() => submitSwap(true)}
        onNo={() => setShowOverruleConfirm(false)}
        message={
          <>
            ต้องการยืนยันทำ <strong>Admin Force Overrule</strong> เพื่อข้ามคำเตือนการแลกเวรด้วยเหตุผล{' '}
            <strong>&ldquo;{overruleReason.trim()}&rdquo;</strong> ใช่หรือไม่? (ระบบจะบันทึก Audit Log)
          </>
        }
      />
    </div>
  );
}
