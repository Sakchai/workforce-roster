'use client';

interface ConfirmDialogProps {
  open: boolean;
  title: string;
  message: React.ReactNode;
  variant?: 'danger' | 'warning' | 'primary';
  yesLabel?: string;
  noLabel?: string;
  isPending?: boolean;
  onYes: () => void;
  onNo: () => void;
  extraContent?: React.ReactNode;
}

export function ConfirmDialog({
  open,
  title,
  message,
  variant = 'primary',
  yesLabel = 'Yes',
  noLabel = 'No',
  isPending = false,
  onYes,
  onNo,
  extraContent,
}: ConfirmDialogProps) {
  if (!open) return null;

  const titleColor =
    variant === 'danger'
      ? 'text-red-700'
      : variant === 'warning'
      ? 'text-orange-700'
      : 'text-slate-900';

  const yesButtonColor =
    variant === 'danger'
      ? 'bg-red-600 hover:bg-red-700'
      : variant === 'warning'
      ? 'bg-orange-600 hover:bg-orange-700'
      : 'bg-blue-600 hover:bg-blue-700';

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4">
      <div className="w-full max-w-md rounded-xl bg-white p-6 shadow-xl space-y-4">
        <h3 className={`text-base font-bold ${titleColor}`}>{title}</h3>
        <div className="text-sm text-slate-600 leading-relaxed">{message}</div>
        {extraContent}
        <div className="flex justify-end gap-2 pt-2 border-t border-slate-100">
          <button
            type="button"
            disabled={isPending}
            onClick={onNo}
            className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-50 cursor-pointer"
          >
            {noLabel}
          </button>
          <button
            type="button"
            disabled={isPending}
            onClick={onYes}
            className={`rounded-lg px-4 py-2 text-sm font-semibold text-white disabled:opacity-50 cursor-pointer ${yesButtonColor}`}
          >
            {isPending ? 'Processing...' : yesLabel}
          </button>
        </div>
      </div>
    </div>
  );
}
