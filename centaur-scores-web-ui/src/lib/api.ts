import type { Account, Category, Competition, CompetitionResultsDocument, CompetitionRound, CompetitionScoreRule, DefaultScopeSettings, Language, LiveScoringMatch, LiveScoringPage, Match, MatchListItem, MatchParticipant, MatchParticipantSignature, MatchTemplate, MemberPersonalBestEntries, ParticipantList, ParticipantListSummary, PersonalBestAvailableValue, PersonalBestConflictResolution, PersonalBestDiscipline, PersonalBestDisciplineValueRef, PersonalBestExportConfig, PersonalBestExportField, PersonalBestExportMode, PersonalBestDateFormat, PersonalBestImportConfig, PersonalBestImportResult, PersonalBestLogRow, PersonalBestStatus, Profile, PublishedResults, RestoreBackupResult, SystemHealthReport, ScopeConflict, ScoreDevice, Tenant } from './types'
import { filenameFromDisposition } from './contentDisposition'

export const apiBase = import.meta.env.VITE_API_BASE_URL ?? 'http://127.0.0.1:5080'

export type MatchInput = {
  name: string
  date: string
  shortCode?: string | null
  isOpen: boolean
  participantListId?: string | null
  deviceSelectionMode: string
  signatureMode: string
  ends: number
  arrowsPerEnd: number
  groupEnds?: number | null
  allowFreeParticipants: boolean
  keyboardJson: string
  scoringRulesJson: string
  personalBestClassifier?: string | null
}

// Metadata-only: a match's open state changes solely through setMatchOpen, so a stale form can't flip it.
export type MatchUpdateInput = Omit<MatchInput, 'isOpen'>

// Carries the API's stable error `code` so callers can map it to a translated message instead of showing server text.
export class ApiRequestError extends Error {
  code?: string
  status?: number
  constructor(message: string, code?: string, status?: number) {
    super(message)
    this.code = code
    this.status = status
  }
}

async function readApiError(response: Response): Promise<ApiRequestError> {
  const text = await response.text()
  let message = text
  let code: string | undefined
  try {
    const body = JSON.parse(text)
    if (typeof body?.code === 'string') code = body.code
    if (typeof body?.message === 'string') message = body.message
  } catch { /* response body was not JSON */ }
  return new ApiRequestError(message, code, response.status)
}

export class ApiClient {
  constructor(
    private getToken: () => string,
    private onUnauthorized: () => void
  ) {}

  private headers() {
    return { Authorization: `Bearer ${this.getToken()}`, 'Content-Type': 'application/json' }
  }

  async request(path: string, options: RequestInit = {}) {
    const response = await fetch(`${apiBase}${path}`, { ...options, headers: { ...this.headers(), ...(options.headers ?? {}) } })
    if (response.status === 401) this.onUnauthorized()
    if (!response.ok) throw await readApiError(response)
    return response.status === 204 ? null : response.json()
  }

  fetchMatches(): Promise<MatchListItem[]> {
    return this.request('/api/matches')
  }

  fetchMatch(id: string): Promise<Match> {
    return this.request(`/api/matches/${id}`)
  }

  createMatch(body: MatchInput): Promise<Match> {
    return this.request('/api/matches', { method: 'POST', body: JSON.stringify(body) })
  }

  fetchCompetitions(): Promise<Competition[]> {
    return this.request('/api/competitions')
  }

  fetchCompetition(id: string): Promise<Competition> {
    return this.request(`/api/competitions/${id}`)
  }

  createCompetition(body: { name: string; startDate: string; endDate: string; groupByCategoryIds: string[] }): Promise<Competition> {
    return this.request('/api/competitions', { method: 'POST', body: JSON.stringify(body) })
  }

  updateCompetition(id: string, body: { name: string; startDate: string; endDate: string; groupByCategoryIds: string[] }): Promise<Competition> {
    return this.request(`/api/competitions/${id}`, { method: 'PUT', body: JSON.stringify(body) })
  }

  deleteCompetition(id: string) {
    return this.request(`/api/competitions/${id}`, { method: 'DELETE' })
  }

  addCompetitionRound(competitionId: string, body: { order: number; shortName: string; longName: string }): Promise<CompetitionRound> {
    return this.request(`/api/competitions/${competitionId}/rounds`, { method: 'POST', body: JSON.stringify(body) })
  }

