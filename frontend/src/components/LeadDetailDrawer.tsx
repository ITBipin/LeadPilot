import { useEffect, useState } from 'react';
import {
  AlertTriangle,
  Building2,
  Check,
  Copy,
  ExternalLink,
  FileText,
  History,
  MapPin,
  RefreshCw,
  RotateCcw,
  Save,
  ShieldCheck,
  Sparkles,
  Trash2,
  X,
} from 'lucide-react';
import { api } from '../api/client';
import {
  LEAD_STATUS_OPTIONS,
  getStatusBadgeClass,
  isVerifiedUrl,
  type Lead,
  type LeadStatus,
} from '../types';

interface Props {
  lead: Lead | null;
  onClose: () => void;
  onUpdated: (lead: Lead) => void;
  onDeleted: (id: string) => void;
  onToast: (message: string, type?: 'success' | 'error') => void;
}

export function LeadDetailDrawer({ lead, onClose, onUpdated, onDeleted, onToast }: Props) {
  const [connDraft, setConnDraft] = useState('');
  const [followDraft, setFollowDraft] = useState('');
  const [nextAction, setNextAction] = useState('');
  const [notes, setNotes] = useState('');
  const [statusNote, setStatusNote] = useState('');
  const [saving, setSaving] = useState(false);
  const [regenerating, setRegenerating] = useState(false);
  const [copiedKey, setCopiedKey] = useState<string | null>(null);

  useEffect(() => {
    if (lead) {
      setConnDraft(lead.connectionRequestDraft);
      setFollowDraft(lead.followUpMessageDraft);
      setNextAction(lead.recommendedNextAction);
      setNotes(lead.notes ?? '');
      setStatusNote('');
    }
  }, [lead]);

  if (!lead) return null;

  const copyText = async (text: string, key: string, label: string) => {
    if (!text || text === 'Not verified') {
      onToast(`${label} is not verified yet.`, 'error');
      return;
    }
    try {
      await navigator.clipboard.writeText(text);
      setCopiedKey(key);
      onToast(`${label} copied to clipboard.`);
      setTimeout(() => setCopiedKey(null), 1800);
    } catch {
      onToast('Clipboard access failed.', 'error');
    }
  };

  const handleStatusChange = async (newStatus: LeadStatus) => {
    try {
      setSaving(true);
      const updated = await api.updateLeadStatus(lead.id, newStatus, statusNote || undefined);
      setStatusNote('');
      onUpdated(updated);
      onToast(`Status updated to "${updated.statusLabel}".`);
    } catch (e) {
      onToast(e instanceof Error ? e.message : 'Status update failed.', 'error');
    } finally {
      setSaving(false);
    }
  };

  const handleSaveDrafts = async () => {
    try {
      setSaving(true);
      const updated = await api.updateLead(lead.id, {
        connectionRequestDraft: connDraft,
        followUpMessageDraft: followDraft,
        recommendedNextAction: nextAction,
        notes,
      });
      onUpdated(updated);
      onToast('Drafts and notes saved.');
    } catch (e) {
      onToast(e instanceof Error ? e.message : 'Save failed.', 'error');
    } finally {
      setSaving(false);
    }
  };

  const handleRegenerate = async () => {
    try {
      setRegenerating(true);
      const updated = await api.regenerateDrafts(lead.id);
      onUpdated(updated);
      onToast(`Drafts regenerated via ${updated.draftGenerator}.`);
    } catch (e) {
      onToast(e instanceof Error ? e.message : 'Regeneration failed.', 'error');
    } finally {
      setRegenerating(false);
    }
  };

  const handleFlagRediscovery = async () => {
    try {
      await api.flagRediscovery(lead.id);
      onUpdated({ ...lead, isFlaggedForRediscovery: true });
      onToast('Lead flagged for manual rediscovery on next intake.');
    } catch (e) {
      onToast(e instanceof Error ? e.message : 'Failed to flag lead.', 'error');
    }
  };

  const handleDelete = async () => {
    if (!confirm(`Delete lead "${lead.personName}"? This cannot be undone.`)) return;
    try {
      await api.deleteLead(lead.id);
      onDeleted(lead.id);
      onToast('Lead deleted.');
    } catch (e) {
      onToast(e instanceof Error ? e.message : 'Delete failed.', 'error');
    }
  };

  const scoreBar = (label: string, val: number, max: number) => (
    <div>
      <div className="mb-1 flex justify-between text-xs text-slate-600">
        <span>{label}</span>
        <span className="font-semibold text-slate-800">{val}/{max}</span>
      </div>
      <div className="h-1.5 w-full overflow-hidden rounded-full bg-slate-200">
        <div
          className="h-full rounded-full bg-linkedin-500 transition-all"
          style={{ width: `${Math.min(100, Math.round((val / max) * 100))}%` }}
        />
      </div>
    </div>
  );

  const primaryUrl = isVerifiedUrl(lead.linkedInProfileUrl)
    ? lead.linkedInProfileUrl
    : isVerifiedUrl(lead.linkedInPostUrl)
      ? lead.linkedInPostUrl
      : isVerifiedUrl(lead.linkedInCompanyUrl)
        ? lead.linkedInCompanyUrl
        : '';

  return (
    <div className="fixed inset-0 z-50 flex justify-end bg-slate-900/40 backdrop-blur-[1px]">
      <div className="flex h-full w-full max-w-2xl flex-col bg-white shadow-2xl">
        {/* Header */}
        <div className="flex items-start justify-between border-b border-slate-200 px-6 py-4">
          <div className="min-w-0 pr-4">
            <div className="flex flex-wrap items-center gap-2">
              <h2 className="truncate text-lg font-bold text-slate-900">{lead.personName}</h2>
              <span className={`rounded-full border px-2.5 py-0.5 text-xs font-semibold ${getStatusBadgeClass(lead.status)}`}>
                {lead.statusLabel}
              </span>
              <span className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${
                lead.leadScore >= 8
                  ? 'bg-emerald-100 text-emerald-800'
                  : lead.leadScore >= 6
                    ? 'bg-amber-100 text-amber-800'
                    : 'bg-slate-100 text-slate-700'
              }`}>
                {lead.leadScore}/10
              </span>
              {lead.isDuplicateCompany && (
                <span className="inline-flex items-center gap-1 rounded-full bg-amber-50 px-2 py-0.5 text-[11px] font-medium text-amber-700 border border-amber-200">
                  <AlertTriangle className="h-3 w-3" /> Duplicate company
                </span>
              )}
            </div>
            <p className="mt-1 text-sm text-slate-600">{lead.jobTitle}</p>
            <div className="mt-1.5 flex flex-wrap items-center gap-3 text-xs text-slate-500">
              <span className="inline-flex items-center gap-1"><Building2 className="h-3.5 w-3.5" /> {lead.companyName}</span>
              <span className="inline-flex items-center gap-1"><MapPin className="h-3.5 w-3.5" /> {lead.country}</span>
              <span className="inline-flex items-center gap-1 text-linkedin-600"><ShieldCheck className="h-3.5 w-3.5" /> LinkedIn Verified Source</span>
            </div>
          </div>
          <button
            onClick={onClose}
            className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-700"
            aria-label="Close details"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        {/* Body */}
        <div className="scrollbar-thin flex-1 space-y-6 overflow-y-auto px-6 py-5">
          {/* Manual action disclaimer */}
          <div className="flex items-start gap-2.5 rounded-lg border border-sky-200 bg-sky-50 px-3.5 py-2.5 text-xs text-sky-900">
            <ShieldCheck className="mt-0.5 h-4 w-4 shrink-0 text-sky-600" />
            <div>
              <strong>Human-in-the-Loop Mode:</strong> Messages below are drafts only. LeadPilot never sends requests, messages, likes, or comments automatically.
            </div>
          </div>

          {/* LinkedIn Quick Links */}
          <div className="grid grid-cols-1 gap-2 sm:grid-cols-3">
            <button
              onClick={() => copyText(primaryUrl, 'url', 'LinkedIn URL')}
              className="inline-flex items-center justify-center gap-1.5 rounded-lg border border-slate-200 bg-white px-3 py-2 text-xs font-medium text-slate-700 hover:bg-slate-50"
            >
              {copiedKey === 'url' ? <Check className="h-3.5 w-3.5 text-emerald-600" /> : <Copy className="h-3.5 w-3.5" />}
              Copy LinkedIn URL
            </button>
            {isVerifiedUrl(lead.linkedInProfileUrl) ? (
              <a
                href={lead.linkedInProfileUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="inline-flex items-center justify-center gap-1.5 rounded-lg bg-linkedin-500 px-3 py-2 text-xs font-semibold text-white hover:bg-linkedin-600"
              >
                <ExternalLink className="h-3.5 w-3.5" /> Open Profile
              </a>
            ) : (
              <span className="inline-flex items-center justify-center rounded-lg border border-dashed border-slate-200 px-3 py-2 text-xs text-slate-400">
                Profile: Not verified
              </span>
            )}
            {isVerifiedUrl(lead.linkedInPostUrl) ? (
              <a
                href={lead.linkedInPostUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="inline-flex items-center justify-center gap-1.5 rounded-lg border border-linkedin-500/40 bg-linkedin-50 px-3 py-2 text-xs font-semibold text-linkedin-700 hover:bg-linkedin-100"
              >
                <FileText className="h-3.5 w-3.5" /> Open Post
              </a>
            ) : isVerifiedUrl(lead.linkedInCompanyUrl) ? (
              <a
                href={lead.linkedInCompanyUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="inline-flex items-center justify-center gap-1.5 rounded-lg border border-linkedin-500/40 bg-linkedin-50 px-3 py-2 text-xs font-semibold text-linkedin-700 hover:bg-linkedin-100"
              >
                <Building2 className="h-3.5 w-3.5" /> Open Company
              </a>
            ) : (
              <span className="inline-flex items-center justify-center rounded-lg border border-dashed border-slate-200 px-3 py-2 text-xs text-slate-400">
                Post: Not verified
              </span>
            )}
          </div>

          {/* Manual Status Update */}
          <div className="rounded-xl border border-slate-200 bg-slate-50/70 p-4">
            <label className="text-xs font-semibold uppercase tracking-wide text-slate-500">
              Manual Pipeline Status
            </label>
            <div className="mt-2 flex flex-col gap-2 sm:flex-row">
              <select
                value={lead.status}
                onChange={(e) => handleStatusChange(e.target.value as LeadStatus)}
                disabled={saving}
                className="flex-1 rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm font-medium text-slate-800 focus:border-linkedin-500 focus:outline-none focus:ring-2 focus:ring-linkedin-500/20"
              >
                {LEAD_STATUS_OPTIONS.map((opt) => (
                  <option key={opt.value} value={opt.value}>{opt.label}</option>
                ))}
              </select>
              <button
                onClick={() => handleStatusChange('Approved')}
                disabled={saving || lead.status === 'Approved'}
                className="rounded-lg bg-indigo-600 px-4 py-2 text-xs font-semibold text-white hover:bg-indigo-700 disabled:opacity-50"
              >
                Approve Lead
              </button>
            </div>
            <input
              type="text"
              value={statusNote}
              onChange={(e) => setStatusNote(e.target.value)}
              placeholder="Optional note recorded when changing status (e.g., 'Sent request manually on LinkedIn')"
              className="mt-2 w-full rounded-lg border border-slate-200 bg-white px-3 py-1.5 text-xs text-slate-700 placeholder:text-slate-400 focus:border-linkedin-500 focus:outline-none"
            />
          </div>

          {/* Evidence & Tech Requirements */}
          <div className="grid grid-cols-1 gap-4">
            <div className="rounded-xl border border-slate-200 p-4">
              <h3 className="text-xs font-semibold uppercase tracking-wide text-slate-500">
                Relevant .NET Technology Requirements
              </h3>
              <div className="mt-2 flex flex-wrap gap-1.5">
                {lead.technologyRequirements === 'Not verified' ? (
                  <span className="text-xs text-slate-500">Not verified</span>
                ) : (
                  lead.technologyRequirements.split(',').map((t) => (
                    <span
                      key={t.trim()}
                      className="rounded-md bg-linkedin-50 px-2 py-0.5 text-xs font-medium text-linkedin-700 border border-linkedin-100"
                    >
                      {t.trim()}
                    </span>
                  ))
                )}
              </div>
              <h3 className="mt-4 text-xs font-semibold uppercase tracking-wide text-slate-500">
                Evidence Explaining Need
              </h3>
              <p className="mt-1.5 whitespace-pre-wrap text-sm leading-relaxed text-slate-700">{lead.evidence}</p>
            </div>

            {/* Score Breakdown */}
            <div className="rounded-xl border border-slate-200 p-4">
              <div className="flex items-center justify-between">
                <h3 className="text-xs font-semibold uppercase tracking-wide text-slate-500">
                  Qualification Score Breakdown
                </h3>
                <span className="text-xs font-bold text-slate-900">
                  {lead.scoreBreakdown.totalOutOf100}/100 ({lead.leadScore}/10)
                </span>
              </div>
              <div className="mt-3 grid grid-cols-1 gap-2.5 sm:grid-cols-2">
                {scoreBar('Tech Relevance', lead.scoreBreakdown.relevanceScore, 25)}
                {scoreBar('Dev Requirements Evidence', lead.scoreBreakdown.requirementsEvidenceScore, 25)}
                {scoreBar('Part-time / Contract Fit', lead.scoreBreakdown.collaborationFitScore, 15)}
                {scoreBar('Company Relevance', lead.scoreBreakdown.companyRelevanceScore, 15)}
                {scoreBar('Decision-Maker Access', lead.scoreBreakdown.decisionMakerScore, 10)}
                {scoreBar('LinkedIn Activity Recency', lead.scoreBreakdown.activityRecencyScore, 10)}
              </div>
            </div>
          </div>

          {/* AI Message Drafts */}
          <div className="space-y-4 rounded-xl border border-slate-200 p-4">
            <div className="flex items-center justify-between">
              <div>
                <h3 className="text-sm font-semibold text-slate-900 flex items-center gap-1.5">
                  <Sparkles className="h-4 w-4 text-linkedin-500" /> Personalized Message Drafts
                </h3>
                <p className="text-[11px] text-slate-500">Generated via: {lead.draftGenerator}</p>
              </div>
              <button
                onClick={handleRegenerate}
                disabled={regenerating}
                className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200 px-3 py-1.5 text-xs font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-50"
              >
                <RefreshCw className={`h-3.5 w-3.5 ${regenerating ? 'animate-spin' : ''}`} />
                Regenerate
              </button>
            </div>

            <div>
              <div className="mb-1 flex items-center justify-between">
                <label className="text-xs font-semibold text-slate-700">Connection Request Draft</label>
                <div className="flex items-center gap-2">
                  <span className={`text-[11px] font-semibold ${connDraft.length > 300 ? 'text-rose-600' : 'text-slate-500'}`}>
                    {connDraft.length}/300
                  </span>
                  <button
                    onClick={() => copyText(connDraft, 'conn', 'Connection message')}
                    className="inline-flex items-center gap-1 rounded border border-slate-200 px-2 py-0.5 text-[11px] font-medium text-slate-700 hover:bg-slate-100"
                  >
                    {copiedKey === 'conn' ? <Check className="h-3 w-3 text-emerald-600" /> : <Copy className="h-3 w-3" />}
                    Copy
                  </button>
                </div>
              </div>
              <textarea
                rows={3}
                maxLength={300}
                value={connDraft}
                onChange={(e) => setConnDraft(e.target.value)}
                className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm text-slate-800 focus:border-linkedin-500 focus:outline-none focus:ring-2 focus:ring-linkedin-500/20"
              />
            </div>

            <div>
              <div className="mb-1 flex items-center justify-between">
                <label className="text-xs font-semibold text-slate-700">Follow-up Message Draft</label>
                <button
                  onClick={() => copyText(followDraft, 'follow', 'Follow-up message')}
                  className="inline-flex items-center gap-1 rounded border border-slate-200 px-2 py-0.5 text-[11px] font-medium text-slate-700 hover:bg-slate-100"
                >
                  {copiedKey === 'follow' ? <Check className="h-3 w-3 text-emerald-600" /> : <Copy className="h-3 w-3" />}
                  Copy
                </button>
              </div>
              <textarea
                rows={7}
                value={followDraft}
                onChange={(e) => setFollowDraft(e.target.value)}
                className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm leading-relaxed text-slate-800 focus:border-linkedin-500 focus:outline-none focus:ring-2 focus:ring-linkedin-500/20"
              />
            </div>

            <div>
              <label className="mb-1 block text-xs font-semibold text-slate-700">Recommended Next Action</label>
              <input
                type="text"
                value={nextAction}
                onChange={(e) => setNextAction(e.target.value)}
                className="w-full rounded-lg border border-slate-300 px-3 py-2 text-xs text-slate-800 focus:border-linkedin-500 focus:outline-none"
              />
            </div>

            <div>
              <label className="mb-1 block text-xs font-semibold text-slate-700">Private Notes</label>
              <textarea
                rows={2}
                value={notes}
                onChange={(e) => setNotes(e.target.value)}
                placeholder="Track reply notes, rate expectations, call timing..."
                className="w-full rounded-lg border border-slate-300 px-3 py-2 text-xs text-slate-800 focus:border-linkedin-500 focus:outline-none"
              />
            </div>

            <button
              onClick={handleSaveDrafts}
              disabled={saving}
              className="inline-flex w-full items-center justify-center gap-2 rounded-lg bg-slate-900 px-4 py-2 text-sm font-semibold text-white hover:bg-slate-800 disabled:opacity-50"
            >
              <Save className="h-4 w-4" /> Save Drafts & Notes
            </button>
          </div>

          {/* All LinkedIn URLs */}
          <div className="rounded-xl border border-slate-200 p-4 text-xs space-y-1.5">
            <h3 className="font-semibold uppercase tracking-wide text-slate-500">Verifiable LinkedIn URLs</h3>
            <p className="truncate"><span className="font-medium text-slate-700">Profile:</span> {lead.linkedInProfileUrl}</p>
            <p className="truncate"><span className="font-medium text-slate-700">Company:</span> {lead.linkedInCompanyUrl}</p>
            <p className="truncate"><span className="font-medium text-slate-700">Post:</span> {lead.linkedInPostUrl}</p>
          </div>

          {/* Status History */}
          <div className="rounded-xl border border-slate-200 p-4">
            <h3 className="mb-3 flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wide text-slate-500">
              <History className="h-3.5 w-3.5" /> Status History
            </h3>
            <div className="space-y-2.5">
              {lead.statusHistory.length === 0 ? (
                <p className="text-xs text-slate-400">No history entries yet.</p>
              ) : (
                lead.statusHistory.map((h) => (
                  <div key={h.id} className="border-l-2 border-linkedin-500/40 pl-3 text-xs">
                    <div className="flex items-center justify-between gap-2">
                      <span className="font-semibold text-slate-800">{h.toStatusLabel}</span>
                      <span className="text-[11px] text-slate-400">
                        {new Date(h.changedAtUtc).toLocaleString()}
                      </span>
                    </div>
                    {h.note && <p className="mt-0.5 text-slate-600">{h.note}</p>}
                  </div>
                ))
              )}
            </div>
          </div>
        </div>

        {/* Footer actions */}
        <div className="flex items-center justify-between border-t border-slate-200 bg-slate-50 px-6 py-3">
          <button
            onClick={handleFlagRediscovery}
            className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 hover:bg-slate-100"
          >
            <RotateCcw className="h-3.5 w-3.5" />
            {lead.isFlaggedForRediscovery ? 'Flagged for Rediscovery' : 'Allow Rediscovery'}
          </button>
          <button
            onClick={handleDelete}
            className="inline-flex items-center gap-1.5 rounded-lg border border-rose-200 bg-white px-3 py-1.5 text-xs font-medium text-rose-700 hover:bg-rose-50"
          >
            <Trash2 className="h-3.5 w-3.5" /> Delete Lead
          </button>
        </div>
      </div>
    </div>
  );
}
