import { useEffect, useState } from 'react';
import { CalendarClock, Play, Trash2, CheckCircle2, AlertTriangle, XCircle } from 'lucide-react';
import { api } from '../api/client';
import type { DiscoveryQueueItem, DiscoveryRun } from '../types';

interface Props {
  nextSlotIst: string;
  nextRunUtc: string | null;
  todayCount: number;
  dailyTarget: number;
  onRunFinished: () => void;
  onToast: (message: string, type?: 'success' | 'error') => void;
}

export function DiscoveryRunsView({ nextSlotIst, nextRunUtc, todayCount, dailyTarget, onRunFinished, onToast }: Props) {
  const [runs, setRuns] = useState<DiscoveryRun[]>([]);
  const [queue, setQueue] = useState<DiscoveryQueueItem[]>([]);
  const [running, setRunning] = useState(false);

  const loadData = async () => {
    try {
      const [r, q] = await Promise.all([api.getRuns(30), api.getQueue()]);
      setRuns(r);
      setQueue(q);
    } catch {
      onToast('Failed to load scheduler logs.', 'error');
    }
  };

  useEffect(() => {
    loadData();
  }, []);

  const handleRunNow = async () => {
    try {
      setRunning(true);
      const run = await api.triggerDiscoveryRun();
      onToast(run.summary);
      await loadData();
      onRunFinished();
    } catch (e) {
      onToast(e instanceof Error ? e.message : 'Discovery run failed.', 'error');
    } finally {
      setRunning(false);
    }
  };

  const handleDeleteQueueItem = async (id: string) => {
    try {
      await api.deleteQueueItem(id);
      setQueue((prev) => prev.filter((item) => item.id !== id));
      onToast('Queue item removed.');
    } catch {
      onToast('Failed to remove queue item.', 'error');
    }
  };

  const runIcon = (status: DiscoveryRun['status']) => {
    if (status === 'Completed') return <CheckCircle2 className="h-4 w-4 text-emerald-600" />;
    if (status === 'CompletedWithWarnings') return <AlertTriangle className="h-4 w-4 text-amber-500" />;
    return <XCircle className="h-4 w-4 text-rose-600" />;
  };

  return (
    <div className="space-y-6">
      {/* Schedule Overview */}
      <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
        <div className="flex flex-col gap-4 md:flex-row md:items-center md:justify-between">
          <div>
            <h2 className="flex items-center gap-2 text-base font-bold text-slate-900">
              <CalendarClock className="h-5 w-5 text-linkedin-500" />
              Daily Discovery Schedule (IST)
            </h2>
            <p className="mt-1 text-xs text-slate-600">
              Automatic runs trigger at <strong>08:00 AM IST</strong>, <strong>01:30 PM IST</strong>, and <strong>06:00 PM IST</strong>.
              Daily verified cap: <strong>{todayCount}/{dailyTarget}</strong> unique LinkedIn leads today.
            </p>
            <div className="mt-3 flex flex-wrap gap-2 text-xs">
              <span className="rounded-full bg-slate-100 px-3 py-1 font-medium text-slate-700">08:00 IST</span>
              <span className="rounded-full bg-slate-100 px-3 py-1 font-medium text-slate-700">13:30 IST</span>
              <span className="rounded-full bg-slate-100 px-3 py-1 font-medium text-slate-700">18:00 IST</span>
              <span className="rounded-full bg-linkedin-50 px-3 py-1 font-semibold text-linkedin-700 border border-linkedin-100">
                Next: {nextSlotIst}{nextRunUtc ? ` (${new Date(nextRunUtc).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })})` : ''}
              </span>
            </div>
          </div>
          <button
            onClick={handleRunNow}
            disabled={running}
            className="inline-flex shrink-0 items-center justify-center gap-2 rounded-lg bg-linkedin-500 px-5 py-2.5 text-sm font-semibold text-white hover:bg-linkedin-600 disabled:opacity-50"
          >
            <Play className="h-4 w-4" />
            {running ? 'Running Discovery...' : 'Run Discovery Now'}
          </button>
        </div>
      </div>

      {/* Run History */}
      <div className="rounded-xl border border-slate-200 bg-white shadow-sm overflow-hidden">
        <div className="border-b border-slate-200 px-5 py-3.5">
          <h3 className="text-sm font-bold text-slate-900">Discovery Run History</h3>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead className="bg-slate-50 text-slate-500 uppercase tracking-wide">
              <tr>
                <th className="px-4 py-2.5">Status</th>
                <th className="px-4 py-2.5">Trigger / Slot</th>
                <th className="px-4 py-2.5">Started</th>
                <th className="px-4 py-2.5 text-right">Inspected</th>
                <th className="px-4 py-2.5 text-right">Qualified</th>
                <th className="px-4 py-2.5 text-right">Duplicates</th>
                <th className="px-4 py-2.5">Summary</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {runs.length === 0 ? (
                <tr>
                  <td colSpan={7} className="px-4 py-8 text-center text-slate-400">
                    No discovery runs recorded yet. Click "Run Discovery Now" or add LinkedIn items to get started.
                  </td>
                </tr>
              ) : (
                runs.map((r) => (
                  <tr key={r.id} className="hover:bg-slate-50">
                    <td className="px-4 py-3">{runIcon(r.status)}</td>
                    <td className="px-4 py-3 font-medium text-slate-800">{r.triggerType} ({r.scheduledSlotIst})</td>
                    <td className="px-4 py-3 text-slate-500">{new Date(r.startedAtUtc).toLocaleString()}</td>
                    <td className="px-4 py-3 text-right font-medium">{r.itemsInspected}</td>
                    <td className="px-4 py-3 text-right font-semibold text-emerald-700">{r.leadsQualified}</td>
                    <td className="px-4 py-3 text-right text-amber-700">{r.duplicatesSkipped}</td>
                    <td className="px-4 py-3 max-w-md text-slate-600">{r.summary}</td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Discovery Queue */}
      <div className="rounded-xl border border-slate-200 bg-white shadow-sm overflow-hidden">
        <div className="flex items-center justify-between border-b border-slate-200 px-5 py-3.5">
          <h3 className="text-sm font-bold text-slate-900">LinkedIn Intake Queue ({queue.length})</h3>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead className="bg-slate-50 text-slate-500 uppercase tracking-wide">
              <tr>
                <th className="px-4 py-2.5">Status</th>
                <th className="px-4 py-2.5">LinkedIn URL</th>
                <th className="px-4 py-2.5">Type</th>
                <th className="px-4 py-2.5">Outcome</th>
                <th className="px-4 py-2.5 text-right">Action</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {queue.length === 0 ? (
                <tr>
                  <td colSpan={5} className="px-4 py-8 text-center text-slate-400">
                    Queue is empty. Add LinkedIn posts, profiles, or company pages from the Intake modal.
                  </td>
                </tr>
              ) : (
                queue.map((q) => (
                  <tr key={q.id} className="hover:bg-slate-50">
                    <td className="px-4 py-2.5 font-semibold text-slate-700">{q.status}</td>
                    <td className="px-4 py-2.5 max-w-xs truncate text-linkedin-600">{q.canonicalUrl}</td>
                    <td className="px-4 py-2.5 text-slate-600">{q.urlType}</td>
                    <td className="px-4 py-2.5 max-w-sm text-slate-600">{q.outcomeMessage ?? 'Pending next run'}</td>
                    <td className="px-4 py-2.5 text-right">
                      <button
                        onClick={() => handleDeleteQueueItem(q.id)}
                        className="rounded p-1 text-slate-400 hover:bg-rose-50 hover:text-rose-600"
                        title="Remove queue item"
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </button>
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