  updateCompetitionRound(competitionId: string, roundId: string, body: { shortName: string; longName: string }): Promise<CompetitionRound> {
    return this.request(`/api/competitions/${competitionId}/rounds/${roundId}`, { method: 'PUT', body: JSON.stringify(body) })
  }

  deleteCompetitionRound(competitionId: string, roundId: string) {
    return this.request(`/api/competitions/${competitionId}/rounds/${roundId}`, { method: 'DELETE' })
  }

  reorderCompetitionRounds(competitionId: string, roundIds: string[]) {
    return this.request(`/api/competitions/${competitionId}/rounds/order`, { method: 'PUT', body: JSON.stringify({ roundIds }) })
  }

  assignMatchToRound(competitionId: string, roundId: string, matchId: string) {
    return this.request(`/api/competitions/${competitionId}/rounds/${roundId}/matches`, { method: 'POST', body: JSON.stringify({ matchId }) })
  }

  unassignMatchFromRound(competitionId: string, roundId: string, matchId: string) {
    return this.request(`/api/competitions/${competitionId}/rounds/${roundId}/matches/${matchId}`, { method: 'DELETE' })
  }

  addCompetitionRule(competitionId: string, body: { name: string; roundIds: string[]; highestScores: number; minimumScores: number; aggregation: string }): Promise<CompetitionScoreRule> {
    return this.request(`/api/competitions/${competitionId}/scoring-rules`, { method: 'POST', body: JSON.stringify(body) })
  }

  updateCompetitionRule(competitionId: string, ruleId: string, body: { name: string; roundIds: string[]; highestScores: number; minimumScores: number; aggregation: string }): Promise<CompetitionScoreRule> {
    return this.request(`/api/competitions/${competitionId}/scoring-rules/${ruleId}`, { method: 'PUT', body: JSON.stringify(body) })
  }

  deleteCompetitionRule(competitionId: string, ruleId: string) {
    return this.request(`/api/competitions/${competitionId}/scoring-rules/${ruleId}`, { method: 'DELETE' })
  }

  reorderCompetitionRules(competitionId: string, ruleIds: string[]) {
    return this.request(`/api/competitions/${competitionId}/scoring-rules/order`, { method: 'PUT', body: JSON.stringify({ ruleIds }) })
  }

  fetchCompetitionResults(competitionId: string): Promise<CompetitionResultsDocument> {
    return this.request(`/api/competitions/${competitionId}/results`)
  }

  async downloadCompetitionExport(competitionId: string, language: Language): Promise<{ blob: Blob; filename: string }> {
    const response = await fetch(`${apiBase}/api/competitions/${competitionId}/export.xlsx?language=${language}`, { headers: this.headers() })
    if (!response.ok) throw await readApiError(response)
    return { blob: await response.blob(), filename: filenameFromDisposition(response.headers.get('content-disposition'), 'competition.xlsx') }
  }

  // Publishes (published=true) or unpublishes the results at /results/{slug}; the API normalizes the slug and rejects a
  // taken or empty one (error codes PUBLISHED_SLUG_TAKEN / PUBLISHED_SLUG_INVALID) without saving anything.
  // includeActiveMatches: whether the published results already show matches that are still open (active).
  setMatchPublication(id: string, published: boolean, slug: string, includeActiveMatches: boolean): Promise<{ publishedSlug: string | null; includeActiveMatches: boolean }> {
    return this.request(`/api/matches/${id}/publication`, { method: 'PUT', body: JSON.stringify({ published, slug, includeActiveMatches }) })
  }

  setCompetitionPublication(id: string, published: boolean, slug: string, includeActiveMatches: boolean): Promise<{ publishedSlug: string | null; includeActiveMatches: boolean }> {
    return this.request(`/api/competitions/${id}/publication`, { method: 'PUT', body: JSON.stringify({ published, slug, includeActiveMatches }) })
  }

  updateMatch(id: string, body: MatchUpdateInput) {
    return this.request(`/api/matches/${id}`, { method: 'PUT', body: JSON.stringify(body) })
  }

  setMatchOpen(id: string, isOpen: boolean): Promise<Match> {
    return this.request(`/api/matches/${id}/open`, { method: 'PUT', body: JSON.stringify({ isOpen }) })
  }

