import { useState } from 'react';
import { CheckCircle2, Plus, ShieldAlert, ShieldCheck, Upload, X } from 'lucide-react';
import { api } from '../api/client';
import type { IntakeItemResult, UrlValidationResult } from '../types';

interface Props {
  open: boolean;
  onClose: () => void;
  onCompleted: () => void;
  onToast: (message: string, type?: 'success' | 'error') => void;
}

export function IntakeModal({ open, onClose, onCompleted, onToast }: Props) {
  const [mode, setMode] = useState<'single' | 'bulk'>('single');
  const [linkedInUrl, setLinkedInUrl] = useState('');
  const [personName, setPersonName] = useState('');
  const [jobTitle, setJobTitle] = useState('');
  const [companyName, setCompanyName] = useState('');
  const [country, setCountry] = useState('');
  const [linkedInCompanyUrl, setLinkedInCompanyUrl] = useState('');
  const [linkedInPostUrl, setLinkedInPostUrl] = useState('');
  const [rawContent, setRawContent] = useState('');
  const [activityDate, setActivityDate] = useState('');
  const [processNow, setProcessNow] = useState(true);
  const [bulkText, setBulkText] = useState('');
  const [validation, setValidation] = useState<UrlValidationResult | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [results, setResults] = useState<IntakeItemResult[]>([]);

  if (!open) return null;

  const checkUrl = async (url: string) => {
    setLinkedInUrl(url);
    if (!url.trim()) {
      setValidation(null);
      return;
    }
    try {
      const res = await api.validateUrl(url);
      setValidation(res);
    } catch {
      // ignore transient errors while typing
    }
  };

  const resetForm = () => {
    setLinkedInUrl('');
    setPersonName('');
    setJobTitle('');
    setCompanyName('');
    setCountry('');
    setLinkedInCompanyUrl('');
    setLinkedInPostUrl('');
    setRawContent('');
    setActivityDate('');
    setBulkText('');
    setValidation(null);
  };

  const handleSubmitSingle = async (e: React.FormEvent) => {
    e.preventDefault();
    setSubmitting(true);
    setResults([]);
    try {
      const res = await api.intakeSingle({
        linkedInUrl,
        personName: personName || undefined,
        jobTitle: jobTitle || undefined,
        companyName: companyName || undefined,
        country: country || undefined,
        linkedInCompanyUrl: linkedInCompanyUrl || undefined,
        linkedInPostUrl: linkedInPostUrl || undefined,
        rawContent: rawContent || undefined,
        activityDateUtc: activityDate ? new Date(activityDate).toISOString() : undefined,
        processImmediately: processNow,
      });
      setResults([res]);
      if (res.accepted) {
        onToast(res.message);
        onCompleted();
        if (res.isQualified) resetForm();
      } else {
        onToast(res.message, 'error');
      }
    } catch (err) {
      onToast(err instanceof Error ? err.message : 'Intake failed.', 'error');
    } finally {
      setSubmitting(false);
    }
  };

  const handleSubmitBulk = async (e: React.FormEvent) => {
    e.preventDefault();
    const lines = bulkText
      .split(/\r?\n/)
      .map((l) => l.trim())
      .filter(Boolean);

    if (lines.length === 0) {
      onToast('Paste at least one LinkedIn URL.', 'error');
      return;
    }

    // Format per line: URL | Name | Title | Company | Country | Post snippet (only URL is mandatory)
    const items = lines.map((line) => {
      const parts = line.split('|').map((p) => p.trim());
      return {
        linkedInUrl: parts[0],
        personName: parts[1] || undefined,
        jobTitle: parts[2] || undefined,
        companyName: parts[3] || undefined,
        country: parts[4] || undefined,
        rawContent: parts[5] || undefined,
        processImmediately: processNow,
      };
    });

    setSubmitting(true);
    setResults([]);
    try {
      const res = await api.intakeBulk(items, processNow);
      setResults(res);
      const qualifiedCount = res.filter((r) => r.isQualified).length;
      const rejectedCount = res.filter((r) => !r.accepted || (!r.isQualified && !r.isDuplicate && processNow)).length;
      onToast(`Processed ${res.length} item(s): ${qualifiedCount} qualified, ${rejectedCount} rejected/disqualified.`);
      onCompleted();
    } catch (err) {
      onToast(err instanceof Error ? err.message : 'Bulk import failed.', 'error');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4 backdrop-blur-[1px]">
      <div className="flex max-h-[90vh] w-full max-w-2xl flex-col rounded-2xl bg-white shadow-2xl">
        <div className="flex items-center justify-between border-b border-slate-200 px-6 py-4">
          <div>
            <h2 className="text-lg font-bold text-slate-900">Add LinkedIn-Only Lead</h2>
            <p className="text-xs text-slate-500">Only verifiable linkedin.com profile, company, or post URLs are accepted.</p>
          </div>
          <button onClick={onClose} className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-700">
            <X className="h-5 w-5" />
          </button>
        </div>

        <div className="flex border-b border-slate-200 px-6">
          <button
            onClick={() => { setMode('single'); setResults([]); }}
            className={`mr-6 flex items-center gap-1.5 border-b-2 py-3 text-sm font-semibold ${
              mode === 'single' ? 'border-linkedin-500 text-linkedin-600' : 'border-transparent text-slate-500 hover:text-slate-700'
            }`}
          >
            <Plus className="h-4 w-4" /> Single Lead / Post
          </button>
          <button
            onClick={() => { setMode('bulk'); setResults([]); }}
            className={`flex items-center gap-1.5 border-b-2 py-3 text-sm font-semibold ${
              mode === 'bulk' ? 'border-linkedin-500 text-linkedin-600' : 'border-transparent text-slate-500 hover:text-slate-700'
            }`}
          >
            <Upload className="h-4 w-4" /> Bulk LinkedIn URL Import
          </button>
        </div>

        <div className="scrollbar-thin flex-1 overflow-y-auto px-6 py-5">
          {mode === 'single' ? (
            <form onSubmit={handleSubmitSingle} className="space-y-4">
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700">
                  LinkedIn URL (Profile / Company / Post) <span className="text-rose-500">*</span>
                </label>
                <input
                  type="text"
                  required
                  value={linkedInUrl}
                  onChange={(e) => checkUrl(e.target.value)}
                  placeholder="https://www.linkedin.com/posts/... or /in/... or /company/..."
                  className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none focus:ring-2 focus:ring-linkedin-500/20"
                />
                {validation && (
                  <div className={`mt-1.5 flex items-center gap-1.5 text-xs ${validation.isValid ? 'text-emerald-700' : 'text-rose-600'}`}>
                    {validation.isValid ? (
                      <>
                        <ShieldCheck className="h-3.5 w-3.5" />
                        <span>Valid LinkedIn {validation.urlType} URL: <code className="text-[11px]">{validation.canonicalUrl}</code></span>
                      </>
                    ) : (
                      <>
                        <ShieldAlert className="h-3.5 w-3.5 shrink-0" />
                        <span>{validation.errorMessage}</span>
                      </>
                    )}
                  </div>
                )}
              </div>

              <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                <div>
                  <label className="mb-1 block text-xs font-medium text-slate-700">Person Name (optional)</label>
                  <input
                    type="text"
                    value={personName}
                    onChange={(e) => setPersonName(e.target.value)}
                    placeholder="Leave blank if unverified"
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-medium text-slate-700">Job Title (optional)</label>
                  <input
                    type="text"
                    value={jobTitle}
                    onChange={(e) => setJobTitle(e.target.value)}
                    placeholder="e.g., Founder & CTO"
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-medium text-slate-700">Company Name (optional)</label>
                  <input
                    type="text"
                    value={companyName}
                    onChange={(e) => setCompanyName(e.target.value)}
                    placeholder="e.g., Northstar Software"
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-medium text-slate-700">Country (optional)</label>
                  <input
                    type="text"
                    value={country}
                    onChange={(e) => setCountry(e.target.value)}
                    placeholder="USA, UK, Canada, UAE..."
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-medium text-slate-700">LinkedIn Company URL (optional)</label>
                  <input
                    type="text"
                    value={linkedInCompanyUrl}
                    onChange={(e) => setLinkedInCompanyUrl(e.target.value)}
                    placeholder="https://www.linkedin.com/company/..."
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-medium text-slate-700">LinkedIn Post URL (optional)</label>
                  <input
                    type="text"
                    value={linkedInPostUrl}
                    onChange={(e) => setLinkedInPostUrl(e.target.value)}
                    placeholder="https://www.linkedin.com/posts/..."
                    className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none"
                  />
                </div>
              </div>

              <div>
                <label className="mb-1 block text-xs font-medium text-slate-700">
                  Pasted LinkedIn Post / About Text (recommended for accurate AI scoring)
                </label>
                <textarea
                  rows={4}
                  value={rawContent}
                  onChange={(e) => setRawContent(e.target.value)}
                  placeholder="Paste the visible LinkedIn post text describing the .NET / ASP.NET Core / React / Angular / Azure project or hiring need. Never paste private credentials."
                  className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none focus:ring-2 focus:ring-linkedin-500/20"
                />
              </div>

              <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
                <div className="flex items-center gap-2">
                  <label className="text-xs font-medium text-slate-600">Post Date (optional):</label>
                  <input
                    type="date"
                    value={activityDate}
                    onChange={(e) => setActivityDate(e.target.value)}
                    className="rounded-lg border border-slate-300 px-2 py-1 text-xs focus:border-linkedin-500 focus:outline-none"
                  />
                </div>
                <label className="inline-flex cursor-pointer items-center gap-2 text-xs font-medium text-slate-700">
                  <input
                    type="checkbox"
                    checked={processNow}
                    onChange={(e) => setProcessNow(e.target.checked)}
                    className="h-4 w-4 rounded border-slate-300 text-linkedin-500"
                  />
                  Qualify & draft immediately (otherwise queue for next IST run)
                </label>
              </div>

              <button
                type="submit"
                disabled={submitting || (validation !== null && !validation.isValid)}
                className="w-full rounded-lg bg-linkedin-500 px-4 py-2.5 text-sm font-semibold text-white hover:bg-linkedin-600 disabled:opacity-50"
              >
                {submitting ? 'Validating & Analyzing...' : processNow ? 'Verify, Score & Generate Drafts' : 'Add to Scheduled Queue'}
              </button>
            </form>
          ) : (
            <form onSubmit={handleSubmitBulk} className="space-y-4">
              <div className="rounded-lg border border-slate-200 bg-slate-50 p-3 text-xs text-slate-600">
                Paste one LinkedIn item per line using pipe-separated columns (only URL is required):
                <code className="mt-1 block rounded bg-white p-2 text-[11px] text-slate-800 border border-slate-200">
                  https://www.linkedin.com/posts/... | Name | Title | Company | Country | Post text
                </code>
              </div>
              <textarea
                rows={7}
                value={bulkText}
                onChange={(e) => setBulkText(e.target.value)}
                placeholder="https://www.linkedin.com/in/example-cto | Jane Doe | CTO | Acme SaaS | UK | Looking for part-time .NET 8 and React contractor"
                className="w-full rounded-lg border border-slate-300 px-3 py-2 font-mono text-xs focus:border-linkedin-500 focus:outline-none focus:ring-2 focus:ring-linkedin-500/20"
              />
              <label className="inline-flex cursor-pointer items-center gap-2 text-xs font-medium text-slate-700">
                <input
                  type="checkbox"
                  checked={processNow}
                  onChange={(e) => setProcessNow(e.target.checked)}
                  className="h-4 w-4 rounded border-slate-300 text-linkedin-500"
                />
                Qualify all immediately (unchecked = save for scheduled 08:00 / 13:30 / 18:00 IST runs)
              </label>
              <button
                type="submit"
                disabled={submitting}
                className="w-full rounded-lg bg-linkedin-500 px-4 py-2.5 text-sm font-semibold text-white hover:bg-linkedin-600 disabled:opacity-50"
              >
                {submitting ? 'Processing Batch...' : 'Import & Validate LinkedIn Batch'}
              </button>
            </form>
          )}

          {results.length > 0 && (
            <div className="mt-5 space-y-2">
              <h3 className="text-xs font-semibold uppercase tracking-wide text-slate-500">Intake Results</h3>
              {results.map((r, i) => (
                <div
                  key={`${r.inputUrl}-${i}`}
                  className={`flex items-start gap-2.5 rounded-lg border p-3 text-xs ${
                    r.isQualified
                      ? 'border-emerald-200 bg-emerald-50 text-emerald-900'
                      : r.isDuplicate
                        ? 'border-amber-200 bg-amber-50 text-amber-900'
                        : 'border-rose-200 bg-rose-50 text-rose-900'
                  }`}
                >
                  {r.isQualified ? (
                    <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-emerald-600" />
                  ) : (
                    <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0" />
                  )}
                  <div className="min-w-0">
                    <div className="font-semibold">{r.status}</div>
                    <div className="truncate text-[11px] opacity-80">{r.inputUrl}</div>
                    <div className="mt-0.5">{r.message}</div>
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
