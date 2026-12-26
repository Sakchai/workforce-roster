'use client';

import { useState, useTransition } from 'react';
import { reviewLeaveAction, submitLeaveAction } from '@/actions/leave.actions';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import type { AuthUserDto, LeaveRequestDto, LeaveType } from '@/types/roster';

const LEAVE_TYPES: LeaveType[] = ['Sick', 'Personal', 'Vacation', 'Maternity', 'Emergency'];

export function LeavesClient({
  user,
  initialLeaves,
}: {
  user: AuthUserDto;
  initialLeaves: LeaveRequestDto[];
}) {
  const [leaves, setLeaves] = useState<LeaveRequestDto[]>(initialLeaves);
  const [leaveType, setLeaveType] = useState<LeaveType>('Vacation');
  const [startDate, setStartDate] = useState('');
  const [endDate, setEndDate] = useState('');
  const [reason, setReason] = useState('');
  const [message, setMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [pendingReview, setPendingReview] = useState<{
    leave: LeaveRequestDto;
    approve: boolean;
  } | null>(null);
  const [isPending, startTransition] = useTransition();

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    setMessage(null);
    startTransition(async () => {
      const res = await submitLeaveAction({ leaveType, startDate, endDate, reason });
      if (!res.ok || !res.data) {
        setError(res.message ?? 'Failed to submit leave request.');
        return;
      }
      setLeaves((prev) => [res.data!, ...prev]);
      setReason('');
      setMessage('Leave request submitted.');
    });
  }

  function handleReview(leaveId: string, approve: boolean) {
    setError(null);
    setMessage(null);
    startTransition(async () => {
      const res = await reviewLeaveAction(leaveId, approve);
      if (!res.ok || !res.data) {
        setError(res.message ?? 'Failed to update leave status.');
        return;
      }
      setLeaves((prev) => prev.map((l) => (l.id === leaveId ? res.data! : l)));
      setPendingReview(null);
      setMessage(approve ? 'Leave approved (hard constraint applied).' : 'Leave rejected.');
    });
  }

  return (
    <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
      <div className="rounded-xl border border-slate-200 bg-white p-5 h-fit">
        <h2 className="text-base font-semibold text-slate-900 mb-4">Submit Leave Request</h2>

        {error && (
          <div className="mb-3 rounded-lg border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-700">
            {error}
          </div>
        )}
        {message && (
          <div className="mb-3 rounded-lg border border-emerald-200 bg-emerald-50 px-3 py-2 text-sm text-emerald-800">
            {message}
          </div>
        )}

        <form onSubmit={handleSubmit} className="space-y-3.5">
          <div>
            <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
              Leave Type
            </label>
            <select
              value={leaveType}
              onChange={(e) => setLeaveType(e.target.value as LeaveType)}
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            >
              {LEAVE_TYPES.map((t) => (
                <option key={t} value={t}>
                  {t}
                </option>
              ))}
            </select>
          </div>

          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
                Start Date
              </label>
              <input
                type="date"
                required
                value={startDate}
                onChange={(e) => setStartDate(e.target.value)}
                className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
                End Date
              </label>
              <input
                type="date"
                required
                value={endDate}
                onChange={(e) => setEndDate(e.target.value)}
                className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>
          </div>

          <div>
            <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
              Reason
            </label>
            <textarea
              required
              rows={3}
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              placeholder="Provide reason for leave..."
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            />
          </div>

          <button
            type="submit"
            disabled={isPending}
            className="w-full rounded-lg bg-blue-600 px-4 py-2 text-sm font-semibold text-white hover:bg-blue-700 disabled:opacity-50 cursor-pointer"
          >
            {isPending ? 'Submitting...' : 'Submit Request'}
          </button>
        </form>
      </div>

      <div className="lg:col-span-2 rounded-xl border border-slate-200 bg-white overflow-hidden">
        <div className="px-5 py-4 border-b border-slate-200 flex items-center justify-between">
          <h2 className="text-base font-semibold text-slate-900">Leave Requests ({leaves.length})</h2>
          <span className="text-xs text-slate-500">Approved leaves are hard constraints (assigned = 0)</span>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-sm text-left">
            <thead className="bg-slate-50 text-xs uppercase text-slate-500 border-b border-slate-200">
              <tr>
                <th className="px-4 py-3">Nurse</th>
                <th className="px-4 py-3">Type</th>
                <th className="px-4 py-3">Dates</th>
                <th className="px-4 py-3">Status</th>
                {user.isAdmin && <th className="px-4 py-3 text-right">Actions</th>}
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {leaves.map((l) => (
                <tr key={l.id} className="hover:bg-slate-50/70">
                  <td className="px-4 py-3">
                    <div className="font-medium text-slate-900">{l.nurseName}</div>
                    <div className="text-xs text-slate-500">
                      {l.nurseEmployeeCode} • {l.nurseRole}
                    </div>
                  </td>
                  <td className="px-4 py-3">
                    <div className="font-medium text-slate-800">{l.leaveType}</div>
                    <div className="text-xs text-slate-500 max-w-xs truncate">{l.reason}</div>
                  </td>
                  <td className="px-4 py-3 font-mono text-xs text-slate-700">
                    {l.startDate} → {l.endDate}
                  </td>
                  <td className="px-4 py-3">
                    <span
                      className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-semibold ${
                        l.status === 'Approved'
                          ? 'bg-emerald-100 text-emerald-800'
                          : l.status === 'Rejected'
                          ? 'bg-red-100 text-red-700'
                          : 'bg-amber-100 text-amber-800'
                      }`}
                    >
                      {l.status}
                    </span>
                  </td>
                  {user.isAdmin && (
                    <td className="px-4 py-3 text-right space-x-2 whitespace-nowrap">
                      {l.status === 'Pending' && (
                        <>
                          <button
                            type="button"
                            disabled={isPending}
                            onClick={() => setPendingReview({ leave: l, approve: true })}
                            className="rounded-md bg-emerald-600 px-2.5 py-1 text-xs font-semibold text-white hover:bg-emerald-700 cursor-pointer"
                          >
                            Approve
                          </button>
                          <button
                            type="button"
                            disabled={isPending}
                            onClick={() => setPendingReview({ leave: l, approve: false })}
                            className="rounded-md bg-red-600 px-2.5 py-1 text-xs font-semibold text-white hover:bg-red-700 cursor-pointer"
                          >
                            Reject
                          </button>
                        </>
                      )}
                    </td>
                  )}
                </tr>
              ))}
              {leaves.length === 0 && (
                <tr>
                  <td colSpan={user.isAdmin ? 5 : 4} className="px-4 py-8 text-center text-slate-500">
                    No leave requests yet.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </div>
      <ConfirmDialog
        open={Boolean(pendingReview)}
        title={pendingReview?.approve ? 'Confirm Approve Leave' : 'Confirm Reject Leave'}
        variant={pendingReview?.approve ? 'primary' : 'danger'}
        yesLabel="Yes"
        noLabel="No"
        isPending={isPending}
        onYes={() => {
          if (pendingReview) {
            handleReview(pendingReview.leave.id, pendingReview.approve);
          }
        }}
        onNo={() => setPendingReview(null)}
        message={
          pendingReview ? (
            <>
              ต้องการ{' '}
              <strong>{pendingReview.approve ? 'อนุมัติ (Approve)' : 'ปฏิเสธ (Reject)'}</strong>{' '}
              คำขอลาประเภท <strong>{pendingReview.leave.leaveType}</strong> ของ{' '}
              <strong>{pendingReview.leave.nurseName}</strong> วันที่{' '}
              <span className="font-mono">
                {pendingReview.leave.startDate} → {pendingReview.leave.endDate}
              </span>{' '}
              ใช่หรือไม่?
            </>
          ) : null
        }
      />
    </div>
  );
}