  deleteMatch(id: string) {
    return this.request(`/api/matches/${id}`, { method: 'DELETE' })
  }

  deactivateAllMatches() {
    return this.request('/api/matches/deactivate-all', { method: 'POST' })
  }

  fetchMatchParticipants(matchId: string): Promise<MatchParticipant[]> {
    return this.request(`/api/matches/${matchId}/participants`)
  }

  addMatchParticipant(matchId: string, body: { participantListMemberId?: string | null; lastName: string; fullName: string; federationNumber?: string | null; categories: Record<string, number> }): Promise<MatchParticipant> {
    return this.request(`/api/matches/${matchId}/participants`, { method: 'POST', body: JSON.stringify(body) })
  }

  updateMatchParticipant(matchId: string, participantId: string, body: { participantListMemberId?: string | null; lastName: string; fullName: string; federationNumber?: string | null; categories: Record<string, number> }): Promise<MatchParticipant> {
    return this.request(`/api/matches/${matchId}/participants/${participantId}`, { method: 'PUT', body: JSON.stringify(body) })
  }

  removeMatchParticipant(matchId: string, participantId: string) {
    return this.request(`/api/matches/${matchId}/participants/${participantId}`, { method: 'DELETE' })
  }

  assignParticipantDevice(matchId: string, participantId: string, deviceId: string | null) {
    return this.request(`/api/matches/${matchId}/participants/${participantId}/device`, { method: 'PUT', body: JSON.stringify({ deviceId }) })
  }

  updateParticipantLane(matchId: string, participantId: string, lane: string | null) {
    return this.request(`/api/matches/${matchId}/participants/${participantId}/lane`, { method: 'PUT', body: JSON.stringify({ lane }) })
  }

  enterScore(matchId: string, participantId: string, body: { end: number; arrow: number; keyId: string; value: number }) {
    return this.request(`/api/matches/${matchId}/participants/${participantId}/scores`, { method: 'POST', body: JSON.stringify(body) })
  }

  signMatchParticipant(matchId: string, participantId: string, body: { archerSignatureDataUrl?: string | null; markerSignatureDataUrl?: string | null }): Promise<MatchParticipant> {
    return this.request(`/api/matches/${matchId}/participants/${participantId}/sign`, { method: 'POST', body: JSON.stringify(body) })
  }

  unsignMatchParticipant(matchId: string, participantId: string): Promise<MatchParticipant> {
    return this.request(`/api/matches/${matchId}/participants/${participantId}/unsign`, { method: 'POST' })
  }

  // Signature images are not part of the participant payloads; fetch them only where they're rendered.
  fetchParticipantSignature(matchId: string, participantId: string): Promise<MatchParticipantSignature> {
    return this.request(`/api/matches/${matchId}/participants/${participantId}/signature`)
  }

  fetchMatchSignatures(matchId: string, participantIds: string[]): Promise<MatchParticipantSignature[]> {
    const query = participantIds.map((id) => `participantIds=${encodeURIComponent(id)}`).join('&')
    return this.request(`/api/matches/${matchId}/signatures?${query}`)
  }

  fetchMatchResults(matchId: string) {
    return this.request(`/api/matches/${matchId}/results`)
  }

  fetchMatchLiveScoringPage(matchId: string, scope: string): Promise<LiveScoringPage> {
    return this.request(`/api/matches/${matchId}/live-scoring/${encodeURIComponent(scope)}`)
  }

  addDevice(matchId: string, body: { name: string }): Promise<ScoreDevice> {
    return this.request(`/api/matches/${matchId}/devices`, { method: 'POST', body: JSON.stringify(body) })
  }

  renameDevice(matchId: string, deviceId: string, name: string): Promise<ScoreDevice> {
    return this.request(`/api/matches/${matchId}/devices/${deviceId}`, { method: 'PUT', body: JSON.stringify({ name }) })
  }

  reorderDevices(matchId: string, deviceIds: string[]) {
    return this.request(`/api/matches/${matchId}/devices/order`, { method: 'PUT', body: JSON.stringify({ deviceIds }) })
  }

  reorderDeviceParticipants(matchId: string, deviceId: string, participantIds: string[]) {
    return this.request(`/api/matches/${matchId}/devices/${deviceId}/participants/order`, { method: 'PUT', body: JSON.stringify({ participantIds }) })
  }

