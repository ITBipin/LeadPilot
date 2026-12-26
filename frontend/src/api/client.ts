import type {
  AiSettings,
  DashboardMetrics,
  DeveloperProfile,
  DiscoveryQueueItem,
  DiscoveryRun,
  IntakeItemResult,
  IntakeLeadRequest,
  Lead,
  LeadStatus,
  LinkedInSearchTemplate,
  PagedResult,
  QueueItemStatus,
  UrlValidationResult,
} from '../types';

const API_BASE = '/api';

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const res = await fetch(`${API_BASE}${path}`, {
    headers: { 'Content-Type': 'application/json', ...(init?.headers ?? {}) },
    ...init,
  });

  if (!res.ok) {
    let message = `Request failed (${res.status})`;
    try {
      const data = await res.json();
      message = data?.error ?? data?.message ?? message;
    } catch {
      // ignore parse failure
    }
    throw new Error(message);
  }

  if (res.status === 204) return undefined as T;
  return res.json() as Promise<T>;
}

export interface LeadQueryParams {
  search?: string;
  country?: string;
  company?: string;
  jobTitle?: string;
  minScore?: number;
  maxScore?: number;
  status?: LeadStatus | '';
  onlyHighQuality?: boolean;
  excludeRejected?: boolean;
  sortBy?: string;
  sortDesc?: boolean;
  page?: number;
  pageSize?: number;
}

function toQueryString(params: Record<string, string | number | boolean | undefined | null>): string {
  const sp = new URLSearchParams();
  Object.entries(params).forEach(([k, v]) => {
    if (v !== undefined && v !== null && v !== '') {
      sp.set(k, String(v));
    }
  });
  const s = sp.toString();
  return s ? `?${s}` : '';
}

export const api = {
  getMetrics: () => request<DashboardMetrics>('/dashboard/metrics'),
  getProfile: () => request<DeveloperProfile>('/dashboard/profile'),

  getLeads: (params: LeadQueryParams) =>
    request<PagedResult<Lead>>(`/leads${toQueryString({ ...params })}`),
  getLead: (id: string) => request<Lead>(`/leads/${id}`),
  updateLeadStatus: (id: string, status: LeadStatus, note?: string) =>
    request<Lead>(`/leads/${id}/status`, {
      method: 'PATCH',
      body: JSON.stringify({ status, note }),
    }),
  updateLead: (id: string, body: Partial<Lead>) =>
    request<Lead>(`/leads/${id}`, {
      method: 'PUT',
      body: JSON.stringify(body),
    }),
  regenerateDrafts: (id: string) =>
    request<Lead>(`/leads/${id}/regenerate-drafts`, { method: 'POST' }),
  flagRediscovery: (id: string) =>
    request<{ flagged: boolean }>(`/leads/${id}/rediscover`, { method: 'POST' }),
  deleteLead: (id: string) => request<void>(`/leads/${id}`, { method: 'DELETE' }),

  getExportUrl: (format: 'csv' | 'xlsx', params: LeadQueryParams) =>
    `${API_BASE}/leads/export${toQueryString({ format, search: params.search, country: params.country, company: params.company, jobTitle: params.jobTitle, minScore: params.minScore, status: params.status })}`,

  validateUrl: (url: string) =>
    request<UrlValidationResult>('/discovery/validate-url', {
      method: 'POST',
      body: JSON.stringify({ url }),
    }),
  intakeSingle: async (payload: IntakeLeadRequest): Promise<IntakeItemResult> => {
    const res = await fetch(`${API_BASE}/discovery/intake`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
    });
    const data = (await res.json()) as IntakeItemResult;
    if (!res.ok && !data?.message) {
      throw new Error(`Intake failed (${res.status})`);
    }
    return data;
  },
  intakeBulk: (items: IntakeLeadRequest[], processImmediately = true) =>
    request<IntakeItemResult[]>('/discovery/intake/bulk', {
      method: 'POST',
      body: JSON.stringify({ items, processImmediately }),
    }),
  triggerDiscoveryRun: () =>
    request<DiscoveryRun>('/discovery/run', { method: 'POST' }),
  getQueue: (status?: QueueItemStatus | '') =>
    request<DiscoveryQueueItem[]>(`/discovery/queue${toQueryString({ status })}`),
  deleteQueueItem: (id: string) =>
    request<void>(`/discovery/queue/${id}`, { method: 'DELETE' }),
  getRuns: (take = 25) =>
    request<DiscoveryRun[]>(`/discovery/runs?take=${take}`),
  getSearchTemplates: () =>
    request<LinkedInSearchTemplate[]>('/discovery/search-templates'),

  getSettings: () => request<AiSettings>('/settings'),
  updateSettings: (body: Record<string, unknown>) =>
    request<AiSettings>('/settings', {
      method: 'PUT',
      body: JSON.stringify(body),
    }),
  testAi: () =>
    request<{ success: boolean; message: string }>('/settings/test-ai', {
      method: 'POST',
    }),
};
