export type LeadStatus =
  | 'NewLead'
  | 'Approved'
  | 'ConnectionRequestSent'
  | 'Connected'
  | 'MessageSent'
  | 'Replied'
  | 'FollowUpRequired'
  | 'Interested'
  | 'MeetingScheduled'
  | 'Converted'
  | 'Rejected';

export type AiProviderType =
  | 'LocalHeuristic'
  | 'OpenAI'
  | 'Gemini'
  | 'Anthropic'
  | 'Ollama';

export type LinkedInUrlType = 'Invalid' | 'Profile' | 'Company' | 'Post';
export type QueueItemStatus = 'Pending' | 'Processed' | 'Rejected' | 'Duplicate' | 'Failed';
export type DiscoveryRunStatus = 'Running' | 'Completed' | 'CompletedWithWarnings' | 'Failed';

export const LEAD_STATUS_OPTIONS: { value: LeadStatus; label: string; color: string }[] = [
  { value: 'NewLead', label: 'New Lead', color: 'bg-sky-100 text-sky-800 border-sky-200' },
  { value: 'Approved', label: 'Approved', color: 'bg-indigo-100 text-indigo-800 border-indigo-200' },
  { value: 'ConnectionRequestSent', label: 'Connection Request Sent', color: 'bg-blue-100 text-blue-800 border-blue-200' },
  { value: 'Connected', label: 'Connected', color: 'bg-cyan-100 text-cyan-800 border-cyan-200' },
  { value: 'MessageSent', label: 'Message Sent', color: 'bg-violet-100 text-violet-800 border-violet-200' },
  { value: 'Replied', label: 'Replied', color: 'bg-purple-100 text-purple-800 border-purple-200' },
  { value: 'FollowUpRequired', label: 'Follow-up Required', color: 'bg-amber-100 text-amber-800 border-amber-200' },
  { value: 'Interested', label: 'Interested', color: 'bg-emerald-100 text-emerald-800 border-emerald-200' },
  { value: 'MeetingScheduled', label: 'Meeting Scheduled', color: 'bg-teal-100 text-teal-800 border-teal-200' },
  { value: 'Converted', label: 'Converted', color: 'bg-green-100 text-green-800 border-green-200' },
  { value: 'Rejected', label: 'Rejected', color: 'bg-rose-100 text-rose-800 border-rose-200' },
];

export interface LeadScoreBreakdown {
  relevanceScore: number;
  requirementsEvidenceScore: number;
  collaborationFitScore: number;
  companyRelevanceScore: number;
  decisionMakerScore: number;
  activityRecencyScore: number;
  totalOutOf100: number;
  explanation: string;
}

export interface LeadStatusHistoryItem {
  id: string;
  fromStatus: LeadStatus | null;
  fromStatusLabel: string | null;
  toStatus: LeadStatus;
  toStatusLabel: string;
  note: string | null;
  changedAtUtc: string;
}