  deleteDevice(matchId: string, deviceId: string) {
    return this.request(`/api/matches/${matchId}/devices/${deviceId}`, { method: 'DELETE' })
  }

  addLiveScope(matchId: string, body: { scope: string; groupByCategoryIds: string[]; includeAverage: boolean; includeGroupScores: boolean; includeEqualizers: boolean; includePersonalBest: boolean; displayCategoryIds: string[] }) {
    return this.request(`/api/matches/${matchId}/live-scopes`, { method: 'POST', body: JSON.stringify(body) })
  }

  deleteLiveScope(matchId: string, scopeId: string) {
    return this.request(`/api/matches/${matchId}/live-scopes/${scopeId}`, { method: 'DELETE' })
  }

  fetchScopeConflicts(matchId: string): Promise<ScopeConflict[]> {
    return this.request(`/api/matches/${matchId}/scope-conflicts`)
  }

  claimScope(matchId: string) {
    return this.request(`/api/matches/${matchId}/claim-scope`, { method: 'POST' })
  }

  async downloadMatchExport(matchId: string, language: Language): Promise<{ blob: Blob; filename: string }> {
    const response = await fetch(`${apiBase}/api/matches/${matchId}/export.csv?language=${language}`, { headers: this.headers() })
    if (!response.ok) throw await readApiError(response)
    return { blob: await response.blob(), filename: filenameFromDisposition(response.headers.get('content-disposition'), 'export.csv') }
  }

  async downloadLaneAssignmentExport(matchId: string, language: Language): Promise<{ blob: Blob; filename: string }> {
    const response = await fetch(`${apiBase}/api/matches/${matchId}/lanes.xlsx?language=${language}`, { headers: this.headers() })
    if (!response.ok) throw await readApiError(response)
    return { blob: await response.blob(), filename: filenameFromDisposition(response.headers.get('content-disposition'), 'lanes.xlsx') }
  }

  fetchProfile(): Promise<Profile> {
    return this.request('/api/auth/me')
  }

  updateProfile(body: { displayName?: string | null; email?: string | null }): Promise<Profile> {
    return this.request('/api/auth/me', { method: 'PUT', body: JSON.stringify(body) })
  }

  changePassword(currentPassword: string, newPassword: string) {
    return this.request('/api/auth/change-password', { method: 'POST', body: JSON.stringify({ currentPassword, newPassword }) })
  }

  selectTenant(tenantId: string): Promise<{ token: string; expiresAt: string }> {
    return this.request('/api/auth/select-tenant', { method: 'POST', body: JSON.stringify({ tenantId }) })
  }

  fetchCurrentTenant(): Promise<Tenant> {
    return this.request('/api/tenants/current')
  }

  fetchChildTenants(): Promise<Tenant[]> {
    return this.request('/api/tenants/children')
  }

  fetchChildTenant(id: string): Promise<Tenant> {
    return this.request(`/api/tenants/children/${id}`)
  }

  createChildTenant(body: { name: string; logoUrl?: string | null; parentTenantId: string; defaultNarrowcastScope?: string | null }): Promise<Tenant> {
    return this.request('/api/tenants', { method: 'POST', body: JSON.stringify(body) })
  }

  updateChildTenant(id: string, body: { name: string; logoUrl?: string | null; defaultNarrowcastScope?: string | null }): Promise<Tenant> {
    return this.request(`/api/tenants/children/${id}`, { method: 'PUT', body: JSON.stringify(body) })
  }

  fetchDefaultScopeSettings(): Promise<DefaultScopeSettings> {
    return this.request('/api/tenants/current/default-scope')
  }

  updateDefaultNarrowcastScope(defaultNarrowcastScope: string | null): Promise<DefaultScopeSettings> {
    return this.request('/api/tenants/current/default-scope', { method: 'PUT', body: JSON.stringify({ defaultNarrowcastScope }) })
  }

  updateScorekeeperBaseUrl(scorekeeperBaseUrl: string | null): Promise<Tenant> {
    return this.request('/api/tenants/current/scorekeeper-url', { method: 'PUT', body: JSON.stringify({ scorekeeperBaseUrl }) })
  }

  fetchAccounts(): Promise<Account[]> {
    return this.request('/api/accounts')
  }

  createAccount(body: { username: string }): Promise<Account> {
    return this.request('/api/accounts', { method: 'POST', body: JSON.stringify(body) })
  }

