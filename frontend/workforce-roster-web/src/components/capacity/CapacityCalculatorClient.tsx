'use client';

import { useState, useTransition } from 'react';
import { getCapacityReportAction } from '@/actions/capacity.actions';
import type { CapacityReportDto } from '@/types/roster';

export function CapacityCalculatorClient({
  initialReport,
}: {
  initialReport: CapacityReportDto;
}) {
  const [report, setReport] = useState<CapacityReportDto>(initialReport);
  const [shiftsPerDay, setShiftsPerDay] = useState(initialReport.shiftsPerDay);
  const [workingDays, setWorkingDays] = useState(initialReport.workingDaysPerMonthPerNurse);
  const [daysInMonth, setDaysInMonth] = useState(initialReport.daysInMonth);
  const [leaveBuffer, setLeaveBuffer] = useState(initialReport.leaveBufferPercent);
  const [error, setError] = useState<string | null>(null);
  const [isPending, startTransition] = useTransition();

  function recalculate() {
    setError(null);
    startTransition(async () => {
      const res = await getCapacityReportAction({
        shiftsPerDay,
        workingDaysPerMonth: workingDays,
        daysInMonth,
        leaveBufferPercent: leaveBuffer,
      });
      if (!res.ok || !res.data) {
        setError(res.message ?? 'Failed to calculate capacity.');
        return;
      }
      setReport(res.data);
    });
  }

  return (
    <div className="space-y-6">
      <div className="rounded-xl border border-slate-200 bg-white p-5">
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          <div>
            <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
              Shifts / Day
            </label>
            <select
              value={shiftsPerDay}
              onChange={(e) => setShiftsPerDay(Number(e.target.value))}
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            >
              <option value={3}>3 Shifts (8h: DAY 07-15 / EVE 15-23 / NGT 23-07)</option>
              <option value={2}>2 Shifts (12h: D12 / N12)</option>
            </select>
          </div>

          <div>
            <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
              Days in Month
            </label>
            <input
              type="number"
              min={28}
              max={31}
              value={daysInMonth}
              onChange={(e) => setDaysInMonth(Number(e.target.value))}
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            />
          </div>

          <div>
            <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
              Working Days / Nurse / Month
            </label>
            <input
              type="number"
              min={10}
              max={26}
              value={workingDays}
              onChange={(e) => setWorkingDays(Number(e.target.value))}
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            />
          </div>

          <div>
            <label className="block text-xs font-semibold uppercase text-slate-500 mb-1">
              Leave Buffer: <span className="text-blue-600">{leaveBuffer}%</span>
            </label>
            <input
              type="range"
              min={0}
              max={40}
              step={1}
              value={leaveBuffer}
              onChange={(e) => setLeaveBuffer(Number(e.target.value))}
              className="w-full mt-2 accent-blue-600"
            />
          </div>
        </div>

        <div className="mt-4 flex items-center justify-between gap-4">
          <div className="text-xs text-slate-500">
            Required per shift: <strong>{report.totalRequiredPerShift} staff</strong> (8 RN incl. ≥1 Shift Lead 10+y + 2 NA; Head Nurse 01 management-only)
          </div>
          <button
            type="button"
            onClick={recalculate}
            disabled={isPending}
            className="rounded-lg bg-blue-600 px-4 py-2 text-sm font-semibold text-white hover:bg-blue-700 disabled:opacity-50 cursor-pointer"
          >
            {isPending ? 'Calculating...' : 'Recalculate Capacity'}
          </button>
        </div>

        {error && (
          <div className="mt-3 rounded-lg border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-700">
            {error}
          </div>
        )}
      </div>

      <div
        className={`rounded-xl border px-4 py-3 text-sm font-medium ${
          report.isOverallSufficient
            ? 'border-emerald-200 bg-emerald-50 text-emerald-800'
            : 'border-red-200 bg-red-50 text-red-800'
        }`}
      >
        {report.isOverallSufficient
          ? 'Current staffing meets minimum ward headcount requirements (8 RN incl. 10+y Shift Lead + 2 NA per shift).'
          : 'Staffing deficit detected! Current headcount is below the minimum required for shift coverage.'}
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
        {report.roles.map((r) => (
          <div key={r.role} className="rounded-xl border border-slate-200 bg-white p-5 space-y-3">
            <div className="flex items-center justify-between">
              <h3 className="font-semibold text-slate-900">{r.role}</h3>
              <span
                className={`rounded-full px-2.5 py-0.5 text-xs font-semibold ${
                  r.isSufficient
                    ? 'bg-emerald-100 text-emerald-800'
                    : 'bg-red-100 text-red-700'
                }`}
              >
                {r.isSufficient ? 'Sufficient' : `Short -${r.deficitAgainstMinimum}`}
              </span>
            </div>

            <div className="text-xs text-slate-500">
              {r.requiredPerShift} per shift × {r.shiftsPerDay} shifts/day ={' '}
              <strong>{r.dailySlotsRequired} daily slots</strong>
            </div>

            <div className="grid grid-cols-3 gap-2 pt-2 border-t border-slate-100 text-center">
              <div className="rounded-lg bg-slate-50 p-2">
                <div className="text-[11px] text-slate-500">Current</div>
                <div className="text-xl font-bold text-slate-900">{r.currentHeadcount}</div>
              </div>
              <div className="rounded-lg bg-blue-50 p-2">
                <div className="text-[11px] text-blue-600">Minimum</div>
                <div className="text-xl font-bold text-blue-700">{r.minimumHeadcount}</div>
              </div>
              <div className="rounded-lg bg-amber-50 p-2">
                <div className="text-[11px] text-amber-700">Recommended</div>
                <div className="text-xl font-bold text-amber-800">{r.recommendedHeadcount}</div>
              </div>
            </div>

            {r.deficitAgainstRecommended > 0 && (
              <p className="text-xs text-amber-700">
                Need +{r.deficitAgainstRecommended} more to cover {report.leaveBufferPercent}% leave buffer.
              </p>
            )}
          </div>
        ))}
      </div>
    </div>
  );
}