export interface Lead {
  id: string;
  personName: string;
  jobTitle: string;
  companyName: string;
  country: string;
  linkedInProfileUrl: string;
  linkedInCompanyUrl: string;
  linkedInPostUrl: string;
  evidence: string;
  technologyRequirements: string;
  leadScore: number;
  connectionRequestDraft: string;
  connectionRequestLength: number;
  followUpMessageDraft: string;
  recommendedNextAction: string;
  scoreBreakdown: LeadScoreBreakdown;
  status: LeadStatus;
  statusLabel: string;
  sourceType: string;
  draftGenerator: string;
  sourceSnippet: string | null;
  activityDateUtc: string | null;
  notes: string | null;
  discoveryRunId: string | null;
  isDuplicateCompany: boolean;
  isFlaggedForRediscovery: boolean;
  discoveredAtUtc: string;
  updatedAtUtc: string;
  approvedAtUtc: string | null;
  lastStatusChangedAtUtc: string | null;
  statusHistory: LeadStatusHistoryItem[];
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface DiscoveryRun {
  id: string;
  triggerType: string;
  scheduledSlotIst: string;
  startedAtUtc: string;
  completedAtUtc: string | null;
  status: DiscoveryRunStatus;
  itemsInspected: number;
  leadsQualified: number;
  duplicatesSkipped: number;
  invalidOrRejectedSkipped: number;
  dailyTarget: number;
  dailyTotalAfterRun: number;
  summary: string;
  notes: string | null;
}

export interface DiscoveryQueueItem {
  id: string;
  linkedInUrl: string;
  canonicalUrl: string;
  urlType: LinkedInUrlType;
  personName: string | null;
  jobTitle: string | null;
  companyName: string | null;
  country: string | null;
  linkedInCompanyUrl: string | null;
  linkedInPostUrl: string | null;
  rawContent: string | null;
  activityDateUtc: string | null;
  sourceType: string;
  status: QueueItemStatus;
  outcomeMessage: string | null;
  resultingLeadId: string | null;
  enqueuedAtUtc: string;
  processedAtUtc: string | null;
}

export interface DashboardMetrics {
  totalLeadsDiscovered: number;
  highQualityLeads: number;
  pendingConnectionRequests: number;
  messagesDrafted: number;
  repliesReceived: number;
  followUpsRequired: number;
  interviewOpportunities: number;
  convertedLeads: number;
  rejectedLeads: number;
  duplicateCompaniesCount: number;
  todayQualifiedLeads: number;
  dailyTarget: number;
  pendingQueueItems: number;
  activeAiProvider: string;
  byStatus: Record<string, number>;
  byCountry: Record<string, number>;
  recentRuns: DiscoveryRun[];
  nextScheduledRunUtc: string | null;
  nextScheduledSlotIst: string;
}

export interface IntakeLeadRequest {
  linkedInUrl: string;
  personName?: string;
  jobTitle?: string;
  companyName?: string;
  country?: string;
  linkedInCompanyUrl?: string;
  linkedInPostUrl?: string;
  rawContent?: string;
  activityDateUtc?: string;
  processImmediately?: boolean;
  allowRediscovery?: boolean;
}

export interface IntakeItemResult {
  inputUrl: string;
  accepted: boolean;
  isDuplicate: boolean;
  isQualified: boolean;
  status: string;
  message: string;
  lead: Lead | null;
  queueItemId: string | null;
}

export interface LinkedInSearchTemplate {
  id: string;
  title: string;
  category: string;
  description: string;
  queryText: string;
  linkedInSearchUrl: string;
  searchType: string;
}

export interface AiSettings {
  provider: AiProviderType;
  model: string;
  baseUrl: string;
  hasApiKey: boolean;
  maskedApiKey: string;
  linkedInApiEnabled: boolean;
  hasLinkedInApiToken: boolean;
  linkedInApiBaseUrl: string;
  dailyTarget: number;
  schedulerEnabled: boolean;
  scheduleSlotsIst: string[];
  minimumQualificationScore: number;
}

export interface DeveloperProfile {
  experienceYears: string;
  primaryRole: string;
  backendSkills: string[];
  frontendSkills: string[];
  databaseSkills: string[];
  cloudSkills: string[];
  architectureSkills: string[];
  availability: string;
  targetMarket: string;
  priorityCountries: string[];
  targetRoles: string[];
  targetCompanyTypes: string[];
  signalKeywords: string[];
}

export interface UrlValidationResult {
  isValid: boolean;
  urlType: LinkedInUrlType;
  canonicalUrl: string;
  canonicalKey: string | null;
  errorMessage: string | null;
}

export function getStatusBadgeClass(status: LeadStatus): string {
  return LEAD_STATUS_OPTIONS.find((o) => o.value === status)?.color ?? 'bg-slate-100 text-slate-800 border-slate-200';
}

export function isVerifiedUrl(url: string | null | undefined): boolean {
  return !!url && url !== 'Not verified' && /^https?:\/\/([a-z]{2}\.|www\.|m\.)?linkedin\.com\//i.test(url);
}
