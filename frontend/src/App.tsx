import { useCallback, useEffect, useState } from 'react';
import {
  AlertTriangle,
  CalendarClock,
  CheckCircle2,
  Compass,
  Copy,
  Download,
  ExternalLink,
  FileSpreadsheet,
  LayoutDashboard,
  MessageSquare,
  Plus,
  RefreshCw,
  Search,
  Send,
  Settings,
  ShieldCheck,
  Sparkles,
  Target,
  Users,
  X,
} from 'lucide-react';
import { api, type LeadQueryParams } from './api/client';
import { DiscoveryRunsView } from './components/DiscoveryRunsView';
import { IntakeModal } from './components/IntakeModal';
import { LeadDetailDrawer } from './components/LeadDetailDrawer';
import { SearchLauncherView } from './components/SearchLauncherView';
import { SettingsView } from './components/SettingsView';
import {
  LEAD_STATUS_OPTIONS,
  getStatusBadgeClass,
  isVerifiedUrl,
  type DashboardMetrics,
  type Lead,
  type LeadStatus,
} from './types';

type ActiveTab = 'dashboard' | 'search' | 'schedule' | 'settings';

interface ToastState {
  message: string;
  type: 'success' | 'error';
}

export default function App() {
  const [tab, setTab] = useState<ActiveTab>('dashboard');
  const [metrics, setMetrics] = useState<DashboardMetrics | null>(null);
  const [leads, setLeads] = useState<Lead[]>([]);
  const [totalLeads, setTotalLeads] = useState(0);
  const [loading, setLoading] = useState(true);
  const [selectedLead, setSelectedLead] = useState<Lead | null>(null);
  const [intakeOpen, setIntakeOpen] = useState(false);
  const [toast, setToast] = useState<ToastState | null>(null);

  // Filters
  const [search, setSearch] = useState('');
  const [country, setCountry] = useState('');
  const [company, setCompany] = useState('');
  const [jobTitle, setJobTitle] = useState('');
  const [minScore, setMinScore] = useState<string>('');
  const [statusFilter, setStatusFilter] = useState<LeadStatus | ''>('');

  const showToast = useCallback((message: string, type: 'success' | 'error' = 'success') => {
    setToast({ message, type });
    setTimeout(() => setToast(null), 3500);
  }, []);

  const currentParams = useCallback((): LeadQueryParams => ({
    search: search.trim() || undefined,
    country: country.trim() || undefined,
    company: company.trim() || undefined,
    jobTitle: jobTitle.trim() || undefined,
    minScore: minScore ? Number(minScore) : undefined,
    status: statusFilter || undefined,
    sortBy: 'score',
    sortDesc: true,
    page: 1,
    pageSize: 100,
  }), [search, country, company, jobTitle, minScore, statusFilter]);

  const refreshData = useCallback(async () => {
    try {
      setLoading(true);
      const [m, l] = await Promise.all([
        api.getMetrics(),
        api.getLeads(currentParams()),
      ]);
      setMetrics(m);
      setLeads(l.items);
      setTotalLeads(l.totalCount);
    } catch {
      showToast('Could not connect to LeadPilot API. Ensure the backend is running.', 'error');
    } finally {
      setLoading(false);
    }
  }, [currentParams, showToast]);

  useEffect(() => {
    refreshData();
  }, [refreshData]);

  const handleCopy = async (e: React.MouseEvent, text: string, label: string) => {
    e.stopPropagation();
    if (!text || text === 'Not verified') {
      showToast(`${label} is not verified.`, 'error');
      return;
    }
    await navigator.clipboard.writeText(text);
    showToast(`${label} copied.`);
  };

  const clearFilters = () => {
    setSearch('');
    setCountry('');
    setCompany('');
    setJobTitle('');
    setMinScore('');
    setStatusFilter('');
  };

  const handleLeadUpdated = (updated: Lead) => {
    setSelectedLead(updated);
    setLeads((prev) => prev.map((l) => (l.id === updated.id ? updated : l)));
    api.getMetrics().then(setMetrics).catch(() => {});
  };

  const handleLeadDeleted = (id: string) => {
    setSelectedLead(null);
    setLeads((prev) => prev.filter((l) => l.id !== id));
    api.getMetrics().then(setMetrics).catch(() => {});
  };

  const metricCards = [
    { label: 'Total Leads', value: metrics?.totalLeadsDiscovered ?? 0, icon: Users, accent: 'text-slate-800', bg: 'bg-slate-100' },
    { label: 'High-Quality (7+)', value: metrics?.highQualityLeads ?? 0, icon: Sparkles, accent: 'text-emerald-700', bg: 'bg-emerald-50' },
    { label: 'Pending Requests', value: metrics?.pendingConnectionRequests ?? 0, icon: Send, accent: 'text-linkedin-600', bg: 'bg-linkedin-50' },
    { label: 'Messages Drafted', value: metrics?.messagesDrafted ?? 0, icon: MessageSquare, accent: 'text-indigo-700', bg: 'bg-indigo-50' },
    { label: 'Replies Received', value: metrics?.repliesReceived ?? 0, icon: CheckCircle2, accent: 'text-purple-700', bg: 'bg-purple-50' },
    { label: 'Follow-ups Needed', value: metrics?.followUpsRequired ?? 0, icon: RefreshCw, accent: 'text-amber-700', bg: 'bg-amber-50' },
    { label: 'Interviews / Calls', value: metrics?.interviewOpportunities ?? 0, icon: Target, accent: 'text-teal-700', bg: 'bg-teal-50' },
  ];

  const navItems: { id: ActiveTab; label: string; icon: typeof LayoutDashboard }[] = [
    { id: 'dashboard', label: 'Dashboard & Leads', icon: LayoutDashboard },
    { id: 'search', label: 'LinkedIn Search', icon: Compass },
    { id: 'schedule', label: 'Schedule & Queue', icon: CalendarClock },
    { id: 'settings', label: 'AI & Settings', icon: Settings },
  ];

  const hasFilters = Boolean(search || country || company || jobTitle || minScore || statusFilter);

  return (
    <div className="min-h-screen bg-slate-50 flex flex-col lg:flex-row">
      {/* Sidebar */}
      <aside className="w-full lg:w-64 shrink-0 border-b lg:border-b-0 lg:border-r border-slate-200 bg-white flex flex-col">
        <div className="px-5 py-4 border-b border-slate-100 flex items-center justify-between lg:block">
          <div className="flex items-center gap-2.5">
            <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-linkedin-500 text-white font-extrabold text-sm shadow-sm">
              LP
            </div>
            <div>
              <h1 className="text-base font-extrabold tracking-tight text-slate-900">LeadPilot</h1>
              <p className="text-[11px] font-medium text-linkedin-600">LinkedIn-Only Client Agent</p>
            </div>
          </div>
        </div>

        <nav className="flex lg:flex-col gap-1 p-3 overflow-x-auto">
          {navItems.map((item) => {
            const Icon = item.icon;
            const active = tab === item.id;
            return (
              <button
                key={item.id}
                onClick={() => setTab(item.id)}
                className={`flex items-center gap-2.5 whitespace-nowrap rounded-lg px-3.5 py-2.5 text-sm font-semibold transition ${
                  active
                    ? 'bg-linkedin-50 text-linkedin-700'
                    : 'text-slate-600 hover:bg-slate-100 hover:text-slate-900'
                }`}
              >
                <Icon className="h-4 w-4 shrink-0" />
                {item.label}
              </button>
            );
          })}
        </nav>

        <div className="hidden lg:block mt-auto p-4 space-y-3 border-t border-slate-100">
          <div className="rounded-xl border border-slate-200 bg-slate-50 p-3 text-xs space-y-1.5">
            <div className="flex items-center justify-between">
              <span className="font-semibold text-slate-700">Today&apos;s Verified Target</span>
              <span className="font-bold text-linkedin-600">
                {metrics?.todayQualifiedLeads ?? 0}/{metrics?.dailyTarget ?? 10}
              </span>
            </div>
            <div className="h-1.5 w-full overflow-hidden rounded-full bg-slate-200">
              <div
                className="h-full rounded-full bg-linkedin-500 transition-all"
                style={{
                  width: `${Math.min(
                    100,
                    Math.round(((metrics?.todayQualifiedLeads ?? 0) / Math.max(1, metrics?.dailyTarget ?? 10)) * 100)
                  )}%`,
                }}
              />
            </div>
            <p className="text-[11px] text-slate-500">
              Next run: <strong>{metrics?.nextScheduledSlotIst ?? '08:00 IST'}</strong>
            </p>
            <p className="text-[11px] text-slate-500">
              AI Mode: <strong>{metrics?.activeAiProvider ?? 'LocalHeuristic'}</strong>
            </p>
          </div>

          <div className="flex items-start gap-2 rounded-lg border border-emerald-200 bg-emerald-50 p-2.5 text-[11px] text-emerald-900">
            <ShieldCheck className="mt-0.5 h-3.5 w-3.5 shrink-0 text-emerald-600" />
            <span>Strict LinkedIn-only &amp; manual approval enforced. Zero auto-actions.</span>
          </div>
        </div>
      </aside>

      {/* Main Content */}
      <div className="flex-1 flex flex-col min-w-0">
        {/* Top Bar */}
        <header className="sticky top-0 z-20 border-b border-slate-200 bg-white/95 backdrop-blur px-4 sm:px-6 py-3.5 flex flex-wrap items-center justify-between gap-3">
          <div>
            <h2 className="text-lg font-bold text-slate-900">
              {tab === 'dashboard' && 'Client Acquisition Dashboard'}
              {tab === 'search' && 'LinkedIn-Only Search Launcher'}
              {tab === 'schedule' && 'Daily IST Schedule & Discovery Queue'}
              {tab === 'settings' && 'AI Provider & System Settings'}
            </h2>
            <p className="text-xs text-slate-500">
              Part-time Senior Full Stack .NET Developer · Worldwide Remote Clients
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            {tab === 'dashboard' && (
              <>
                <a
                  href={api.getExportUrl('csv', currentParams())}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200 bg-white px-3 py-2 text-xs font-semibold text-slate-700 hover:bg-slate-50"
                >
                  <Download className="h-3.5 w-3.5" /> CSV
                </a>
                <a
                  href={api.getExportUrl('xlsx', currentParams())}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200 bg-white px-3 py-2 text-xs font-semibold text-slate-700 hover:bg-slate-50"
                >
                  <FileSpreadsheet className="h-3.5 w-3.5 text-emerald-600" /> Excel
                </a>
              </>
            )}
            <button
              onClick={refreshData}
              className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200 bg-white px-3 py-2 text-xs font-semibold text-slate-700 hover:bg-slate-50"
              title="Manual refresh"
            >
              <RefreshCw className={`h-3.5 w-3.5 ${loading ? 'animate-spin' : ''}`} />
              Refresh
            </button>
            <button
              onClick={() => setIntakeOpen(true)}
              className="inline-flex items-center gap-1.5 rounded-lg bg-linkedin-500 px-3.5 py-2 text-xs font-semibold text-white shadow-sm hover:bg-linkedin-600"
            >
              <Plus className="h-4 w-4" /> Add LinkedIn Lead
            </button>
          </div>
        </header>

        <main className="flex-1 p-4 sm:p-6 space-y-6">
          {tab === 'dashboard' && (
            <>
              {/* Metrics Grid */}
              <div className="grid grid-cols-2 gap-3 sm:grid-cols-3 xl:grid-cols-7">
                {metricCards.map((card) => {
                  const Icon = card.icon;
                  return (
                    <div
                      key={card.label}
                      className="rounded-xl border border-slate-200 bg-white p-3.5 shadow-sm"
                    >
                      <div className={`inline-flex h-8 w-8 items-center justify-center rounded-lg ${card.bg} ${card.accent}`}>
                        <Icon className="h-4 w-4" />
                      </div>
                      <div className="mt-2.5 text-2xl font-extrabold text-slate-900">{card.value}</div>
                      <div className="text-[11px] font-medium text-slate-500">{card.label}</div>
                    </div>
                  );
                })}
              </div>

              {/* Filter Bar */}
              <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm space-y-3">
                <div className="grid grid-cols-1 gap-2.5 sm:grid-cols-2 lg:grid-cols-6">
                  <div className="relative lg:col-span-2">
                    <Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-slate-400" />
                    <input
                      type="text"
                      value={search}
                      onChange={(e) => setSearch(e.target.value)}
                      placeholder="Search name, skills, evidence..."
                      className="w-full rounded-lg border border-slate-300 py-1.5 pl-9 pr-3 text-sm focus:border-linkedin-500 focus:outline-none"
                    />
                  </div>
                  <input
                    type="text"
                    value={country}
                    onChange={(e) => setCountry(e.target.value)}
                    placeholder="Country (USA, UK...)"
                    className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm focus:border-linkedin-500 focus:outline-none"
                  />
                  <input
                    type="text"
                    value={company}
                    onChange={(e) => setCompany(e.target.value)}
                    placeholder="Company"
                    className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm focus:border-linkedin-500 focus:outline-none"
                  />
                  <input
                    type="text"
                    value={jobTitle}
                    onChange={(e) => setJobTitle(e.target.value)}
                    placeholder="Job title (CTO, Founder...)"
                    className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm focus:border-linkedin-500 focus:outline-none"
                  />
                  <div className="flex gap-2">
                    <select
                      value={minScore}
                      onChange={(e) => setMinScore(e.target.value)}
                      className="w-24 rounded-lg border border-slate-300 bg-white px-2 py-1.5 text-sm focus:border-linkedin-500 focus:outline-none"
                    >
                      <option value="">Score</option>
                      <option value="8">8+ / 10</option>
                      <option value="7">7+ / 10</option>
                      <option value="6">6+ / 10</option>
                      <option value="5">5+ / 10</option>
                    </select>
                    <select
                      value={statusFilter}
                      onChange={(e) => setStatusFilter(e.target.value as LeadStatus | '')}
                      className="flex-1 min-w-0 rounded-lg border border-slate-300 bg-white px-2 py-1.5 text-sm focus:border-linkedin-500 focus:outline-none"
                    >
                      <option value="">All Status</option>
                      {LEAD_STATUS_OPTIONS.map((o) => (
                        <option key={o.value} value={o.value}>{o.label}</option>
                      ))}
                    </select>
                  </div>
                </div>
                {hasFilters && (
                  <div className="flex items-center justify-between text-xs text-slate-500">
                    <span>Showing {totalLeads} matching lead(s)</span>
                    <button onClick={clearFilters} className="inline-flex items-center gap-1 font-medium text-linkedin-600 hover:underline">
                      <X className="h-3 w-3" /> Clear filters
                    </button>
                  </div>
                )}
              </div>

              {/* Leads Table */}
              <div className="rounded-xl border border-slate-200 bg-white shadow-sm overflow-hidden">
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-sm">
                    <thead className="border-b border-slate-200 bg-slate-50 text-[11px] uppercase tracking-wider text-slate-500">
                      <tr>
                        <th className="px-4 py-3">Lead / Role</th>
                        <th className="px-4 py-3">Company / Country</th>
                        <th className="px-4 py-3">Tech Signals</th>
                        <th className="px-4 py-3 text-center">Score</th>
                        <th className="px-4 py-3">Status</th>
                        <th className="px-4 py-3 text-right">Quick Actions</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-100">
                      {leads.length === 0 ? (
                        <tr>
                          <td colSpan={6} className="px-6 py-12 text-center">
                            <div className="mx-auto max-w-md space-y-3">
                              <ShieldCheck className="mx-auto h-10 w-10 text-linkedin-500/70" />
                              <h3 className="text-base font-bold text-slate-900">
                                {hasFilters ? 'No leads match your current filters' : 'Ready for Verified LinkedIn-Only Leads'}
                              </h3>
                              <p className="text-xs leading-relaxed text-slate-500">
                                LeadPilot never invents fake leads or scrapes external job boards. Open the{' '}
                                <button onClick={() => setTab('search')} className="font-semibold text-linkedin-600 hover:underline">
                                  LinkedIn Search Launcher
                                </button>{' '}
                                to find genuine .NET opportunities on LinkedIn, or paste a LinkedIn URL now.
                              </p>
                              <div className="pt-1 flex justify-center gap-2">
                                <button
                                  onClick={() => setIntakeOpen(true)}
                                  className="rounded-lg bg-linkedin-500 px-4 py-2 text-xs font-semibold text-white hover:bg-linkedin-600"
                                >
                                  + Add LinkedIn Lead
                                </button>
                                <button
                                  onClick={() => setTab('search')}
                                  className="rounded-lg border border-slate-200 bg-white px-4 py-2 text-xs font-semibold text-slate-700 hover:bg-slate-50"
                                >
                                  Open Search Launcher
                                </button>
                              </div>
                            </div>
                          </td>
                        </tr>
                      ) : (
                        leads.map((lead) => {
                          const profileUrl = isVerifiedUrl(lead.linkedInProfileUrl) ? lead.linkedInProfileUrl : '';
                          const openUrl = profileUrl || (isVerifiedUrl(lead.linkedInPostUrl) ? lead.linkedInPostUrl : lead.linkedInCompanyUrl);
                          return (
                            <tr
                              key={lead.id}
                              onClick={() => setSelectedLead(lead)}
                              className="cursor-pointer hover:bg-slate-50/80 transition"
                            >
                              <td className="px-4 py-3.5">
                                <div className="flex items-center gap-2">
                                  <span className="font-semibold text-slate-900">{lead.personName}</span>
                                  {lead.isDuplicateCompany && (
                                    <span title="Another lead from this company already exists">
                                      <AlertTriangle className="h-3.5 w-3.5 text-amber-500" />
                                    </span>
                                  )}
                                </div>
                                <div className="text-xs text-slate-500 max-w-xs truncate">{lead.jobTitle}</div>
                              </td>
                              <td className="px-4 py-3.5">
                                <div className="font-medium text-slate-800">{lead.companyName}</div>
                                <div className="text-xs text-slate-500">{lead.country}</div>
                              </td>
                              <td className="px-4 py-3.5 max-w-xs">
                                <div className="flex flex-wrap gap-1">
                                  {lead.technologyRequirements === 'Not verified' ? (
                                    <span className="text-xs text-slate-400">Not verified</span>
                                  ) : (
                                    lead.technologyRequirements
                                      .split(',')
                                      .slice(0, 3)
                                      .map((t) => (
                                        <span
                                          key={t.trim()}
                                          className="rounded bg-linkedin-50 px-1.5 py-0.5 text-[11px] font-medium text-linkedin-700"
                                        >
                                          {t.trim()}
                                        </span>
                                      ))
                                  )}
                                </div>
                              </td>
                              <td className="px-4 py-3.5 text-center">
                                <span
                                  className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-bold ${
                                    lead.leadScore >= 8
                                      ? 'bg-emerald-100 text-emerald-800'
                                      : lead.leadScore >= 6
                                        ? 'bg-amber-100 text-amber-800'
                                        : 'bg-slate-100 text-slate-700'
                                  }`}
                                >
                                  {lead.leadScore}/10
                                </span>
                              </td>
                              <td className="px-4 py-3.5">
                                <span className={`inline-flex rounded-full border px-2.5 py-0.5 text-[11px] font-semibold ${getStatusBadgeClass(lead.status)}`}>
                                  {lead.statusLabel}
                                </span>
                              </td>
                              <td className="px-4 py-3.5 text-right whitespace-nowrap">
                                <div className="inline-flex items-center gap-1">
                                  <button
                                    onClick={(e) => handleCopy(e, openUrl, 'LinkedIn URL')}
                                    className="rounded-lg border border-slate-200 p-1.5 text-slate-600 hover:bg-slate-100"
                                    title="Copy LinkedIn URL"
                                  >
                                    <Copy className="h-3.5 w-3.5" />
                                  </button>
                                  <button
                                    onClick={(e) => handleCopy(e, lead.connectionRequestDraft, 'Connection message')}
                                    className="rounded-lg border border-slate-200 px-2 py-1 text-[11px] font-medium text-slate-700 hover:bg-slate-100"
                                    title="Copy Connection Request Draft"
                                  >
                                    Conn
                                  </button>
                                  <button
                                    onClick={(e) => handleCopy(e, lead.followUpMessageDraft, 'Follow-up message')}
                                    className="rounded-lg border border-slate-200 px-2 py-1 text-[11px] font-medium text-slate-700 hover:bg-slate-100"
                                    title="Copy Follow-up Message Draft"
                                  >
                                    Msg
                                  </button>
                                  {isVerifiedUrl(openUrl) && (
                                    <a
                                      href={openUrl}
                                      target="_blank"
                                      rel="noopener noreferrer"
                                      onClick={(e) => e.stopPropagation()}
                                      className="rounded-lg bg-linkedin-500 p-1.5 text-white hover:bg-linkedin-600"
                                      title="Open on LinkedIn"
                                    >
                                      <ExternalLink className="h-3.5 w-3.5" />
                                    </a>
                                  )}
                                </div>
                              </td>
                            </tr>
                          );
                        })
                      )}
                    </tbody>
                  </table>
                </div>
              </div>
            </>
          )}

          {tab === 'search' && (
            <SearchLauncherView onOpenIntake={() => setIntakeOpen(true)} onToast={showToast} />
          )}

          {tab === 'schedule' && (
            <DiscoveryRunsView
              nextSlotIst={metrics?.nextScheduledSlotIst ?? '08:00 IST'}
              nextRunUtc={metrics?.nextScheduledRunUtc ?? null}
              todayCount={metrics?.todayQualifiedLeads ?? 0}
              dailyTarget={metrics?.dailyTarget ?? 10}
              onRunFinished={refreshData}
              onToast={showToast}
            />
          )}

          {tab === 'settings' && (
            <SettingsView onSaved={refreshData} onToast={showToast} />
          )}
        </main>
      </div>

      <LeadDetailDrawer
        lead={selectedLead}
        onClose={() => setSelectedLead(null)}
        onUpdated={handleLeadUpdated}
        onDeleted={handleLeadDeleted}
        onToast={showToast}
      />

      <IntakeModal
        open={intakeOpen}
        onClose={() => setIntakeOpen(false)}
        onCompleted={refreshData}
        onToast={showToast}
      />

      {toast && (
        <div
          className={`fixed bottom-5 right-5 z-[60] flex items-center gap-2 rounded-xl px-4 py-3 text-xs font-semibold shadow-lg ${
            toast.type === 'error'
              ? 'bg-rose-600 text-white'
              : 'bg-slate-900 text-white'
          }`}
        >
          <span>{toast.message}</span>
        </div>
      )}
    </div>
  );
}