  fetchAccount(id: string): Promise<Account> {
    return this.request(`/api/accounts/${id}`)
  }

  updateAccount(id: string, body: { username: string; password?: string; displayName?: string | null; email?: string | null; authorization: string }): Promise<Account> {
    return this.request(`/api/accounts/${id}`, { method: 'PUT', body: JSON.stringify(body) })
  }

  deleteChildTenant(id: string) {
    return this.request(`/api/tenants/${id}`, { method: 'DELETE' })
  }

  fetchCategories(): Promise<Category[]> {
    return this.request('/api/categories')
  }

  createCategory(name: string): Promise<Category> {
    return this.request('/api/categories', { method: 'POST', body: JSON.stringify({ name }) })
  }

  updateCategory(categoryId: string, name: string, apiName: string | null): Promise<Category> {
    return this.request(`/api/categories/${categoryId}`, { method: 'PUT', body: JSON.stringify({ name, apiName }) })
  }

  addCategoryValue(categoryId: string, valueId: number, name: string) {
    return this.request(`/api/categories/${categoryId}/values`, { method: 'POST', body: JSON.stringify({ valueId, name }) })
  }

  updateCategoryValue(categoryId: string, valueId: number, name: string) {
    return this.request(`/api/categories/${categoryId}/values/${valueId}`, { method: 'PUT', body: JSON.stringify({ name }) })
  }

  deleteCategoryValue(categoryId: string, valueId: number) {
    return this.request(`/api/categories/${categoryId}/values/${valueId}`, { method: 'DELETE' })
  }

  deleteCategory(categoryId: string) {
    return this.request(`/api/categories/${categoryId}`, { method: 'DELETE' })
  }

  fetchParticipantLists(): Promise<ParticipantListSummary[]> {
    return this.request('/api/participant-lists?includeInactive=true')
  }

  fetchParticipantList(id: string): Promise<ParticipantList> {
    return this.request(`/api/participant-lists/${id}`)
  }

  createParticipantList(body: { name: string; isActive: boolean }): Promise<ParticipantList> {
    return this.request('/api/participant-lists', { method: 'POST', body: JSON.stringify(body) })
  }

  updateParticipantList(id: string, body: { name: string; isActive: boolean }): Promise<ParticipantList> {
    return this.request(`/api/participant-lists/${id}`, { method: 'PUT', body: JSON.stringify(body) })
  }

  deleteParticipantList(id: string) {
    return this.request(`/api/participant-lists/${id}`, { method: 'DELETE' })
  }

  addParticipantMember(listId: string, body: { lastName: string; fullName: string; federationNumber?: string | null; categories: Record<string, number>; isActive: boolean }) {
    return this.request(`/api/participant-lists/${listId}/members`, { method: 'POST', body: JSON.stringify(body) })
  }

  // updatePersonalBests: also move the personal-best entries from the member's current federation number to the new one.
  updateParticipantMember(listId: string, memberId: string, body: { lastName: string; fullName: string; federationNumber?: string | null; categories: Record<string, number>; isActive: boolean }, updatePersonalBests = false) {
    const query = updatePersonalBests ? '?updatePersonalBests=true' : ''
    return this.request(`/api/participant-lists/${listId}/members/${memberId}${query}`, { method: 'PUT', body: JSON.stringify(body) })
  }

  fetchMemberPersonalBests(listId: string, memberId: string): Promise<MemberPersonalBestEntries> {
    return this.request(`/api/participant-lists/${listId}/members/${memberId}/personal-bests`)
  }

  async generateFederationNumber(): Promise<string> {
    const result: { federationNumber: string } = await this.request('/api/participant-lists/federation-numbers/generate', { method: 'POST' })
    return result.federationNumber
  }

  deleteParticipantMember(listId: string, memberId: string) {
    return this.request(`/api/participant-lists/${listId}/members/${memberId}`, { method: 'DELETE' })
  }

  async downloadParticipantListExport(listId: string, language: Language): Promise<{ blob: Blob; filename: string }> {
    const response = await fetch(`${apiBase}/api/participant-lists/${listId}/export.xlsx?language=${language}`, { headers: { Authorization: `Bearer ${this.getToken()}` } })
    if (!response.ok) throw await readApiError(response)
    return { blob: await response.blob(), filename: filenameFromDisposition(response.headers.get('content-disposition'), 'participants.xlsx') }
  }

