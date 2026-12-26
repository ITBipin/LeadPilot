import { useEffect, useState } from 'react';
import { ExternalLink, Search, ShieldCheck, Copy, Check } from 'lucide-react';
import { api } from '../api/client';
import type { LinkedInSearchTemplate } from '../types';

interface Props {
  onOpenIntake: () => void;
  onToast: (message: string, type?: 'success' | 'error') => void;
}

export function SearchLauncherView({ onOpenIntake, onToast }: Props) {
  const [templates, setTemplates] = useState<LinkedInSearchTemplate[]>([]);
  const [customQuery, setCustomQuery] = useState('(".NET 8" OR "ASP.NET Core") ("freelance" OR "part-time" OR "contract")');
  const [searchType, setSearchType] = useState<'content' | 'people' | 'companies'>('content');
  const [copiedId, setCopiedId] = useState<string | null>(null);

  useEffect(() => {
    api.getSearchTemplates()
      .then(setTemplates)
      .catch(() => onToast('Failed to load LinkedIn search templates.', 'error'));
  }, [onToast]);

  const customUrl = (() => {
    const encoded = encodeURIComponent(customQuery);
    if (searchType === 'people') return `https://www.linkedin.com/search/results/people/?keywords=${encoded}`;
    if (searchType === 'companies') return `https://www.linkedin.com/search/results/companies/?keywords=${encoded}`;
    return `https://www.linkedin.com/search/results/content/?keywords=${encoded}&sortBy=%22date_posted%22`;
  })();

  const copyQuery = async (text: string, id: string) => {
    await navigator.clipboard.writeText(text);
    setCopiedId(id);
    onToast('LinkedIn search query copied.');
    setTimeout(() => setCopiedId(null), 1500);
  };

  return (
    <div className="space-y-6">
      <div className="rounded-xl border border-sky-200 bg-sky-50 p-4 flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div className="flex items-start gap-3">
          <ShieldCheck className="mt-0.5 h-5 w-5 shrink-0 text-linkedin-600" />
          <div>
            <h2 className="text-sm font-bold text-slate-900">Compliant LinkedIn-Only Search Launcher</h2>
            <p className="mt-0.5 text-xs text-slate-700">
              Instead of scraping or bypassing LinkedIn controls, open targeted searches directly in your own LinkedIn session,
              then paste genuine posts or decision-maker profiles into LeadPilot for AI scoring, duplicate checks, and message drafts.
            </p>
          </div>
        </div>
        <button
          onClick={onOpenIntake}
          className="shrink-0 rounded-lg bg-linkedin-500 px-4 py-2 text-xs font-semibold text-white hover:bg-linkedin-600"
        >
          Paste Discovered Lead
        </button>
      </div>

      {/* Custom Builder */}
      <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
        <h3 className="text-sm font-bold text-slate-900 flex items-center gap-2">
          <Search className="h-4 w-4 text-linkedin-500" /> Custom LinkedIn Search Builder
        </h3>
        <div className="mt-3 flex flex-col gap-3 md:flex-row">
          <input
            type="text"
            value={customQuery}
            onChange={(e) => setCustomQuery(e.target.value)}
            className="flex-1 rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none focus:ring-2 focus:ring-linkedin-500/20"
            placeholder='(".NET" OR "C#") ("contract" OR "freelance")'
          />
          <select
            value={searchType}
            onChange={(e) => setSearchType(e.target.value as 'content' | 'people' | 'companies')}
            className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm font-medium focus:border-linkedin-500 focus:outline-none"
          >
            <option value="content">Posts (Latest)</option>
            <option value="people">People / Decision Makers</option>
            <option value="companies">Companies</option>
          </select>
          <a
            href={customUrl}
            target="_blank"
            rel="noopener noreferrer"
            className="inline-flex items-center justify-center gap-1.5 rounded-lg bg-linkedin-500 px-4 py-2 text-sm font-semibold text-white hover:bg-linkedin-600"
          >
            Open on LinkedIn <ExternalLink className="h-4 w-4" />
          </a>
        </div>
      </div>

      {/* Preset Templates */}
      <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
        {templates.map((tpl) => (
          <div
            key={tpl.id}
            className="flex flex-col justify-between rounded-xl border border-slate-200 bg-white p-5 shadow-sm transition hover:border-linkedin-500/40"
          >
            <div>
              <div className="flex items-center justify-between gap-2">
                <span className="rounded-full bg-linkedin-50 px-2.5 py-0.5 text-[11px] font-semibold text-linkedin-700 border border-linkedin-100">
                  {tpl.category}
                </span>
                <button
                  onClick={() => copyQuery(tpl.queryText, tpl.id)}
                  className="inline-flex items-center gap-1 text-[11px] font-medium text-slate-500 hover:text-slate-800"
                >
                  {copiedId === tpl.id ? <Check className="h-3.5 w-3.5 text-emerald-600" /> : <Copy className="h-3.5 w-3.5" />}
                  Copy Query
                </button>
              </div>
              <h3 className="mt-2.5 text-base font-bold text-slate-900">{tpl.title}</h3>
              <p className="mt-1 text-xs leading-relaxed text-slate-600">{tpl.description}</p>
              <code className="mt-3 block rounded-lg border border-slate-100 bg-slate-50 px-2.5 py-2 text-[11px] text-slate-700">
                {tpl.queryText}
              </code>
            </div>
            <div className="mt-4">
              <a
                href={tpl.linkedInSearchUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="inline-flex w-full items-center justify-center gap-1.5 rounded-lg border border-linkedin-500 bg-white px-3 py-2 text-xs font-semibold text-linkedin-600 hover:bg-linkedin-50"
              >
                Open LinkedIn Search <ExternalLink className="h-3.5 w-3.5" />
              </a>
            </div>
          </div>
        ))}
      </div>
    </div>
  );
}
