import { useEffect, useState } from 'react';
import { KeyRound, Save, ShieldCheck, Sparkles, UserCheck } from 'lucide-react';
import { api } from '../api/client';
import type { AiProviderType, AiSettings, DeveloperProfile } from '../types';

interface Props {
  onSaved: () => void;
  onToast: (message: string, type?: 'success' | 'error') => void;
}

const PROVIDER_DEFAULTS: Record<AiProviderType, { model: string; baseUrl: string; needsKey: boolean }> = {
  LocalHeuristic: { model: 'local-heuristic-v1', baseUrl: '', needsKey: false },
  OpenAI: { model: 'gpt-4o-mini', baseUrl: 'https://api.openai.com/v1', needsKey: true },
  Gemini: { model: 'gemini-2.0-flash', baseUrl: 'https://generativelanguage.googleapis.com/v1beta', needsKey: true },
  Anthropic: { model: 'claude-3-5-sonnet-latest', baseUrl: 'https://api.anthropic.com/v1', needsKey: true },
  Ollama: { model: 'llama3.1', baseUrl: 'http://localhost:11434/v1', needsKey: false },
};

export function SettingsView({ onSaved, onToast }: Props) {
  const [settings, setSettings] = useState<AiSettings | null>(null);
  const [profile, setProfile] = useState<DeveloperProfile | null>(null);
  const [provider, setProvider] = useState<AiProviderType>('LocalHeuristic');
  const [model, setModel] = useState('');
  const [baseUrl, setBaseUrl] = useState('');
  const [apiKey, setApiKey] = useState('');
  const [linkedInApiEnabled, setLinkedInApiEnabled] = useState(false);
  const [linkedInApiToken, setLinkedInApiToken] = useState('');
  const [dailyTarget, setDailyTarget] = useState(10);
  const [minScore, setMinScore] = useState(4);
  const [schedulerEnabled, setSchedulerEnabled] = useState(true);
  const [saving, setSaving] = useState(false);
  const [testing, setTesting] = useState(false);

  useEffect(() => {
    Promise.all([api.getSettings(), api.getProfile()])
      .then(([s, p]) => {
        setSettings(s);
        setProfile(p);
        setProvider(s.provider);
        setModel(s.model);
        setBaseUrl(s.baseUrl);
        setLinkedInApiEnabled(s.linkedInApiEnabled);
        setDailyTarget(s.dailyTarget);
        setMinScore(s.minimumQualificationScore);
        setSchedulerEnabled(s.schedulerEnabled);
      })
      .catch(() => onToast('Failed to load settings.', 'error'));
  }, [onToast]);

  const handleProviderChange = (next: AiProviderType) => {
    setProvider(next);
    setModel(PROVIDER_DEFAULTS[next].model);
    setBaseUrl(PROVIDER_DEFAULTS[next].baseUrl);
  };

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      setSaving(true);
      const updated = await api.updateSettings({
        provider,
        model,
        baseUrl,
        apiKey: apiKey || undefined,
        linkedInApiEnabled,
        linkedInApiToken: linkedInApiToken || undefined,
        dailyTarget,
        minimumQualificationScore: minScore,
        schedulerEnabled,
      });
      setSettings(updated);
      setApiKey('');
      setLinkedInApiToken('');
      onSaved();
      onToast('Settings saved securely (API keys encrypted at rest via ASP.NET Data Protection).');
    } catch (err) {
      onToast(err instanceof Error ? err.message : 'Save failed.', 'error');
    } finally {
      setSaving(false);
    }
  };

  const handleTestAi = async () => {
    try {
      setTesting(true);
      const res = await api.testAi();
      onToast(res.message);
    } catch (err) {
      onToast(err instanceof Error ? err.message : 'AI connection test failed.', 'error');
    } finally {
      setTesting(false);
    }
  };

  return (
    <div className="grid grid-cols-1 gap-6 lg:grid-cols-3">
      <form onSubmit={handleSave} className="space-y-6 lg:col-span-2">
        <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm space-y-4">
          <div className="flex items-center justify-between">
            <h2 className="flex items-center gap-2 text-base font-bold text-slate-900">
              <Sparkles className="h-5 w-5 text-linkedin-500" /> AI Provider Configuration
            </h2>
            <button
              type="button"
              onClick={handleTestAi}
              disabled={testing}
              className="rounded-lg border border-slate-200 px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-50"
            >
              {testing ? 'Testing...' : 'Test Connection'}
            </button>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div>
              <label className="mb-1 block text-xs font-semibold text-slate-700">Provider</label>
              <select
                value={provider}
                onChange={(e) => handleProviderChange(e.target.value as AiProviderType)}
                className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none"
              >
                <option value="LocalHeuristic">Local Heuristic (Built-in, Free)</option>
                <option value="OpenAI">OpenAI / Compatible (Azure, Groq, OpenRouter)</option>
                <option value="Gemini">Google Gemini</option>
                <option value="Anthropic">Anthropic Claude</option>
                <option value="Ollama">Ollama (Local LLM)</option>
              </select>
            </div>
            <div>
              <label className="mb-1 block text-xs font-semibold text-slate-700">Model</label>
              <input
                type="text"
                value={model}
                onChange={(e) => setModel(e.target.value)}
                disabled={provider === 'LocalHeuristic'}
                className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:bg-slate-50 focus:border-linkedin-500 focus:outline-none"
              />
            </div>
          </div>

          {provider !== 'LocalHeuristic' && (
            <>
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700">Base URL</label>
                <input
                  type="text"
                  value={baseUrl}
                  onChange={(e) => setBaseUrl(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block text-xs font-semibold text-slate-700 flex items-center gap-1.5">
                  <KeyRound className="h-3.5 w-3.5" /> API Key
                  {settings?.hasApiKey && (
                    <span className="rounded bg-emerald-50 px-1.5 py-0.5 text-[10px] font-medium text-emerald-700 border border-emerald-200">
                      Stored: {settings.maskedApiKey}
                    </span>
                  )}
                </label>
                <input
                  type="password"
                  value={apiKey}
                  onChange={(e) => setApiKey(e.target.value)}
                  placeholder={settings?.hasApiKey ? 'Leave blank to keep existing encrypted key' : 'Enter API key (encrypted locally)'}
                  className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none"
                />
              </div>
            </>
          )}
        </div>

        <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm space-y-4">
          <h2 className="text-base font-bold text-slate-900">Discovery & Qualification Rules</h2>
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div>
              <label className="mb-1 block text-xs font-semibold text-slate-700">Daily Target (Unique Leads)</label>
              <input
                type="number"
                min={1}
                max={50}
                value={dailyTarget}
                onChange={(e) => setDailyTarget(Number(e.target.value))}
                className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-semibold text-slate-700">Minimum Qualification Score (1–10)</label>
              <input
                type="number"
                min={1}
                max={10}
                value={minScore}
                onChange={(e) => setMinScore(Number(e.target.value))}
                className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none"
              />
            </div>
          </div>
          <label className="inline-flex cursor-pointer items-center gap-2 text-sm text-slate-700">
            <input
              type="checkbox"
              checked={schedulerEnabled}
              onChange={(e) => setSchedulerEnabled(e.target.checked)}
              className="h-4 w-4 rounded border-slate-300 text-linkedin-500"
            />
            Enable daily scheduled discovery (08:00 AM, 01:30 PM, 06:00 PM IST)
          </label>
        </div>

        <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm space-y-3">
          <div className="flex items-center gap-2">
            <ShieldCheck className="h-5 w-5 text-linkedin-500" />
            <h2 className="text-base font-bold text-slate-900">Optional Official LinkedIn API Adapter</h2>
          </div>
          <p className="text-xs text-slate-600">
            LeadPilot never scrapes LinkedIn or bypasses login/CAPTCHA/rate limits. Only enable this if you have an approved official LinkedIn Developer App OAuth token.
          </p>
          <label className="inline-flex cursor-pointer items-center gap-2 text-sm text-slate-700">
            <input
              type="checkbox"
              checked={linkedInApiEnabled}
              onChange={(e) => setLinkedInApiEnabled(e.target.checked)}
              className="h-4 w-4 rounded border-slate-300 text-linkedin-500"
            />
            Enable official api.linkedin.com adapter
          </label>
          {linkedInApiEnabled && (
            <input
              type="password"
              value={linkedInApiToken}
              onChange={(e) => setLinkedInApiToken(e.target.value)}
              placeholder={settings?.hasLinkedInApiToken ? 'Token stored (leave blank to keep)' : 'Official LinkedIn OAuth access token'}
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-linkedin-500 focus:outline-none"
            />
          )}
        </div>

        <button
          type="submit"
          disabled={saving}
          className="inline-flex items-center gap-2 rounded-lg bg-linkedin-500 px-5 py-2.5 text-sm font-semibold text-white hover:bg-linkedin-600 disabled:opacity-50"
        >
          <Save className="h-4 w-4" />
          {saving ? 'Saving...' : 'Save Settings'}
        </button>
      </form>

      {/* Profile Summary Card */}
      <div className="space-y-4">
        <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <h3 className="flex items-center gap-2 text-sm font-bold text-slate-900">
            <UserCheck className="h-4 w-4 text-linkedin-500" /> Active Freelance Profile
          </h3>
          {profile && (
            <div className="mt-3 space-y-3 text-xs text-slate-600">
              <div>
                <div className="font-semibold text-slate-800">{profile.primaryRole}</div>
                <div>{profile.experienceYears} years experience · {profile.availability}</div>
              </div>
              <div>
                <div className="font-semibold text-slate-700 mb-1">Backend</div>
                <div className="flex flex-wrap gap-1">{profile.backendSkills.map((s) => <span key={s} className="rounded bg-slate-100 px-1.5 py-0.5 text-[11px]">{s}</span>)}</div>
              </div>
              <div>
                <div className="font-semibold text-slate-700 mb-1">Frontend</div>
                <div className="flex flex-wrap gap-1">{profile.frontendSkills.map((s) => <span key={s} className="rounded bg-slate-100 px-1.5 py-0.5 text-[11px]">{s}</span>)}</div>
              </div>
              <div>
                <div className="font-semibold text-slate-700 mb-1">Database & Cloud</div>
                <div className="flex flex-wrap gap-1">{[...profile.databaseSkills, ...profile.cloudSkills].map((s) => <span key={s} className="rounded bg-linkedin-50 px-1.5 py-0.5 text-[11px] text-linkedin-700">{s}</span>)}</div>
              </div>
              <div>
                <div className="font-semibold text-slate-700 mb-1">Architecture</div>
                <div className="flex flex-wrap gap-1">{profile.architectureSkills.map((s) => <span key={s} className="rounded bg-emerald-50 px-1.5 py-0.5 text-[11px] text-emerald-700">{s}</span>)}</div>
              </div>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