  async importParticipantList(listId: string, file: File): Promise<{ created: number; updated: number; warnings: string[] }> {
    const formData = new FormData()
    formData.append('file', file)
    const response = await fetch(`${apiBase}/api/participant-lists/${listId}/import.xlsx`, { method: 'POST', headers: { Authorization: `Bearer ${this.getToken()}` }, body: formData })
    if (response.status === 401) this.onUnauthorized()
    if (!response.ok) throw await readApiError(response)
    return response.json()
  }

  fetchTemplates(): Promise<MatchTemplate[]> {
    return this.request('/api/match-templates')
  }

  createTemplate(body: { name: string; participantListId?: string | null; allowFreeParticipants: boolean; deviceSelectionMode: string; signatureMode: string; configurationJson: string; personalBestClassifier?: string | null }): Promise<MatchTemplate> {
    return this.request('/api/match-templates', { method: 'POST', body: JSON.stringify(body) })
  }

  updateTemplate(id: string, body: { name: string; participantListId?: string | null; allowFreeParticipants: boolean; deviceSelectionMode: string; signatureMode: string; configurationJson: string; personalBestClassifier?: string | null }): Promise<MatchTemplate> {
    return this.request(`/api/match-templates/${id}`, { method: 'PUT', body: JSON.stringify(body) })
  }

  deleteTemplate(id: string) {
    return this.request(`/api/match-templates/${id}`, { method: 'DELETE' })
  }

  fetchPersonalBestStatus(): Promise<PersonalBestStatus> {
    return this.request('/api/personal-best/status')
  }

  enablePersonalBest(): Promise<PersonalBestStatus> {
    return this.request('/api/personal-best/enable', { method: 'POST' })
  }

  disablePersonalBest(): Promise<PersonalBestStatus> {
    return this.request('/api/personal-best/disable', { method: 'POST' })
  }

  fetchPersonalBestClassifiers(): Promise<string[]> {
    return this.request('/api/personal-best/classifiers')
  }

  savePersonalBestClassifiers(classifiers: string[]): Promise<string[]> {
    return this.request('/api/personal-best/classifiers', { method: 'PUT', body: JSON.stringify({ classifiers }) })
  }

  fetchPersonalBestDisciplines(): Promise<PersonalBestDiscipline[]> {
    return this.request('/api/personal-best/disciplines')
  }

  fetchPersonalBestAvailableValues(): Promise<PersonalBestAvailableValue[]> {
    return this.request('/api/personal-best/disciplines/available-values')
  }

  savePersonalBestDisciplines(disciplines: { id?: string | null; name: string; values: PersonalBestDisciplineValueRef[] }[]): Promise<PersonalBestDiscipline[]> {
    return this.request('/api/personal-best/disciplines', { method: 'PUT', body: JSON.stringify({ disciplines }) })
  }

  fetchPersonalBestExportConfig(): Promise<PersonalBestExportConfig> {
    return this.request('/api/personal-best/export-config')
  }

  savePersonalBestExportConfig(body: { exportMode: PersonalBestExportMode; tableName: string; columns: { columnName: string; field: PersonalBestExportField; dateFormat?: PersonalBestDateFormat | null }[] }): Promise<PersonalBestExportConfig> {
    return this.request('/api/personal-best/export-config', { method: 'PUT', body: JSON.stringify(body) })
  }

  fetchPersonalBestImportConfig(): Promise<PersonalBestImportConfig> {
    return this.request('/api/personal-best/import-config')
  }

  savePersonalBestImportConfig(body: PersonalBestImportConfig): Promise<PersonalBestImportConfig> {
    return this.request('/api/personal-best/import-config', { method: 'PUT', body: JSON.stringify(body) })
  }

  async importPersonalBestList(file: File): Promise<PersonalBestImportResult> {
    const formData = new FormData()
    formData.append('file', file)
    const response = await fetch(`${apiBase}/api/personal-best/import`, { method: 'POST', headers: { Authorization: `Bearer ${this.getToken()}` }, body: formData })
    if (response.status === 401) this.onUnauthorized()
    if (!response.ok) throw await readApiError(response)
    return response.json()
  }

  resolvePersonalBestConflicts(batchId: string, resolutions: PersonalBestConflictResolution[]) {
    return this.request(`/api/personal-best/import/${batchId}/resolve`, { method: 'POST', body: JSON.stringify({ resolutions }) })
  }

  async downloadPersonalBestExport(): Promise<{ blob: Blob; filename: string }> {
    const response = await fetch(`${apiBase}/api/personal-best/export.xlsx`, { headers: { Authorization: `Bearer ${this.getToken()}` } })
    if (!response.ok) throw await readApiError(response)
    return { blob: await response.blob(), filename: filenameFromDisposition(response.headers.get('content-disposition'), 'personal-best-updates.xlsx') }
  }

  fetchPersonalBestLog(): Promise<PersonalBestLogRow[]> {
    return this.request('/api/personal-best/log')
  }

  async downloadBackupExport(includeSubTenants: boolean): Promise<{ blob: Blob; filename: string }> {
    const response = await fetch(`${apiBase}/api/backup/export`, { method: 'POST', headers: this.headers(), body: JSON.stringify({ includeSubTenants }) })
    if (response.status === 401) this.onUnauthorized()
    if (!response.ok) throw await readApiError(response)
    return { blob: await response.blob(), filename: filenameFromDisposition(response.headers.get('content-disposition'), 'backup.zip') }
  }

  async restoreBackup(file: File): Promise<RestoreBackupResult> {
    const formData = new FormData()
    formData.append('file', file)
    const response = await fetch(`${apiBase}/api/backup/restore`, { method: 'POST', headers: { Authorization: `Bearer ${this.getToken()}` }, body: formData })
    if (response.status === 401) this.onUnauthorized()
    if (!response.ok) throw await readApiError(response)
    return response.json()
  }
}

export async function login(username: string, password: string): Promise<{ token: string }> {
  const response = await fetch(`${apiBase}/api/auth/login`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ username, password }) })
  if (!response.ok) throw await readApiError(response)
  return response.json()
}

// Anonymous: published results need no login. Returns null when nothing is published under the slug.
export async function fetchPublishedResults(slug: string): Promise<PublishedResults | null> {
  const response = await fetch(`${apiBase}/published-results/${encodeURIComponent(slug)}`)
  if (response.status === 404) return null
  if (!response.ok) throw await readApiError(response)
  return response.json()
}

// Anonymous system health for the /status page. A 503 still carries the report (some check failed), so both are read.
// Sending the session token (when there is one) lets a root-tenant administrator see each check's details; an expired
// or other token simply gets the anonymous view, the endpoint never answers 401.
export async function fetchSystemHealth(token: string | null): Promise<SystemHealthReport> {
  const response = await fetch(`${apiBase}/api/health`, { headers: token ? { Authorization: `Bearer ${token}` } : {} })
  if (response.ok || response.status === 503) return response.json()
  throw await readApiError(response)
}

export async function fetchLiveScoringMatches(scope: string): Promise<LiveScoringMatch[]> {
  const response = await fetch(`${apiBase}/live-scoring/match/${encodeURIComponent(scope)}`)
  if (!response.ok) throw await readApiError(response)
  return response.json()
}

export async function fetchLiveScoringPage(scope: string, matchId: string): Promise<LiveScoringPage> {
  const response = await fetch(`${apiBase}/live-scoring/match/${encodeURIComponent(scope)}/${encodeURIComponent(matchId)}`)
  if (!response.ok) throw await readApiError(response)
  return response.json()
}

// scorekeeperBaseUrl is the tenant's optional override for where the scorekeeper app is hosted; without it
// the app is assumed to live at /scores on this web UI's own origin.
export function scorekeeperUrl(tenantId: string, matchId: string, deviceId: string, language: Language, scorekeeperBaseUrl?: string | null): string {
  const apiUrl = `${apiBase}/scorekeeper/${tenantId}/${matchId}/${deviceId}`
  const languageCode = language === 'nl' ? 'NL' : 'EN'
  const base = typeof window === 'undefined' ? apiBase : window.location.origin
  const scoresUrl = scorekeeperBaseUrl ? new URL(scorekeeperBaseUrl) : new URL('/scores', base)
  scoresUrl.searchParams.set('api', apiUrl)
  scoresUrl.searchParams.set('language', languageCode)
  return scoresUrl.toString()
}
