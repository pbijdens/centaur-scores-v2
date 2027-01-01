<script lang="ts">
  import { onMount } from 'svelte'
  import { ApiClient, login } from './lib/api'
  import {
    accounts,
    categories,
    childTenants,
    competitions,
    currentTenant,
    defaultScopeSettings,
    matches,
    participantLists,
    personalBestStatus,
    profile,
    templates,
    loadData as loadAllData,
    loadProfile,
    loadMatchesList as fetchMatchesList,
    loadCompetitionsList as fetchCompetitionsList,
    loadAccounts as fetchAccountsList,
    loadChildTenants as fetchChildTenantsList,
    refreshCategories as fetchCategoriesList,
    refreshParticipantLists as fetchParticipantListsList,
    refreshPersonalBestStatus as fetchPersonalBestStatus,
    refreshTemplates as fetchTemplatesList,
    refreshDefaultScopeSettings as fetchDefaultScopeSettings,
    refreshCurrentTenant as fetchCurrentTenant
  } from './lib/data'
  import { labelForError } from './lib/errors'
  import { translationsFor } from './lib/i18n'
  import { accountPath, categoryPath, competitionPath, competitionResultsPath, matchAddParticipantsPath, matchDevicesPath, matchParticipantEditPath, matchParticipantPath, matchParticipantReplacePath, matchParticipantScorePath, matchPath, navigateTo, participantListPath, participantMemberPath, resolveRoute, templatePath, tenantPath } from './lib/router'
  import type { MatchHeaderHandlers } from './lib/pageActions'
  import { isSessionWatchActive } from './lib/sessionWatch'
  import type { Account, Category, Competition, Language, Match, MatchTemplate, ParticipantList, ParticipantListMember, ParticipantListSummary, TenantAccess, Tenant, View } from './lib/types'
  import AccountEditView from './lib/views/AccountEditView.svelte'
  import AccountsView from './lib/views/AccountsView.svelte'
  import BackupRestoreView from './lib/views/BackupRestoreView.svelte'
  import AppHeader from './lib/AppHeader.svelte'
  import CategoriesView from './lib/views/CategoriesView.svelte'
  import CategoryDetailView from './lib/views/CategoryDetailView.svelte'
  import CompetitionDetailView from './lib/views/CompetitionDetailView.svelte'
  import CompetitionResultsView from './lib/views/CompetitionResultsView.svelte'
  import CompetitionsView from './lib/views/CompetitionsView.svelte'
  import HomeView from './lib/views/HomeView.svelte'
  import LoginView from './lib/views/LoginView.svelte'
  import LiveScoringView from './lib/views/LiveScoringView.svelte'
  import MatchAddParticipantsView from './lib/views/MatchAddParticipantsView.svelte'
  import MatchDetailView from './lib/views/MatchDetailView.svelte'
  import MatchDevicesView from './lib/views/MatchDevicesView.svelte'
  import MatchLaneEditorView from './lib/views/MatchLaneEditorView.svelte'
  import MatchesView from './lib/views/MatchesView.svelte'
  import MatchMetadataEditView from './lib/views/MatchMetadataEditView.svelte'
  import MatchParticipantEditView from './lib/views/MatchParticipantEditView.svelte'
  import MatchParticipantReplaceView from './lib/views/MatchParticipantReplaceView.svelte'
  import MatchParticipantScoreView from './lib/views/MatchParticipantScoreView.svelte'
  import MatchParticipantView from './lib/views/MatchParticipantView.svelte'
  import MatchPrintView from './lib/views/MatchPrintView.svelte'
  import MatchQrCodesView from './lib/views/MatchQrCodesView.svelte'
  import MatchResultsScopeView from './lib/views/MatchResultsScopeView.svelte'
  import NoTenantAccessView from './lib/views/NoTenantAccessView.svelte'
  import ParticipantListDetailView from './lib/views/ParticipantListDetailView.svelte'
  import ParticipantListsView from './lib/views/ParticipantListsView.svelte'
  import ParticipantMemberView from './lib/views/ParticipantMemberView.svelte'
  import PersonalBestClassifiersView from './lib/views/PersonalBestClassifiersView.svelte'
  import PersonalBestDisciplinesView from './lib/views/PersonalBestDisciplinesView.svelte'
  import PersonalBestExportConfigView from './lib/views/PersonalBestExportConfigView.svelte'
  import PersonalBestImportConfigView from './lib/views/PersonalBestImportConfigView.svelte'
  import PersonalBestLogView from './lib/views/PersonalBestLogView.svelte'
  import PersonalBestView from './lib/views/PersonalBestView.svelte'
  import ProfileView from './lib/views/ProfileView.svelte'
  import PublishedResultsView from './lib/views/PublishedResultsView.svelte'
  import StatusView from './lib/views/StatusView.svelte'
  import SelectTenantView from './lib/views/SelectTenantView.svelte'
  import SessionExpiryWatcher from './lib/SessionExpiryWatcher.svelte'
  import TemplateEditView from './lib/views/TemplateEditView.svelte'
  import TemplatesView from './lib/views/TemplatesView.svelte'
  import TenantEditView from './lib/views/TenantEditView.svelte'
  import TenantSettingsView from './lib/views/TenantSettingsView.svelte'
  import TenantsView from './lib/views/TenantsView.svelte'

  let loggedIn = localStorage.getItem('centaur-token') !== null
  let token = localStorage.getItem('centaur-token') ?? ''
  let tenant = localStorage.getItem('centaur-tenant') ?? ''
  let tenantAccessError = false
  let sessionReady = false
  let username = ''
  let password = ''
  let language = (localStorage.getItem('centaur-language') ?? 'nl') as Language
  let view: View = 'home'
  let selectedMatch: Match | null = null
  let matchSourceList: ParticipantList | null = null
  let selectedList: ParticipantList | null = null
  let loginError = ''
  let loading = false
  let selectedTenantId: string | null = null
  let selectedAccountId: string | null = null
  let selectedCategoryId: string | null = null
  let selectedListId: string | null = null
  let selectedMemberId: string | null = null
  let selectedTemplateId: string | null = null
  let selectedMatchId: string | null = null
  let selectedParticipantId: string | null = null
  let selectedCompetitionId: string | null = null
  let selectedCompetition: Competition | null = null
  let narrowcastScope: string | null = null
  let publishedSlug: string | null = null
  let selectedResultsScope: string | null = null
  // Set by beginAddParticipantToList() when a free match participant's "Add to {list}" button
  // detours into the add-member screen, and by beginEditSharedDetails() when a linked participant's
  // "Edit shared details" menu item detours into the edit-member screen; consumed by
  // onMemberSaved()/onMemberBack() to prefill the form (add flow only), return to the originating
  // match participant, and - only when link is true (the add flow; edit-shared-details already
  // points at the right member, nothing to (re)link) - update its participantListMemberId. Cleared
  // on every other entry into the add/edit-member screen (addMember(), openMember()) so it never
  // leaks into an unrelated add/edit.
  let pendingParticipantLink: { matchId: string; participantId: string; link: boolean } | null = null
  let memberPrefill: { fullName: string; federationNumber: string | null; categories: Record<string, number> } | null = null

  $: t = translationsFor(language)
  $: isAdmin = $profile?.authorization === 'Administrator'
  $: canManage = isAdmin || $profile?.authorization === 'Manager'
  $: headerUsername = $profile?.displayName || $profile?.username || username
  $: showPersonalBestButton = $personalBestStatus !== null && (!$personalBestStatus.enabled || $personalBestStatus.ownedHere)
  $: effectiveDefaultNarrowcastScope = $defaultScopeSettings?.effectiveValue ?? 'all'
  $: sessionWatchActive = isSessionWatchActive({ token, loggedIn, sessionReady, tenantAccessError, view })
  $: homeQuickLinks = (
    [
      { path: 'categories', icon: '🏷️', title: t.homeTileCategoriesTitle, description: t.homeTileCategoriesDescription },
      { path: 'participants', icon: '👥', title: t.homeTileParticipantsTitle, description: t.homeTileParticipantsDescription },
      { path: 'templates', icon: '📋', title: t.homeTileTemplatesTitle, description: t.homeTileTemplatesDescription }
    ]
  ).concat(showPersonalBestButton ? [{ path: 'personal-best', icon: '🏆', title: t.personalBest, description: t.homeTilePersonalBestDescription }] : [])
    .concat(canManage ? [{ path: 'tenant-settings', icon: '⚙️', title: t.tenantSettings, description: t.homeTileTenantSettingsDescription }] : [])
    .concat(isAdmin ? [
      { path: 'accounts', icon: '👤', title: t.accounts, description: t.homeTileAccountsDescription },
      { path: 'tenants', icon: '🏢', title: t.tenants, description: t.homeTileTenantsDescription },
      { path: 'backup-restore', icon: '💾', title: t.backupRestore, description: t.homeTileBackupRestoreDescription }
    ] : [])
  $: selectedCategory = $categories.find((category) => category.id === selectedCategoryId) ?? null
  $: selectedMember = selectedMemberId && selectedMemberId !== 'new' ? selectedList?.members.find((member) => member.id === selectedMemberId) ?? null : null
  $: selectedTemplate = $templates.find((template) => template.id === selectedTemplateId) ?? null
  $: selectedParticipant = selectedMatch?.participants?.find((participant) => participant.id === selectedParticipantId) ?? null
  // The public results and status pages set their own title.
  $: if (view !== 'published-results' && view !== 'status') document.title = loggedIn && $currentTenant?.name ? `CentaurScores - ${$currentTenant.name}` : 'CentaurScores'

  const api = new ApiClient(() => token, signOut)

  // Match-level header actions, shared by the match page and every page below it (MatchPageHeader).
  const matchHeaderHandlers: MatchHeaderHandlers = {
    onToggleOpen: () => toggleSelectedMatch(),
    onDeleted: () => onMatchDeleted(),
    onCopied: (copy) => { loadMatchesList(); openMatch(copy) },
    onNavigate: (path) => navigate(path)
  }

  function resolveTenantSelection(authorizedForTenants: TenantAccess[]): string {
    if (authorizedForTenants.length === 1) return authorizedForTenants[0].tenantId
    const hint = localStorage.getItem('centaur-tenant')
    if (hint && authorizedForTenants.some((item) => item.tenantId === hint)) return hint
    return [...authorizedForTenants].sort((a, b) => a.tenantName.localeCompare(b.tenantName))[0].tenantId
  }

  // Runs identically on a fresh login and on a page refresh with an existing token: fetches the account's
  // authorized tenants, silently resolves one (single tenant / stored hint / alphabetical fallback), and
  // re-mints the token for it before the rest of the app's tenant-scoped data loads. This always calls
  // selectTenant() even when the stored token already carries a valid tenant - one cheap extra round trip
  // in exchange for a single code path that also self-heals if the account's tenant tree changed since the
  // token was minted.
  async function bootstrapSession() {
    if (!token) return
    loading = true
    tenantAccessError = false
    try {
      const fetchedProfile = await loadProfile(api)
      if (fetchedProfile.authorizedForTenants.length === 0) {
        tenantAccessError = true
        return
      }
      tenant = resolveTenantSelection(fetchedProfile.authorizedForTenants)
      const selected = await api.selectTenant(tenant)
      token = selected.token
      localStorage.setItem('centaur-token', token)
      localStorage.setItem('centaur-tenant', tenant)
      await loadAllData(api)
      sessionReady = true
      applyRoute()
    } catch {
      signOut()
    } finally { loading = false }
  }

  // The seeded default account still has its well-known password: keep the user on the profile page (which says why)
  // until it is changed. Re-evaluated on every route change, so links, the back button and typed URLs all land there.
  $: if (sessionReady && $profile?.mustChangePassword && view !== 'profile') navigate('/profile', true)

  async function onPasswordChanged() {
    const wasForced = !!$profile?.mustChangePassword
    await loadProfile(api)
    if (wasForced && !$profile?.mustChangePassword) navigate('/')
  }

  async function onTenantSelected(tenantId: string) {
    const result = await api.selectTenant(tenantId)
    token = result.token
    tenant = tenantId
    localStorage.setItem('centaur-token', token)
    localStorage.setItem('centaur-tenant', tenant)
    await loadAllData(api)
    navigate('/')
  }

  async function signIn() {
    try {
      const result = await login(username, password)
      token = result.token; loggedIn = true; loginError = ''
      localStorage.setItem('centaur-token', token)
      await bootstrapSession()
      navigate('/')
    } catch (error) { loginError = labelForError(error, t, 'signInError') }
  }

  function signOut() {
    localStorage.removeItem('centaur-token'); token = ''; loggedIn = false; username = ''; password = ''; loginError = ''; selectedMatch = null; sessionReady = false; tenantAccessError = false; navigate('/login', true)
  }

  function setLanguage(value: string) { language = value as Language; localStorage.setItem('centaur-language', value) }

  function openMatch(match: { id: string }) { navigate(matchPath(match.id)) }

  async function loadSelectedMatch(id: string) {
    const [match, participants] = await Promise.all([
      api.fetchMatch(id),
      api.fetchMatchParticipants(id)
    ])
    selectedMatch = { ...match, participants }
    matchSourceList = match.participantListId ? await api.fetchParticipantList(match.participantListId) : null
  }

  async function refreshSelectedMatch() {
    if (selectedMatchId) await loadSelectedMatch(selectedMatchId)
  }

  async function loadSelectedCompetition(id: string) {
    selectedCompetition = await api.fetchCompetition(id)
  }

  async function refreshSelectedCompetition() {
    if (selectedCompetitionId) await loadSelectedCompetition(selectedCompetitionId)
  }

  // CompetitionDetailView mutates settings/rounds/rules of the currently open competition, so refresh both
  // the full detail (shown on screen) and the lightweight list (shown on the competitions overview).
  async function onCompetitionChanged() {
    await Promise.all([refreshSelectedCompetition(), loadCompetitionsList()])
  }

  function openCompetition(competition: Competition) { navigate(competitionPath(competition.id)) }

  async function loadCompetitionsList() {
    await fetchCompetitionsList(api)
  }

  function onCompetitionDeleted() {
    navigate('/competitions')
    loadCompetitionsList()
  }

  function toggleSelectedMatch() {
    if (!selectedMatch) return
    api.setMatchOpen(selectedMatch.id, !selectedMatch.isOpen).then(() => { refreshSelectedMatch(); loadMatchesList() })
  }

  async function loadMatchesList() {
    await fetchMatchesList(api)
  }

  function deactivateAllMatches() {
    api.deactivateAllMatches().then(loadMatchesList)
  }

  function openParticipant(participantId: string) {
    if (selectedMatchId) navigate(matchParticipantPath(selectedMatchId, participantId))
  }

  function returnToSelectedMatch() {
    if (!selectedMatchId) return
    navigate(`/matches/${selectedMatchId}`)
    window.location.reload()
  }

  function onMatchDeleted() {
    navigate('/matches')
    loadMatchesList()
  }

  function openTenant(childTenant: Tenant) { navigate(tenantPath(childTenant.id)) }

  async function loadChildTenants() {
    await fetchChildTenantsList(api)
  }

  async function createChildTenant(name: string, defaultNarrowcastScope: string | null) {
    await api.createChildTenant({ name, parentTenantId: tenant, defaultNarrowcastScope })
    await loadChildTenants()
  }

  function onTenantDeleted() {
    navigate('/tenants')
    loadChildTenants()
  }

  function openAccount(account: Account) { navigate(accountPath(account.id)) }

  async function loadAccounts() {
    await fetchAccountsList(api)
  }

  function openCategory(category: Category) { navigate(categoryPath(category.id)) }

  async function refreshCategories() {
    await fetchCategoriesList(api)
  }

  function onCategoryDeleted() {
    navigate('/categories')
    refreshCategories()
  }

  function openList(list: ParticipantListSummary) { navigate(participantListPath(list.id)) }

  async function loadSelectedList(id: string) {
    selectedList = await api.fetchParticipantList(id)
  }

  async function refreshSelectedList() {
    if (selectedListId) await loadSelectedList(selectedListId)
  }

  async function refreshParticipantLists() {
    await fetchParticipantListsList(api)
  }

  // ParticipantListDetailView mutates settings/members of the currently open list, so refresh both
  // the full detail (shown on screen) and the lightweight summary (name/counts shown elsewhere).
  async function onParticipantListChanged() {
    await Promise.all([refreshSelectedList(), refreshParticipantLists()])
  }

  function onParticipantListDeleted() {
    navigate('/participants')
    refreshParticipantLists()
  }

  function openMember(memberId: string) {
    pendingParticipantLink = null
    memberPrefill = null
    if (selectedListId) navigate(participantMemberPath(selectedListId, memberId))
  }

  function addMember() {
    pendingParticipantLink = null
    memberPrefill = null
    if (selectedListId) navigate(`/participants/${selectedListId}/members/new`)
  }

  // Entry point for MatchParticipantView's "Add to {list}" button: detours a free participant
  // into the add-member screen, prefilled with their current details, and remembers where to
  // link the result back to.
  function beginAddParticipantToList(matchId: string, participant: { id: string; fullName: string; federationNumber?: string | null; categories: Record<string, number> }, listId: string) {
    pendingParticipantLink = { matchId, participantId: participant.id, link: true }
    memberPrefill = { fullName: participant.fullName, federationNumber: participant.federationNumber ?? null, categories: participant.categories }
    navigate(participantMemberPath(listId, 'new'))
  }

  // Entry point for MatchParticipantView's "Edit shared details" menu item: detours a linked
  // participant into editing its existing shared member record, then returns without relinking
  // (it's already linked to this member - only the shared fields changed).
  function beginEditSharedDetails(matchId: string, participantId: string, listId: string, memberId: string) {
    pendingParticipantLink = { matchId, participantId, link: false }
    memberPrefill = null
    navigate(participantMemberPath(listId, memberId))
  }

  function onMemberBack() {
    const pending = pendingParticipantLink
    pendingParticipantLink = null
    memberPrefill = null
    if (pending) navigate(matchParticipantPath(pending.matchId, pending.participantId))
    else if (selectedListId) navigate(`/participants/${selectedListId}`)
  }

  async function onMemberSaved(member: ParticipantListMember) {
    const pending = pendingParticipantLink
    pendingParticipantLink = null
    memberPrefill = null
    if (pending) {
      if (pending.link) await api.updateMatchParticipant(pending.matchId, pending.participantId, { participantListMemberId: member.id, lastName: member.lastName, fullName: member.fullName, federationNumber: member.federationNumber, categories: member.categories })
      navigate(matchParticipantPath(pending.matchId, pending.participantId))
      refreshParticipantLists()
      return
    }
    if (selectedListId) navigate(`/participants/${selectedListId}`)
    refreshParticipantLists()
  }

  function onMemberDeleted() {
    pendingParticipantLink = null
    memberPrefill = null
    if (selectedListId) navigate(`/participants/${selectedListId}`)
    refreshParticipantLists()
  }

  function openTemplate(template: MatchTemplate) { navigate(templatePath(template.id)) }

  async function refreshTemplates() {
    await fetchTemplatesList(api)
  }

  function onTemplateDeleted() {
    navigate('/templates')
    refreshTemplates()
  }

  async function refreshPersonalBestStatus() {
    await fetchPersonalBestStatus(api)
  }

  function navigate(path: string, replace = false) {
    const route = navigateTo(path, replace)
    applyRouteResult(route)
  }

  function applyRoute() {
    applyRouteResult(resolveRoute())
  }

  function applyRouteResult(route: ReturnType<typeof resolveRoute>) {
    if (route.invalid) { navigate('/', true); return }
    view = route.view
    narrowcastScope = route.view === 'narrowcast' ? route.scope ?? null : null
    publishedSlug = route.view === 'published-results' ? route.slug ?? null : null
    selectedResultsScope = route.view === 'match-results-scope' ? route.scope ?? null : null
    const matchScopedViews: View[] = ['match', 'match-metadata', 'match-devices', 'match-lane-editor', 'match-qr', 'match-print', 'match-results-scope', 'match-participant', 'match-participant-edit', 'match-participant-replace', 'match-participant-scores', 'match-add-participants']
    selectedMatchId = matchScopedViews.includes(route.view) ? route.matchId ?? null : null
    if (selectedMatchId) loadSelectedMatch(selectedMatchId)
    else { selectedMatch = null; matchSourceList = null }
    const competitionScopedViews: View[] = ['competition', 'competition-results']
    selectedCompetitionId = competitionScopedViews.includes(route.view) ? route.competitionId ?? null : null
    if (selectedCompetitionId) loadSelectedCompetition(selectedCompetitionId)
    else selectedCompetition = null
    const participantScopedViews: View[] = ['match-participant', 'match-participant-edit', 'match-participant-replace', 'match-participant-scores']
    selectedParticipantId = participantScopedViews.includes(route.view) ? route.participantId ?? null : null
    selectedTenantId = route.view === 'tenant' ? route.tenantId ?? null : null
    if (route.view === 'tenants') loadChildTenants()
    selectedAccountId = route.view === 'account' ? route.accountId ?? null : null
    if (route.view === 'accounts') loadAccounts()
    selectedCategoryId = route.view === 'category' ? route.categoryId ?? null : null
    selectedListId = route.view === 'participant-list' || route.view === 'participant' ? route.listId ?? null : null
    if (selectedListId) loadSelectedList(selectedListId)
    else selectedList = null
    selectedMemberId = route.view === 'participant' ? route.memberId ?? null : null
    selectedTemplateId = route.view === 'template' ? route.templateId ?? null : null
  }

  onMount(() => {
    const handlePopState = () => applyRoute()
    window.addEventListener('popstate', handlePopState)
    applyRoute()
    // Narrowcast displays, published results and the status page are anonymous: they never redirect to the login page.
    if (view !== 'narrowcast' && view !== 'published-results' && view !== 'status') {
      if (loggedIn) bootstrapSession()
      else if (location.pathname !== '/login') history.replaceState({}, '', '/login')
    }
    return () => window.removeEventListener('popstate', handlePopState)
  })
</script>

{#if sessionWatchActive}
  <SessionExpiryWatcher {token} labels={t} onExpired={signOut} />
{/if}

{#if view === 'narrowcast' && narrowcastScope}
  <LiveScoringView scope={narrowcastScope} />
{:else if view === 'status'}
  <StatusView {language} labels={t} onLanguageChange={setLanguage} />
{:else if view === 'published-results' && publishedSlug}
  {#key publishedSlug}
    <PublishedResultsView slug={publishedSlug} {language} labels={t} onLanguageChange={setLanguage} />
  {/key}
{:else if !loggedIn}
  <LoginView bind:username bind:password {loginError} {language} labels={t} onSubmit={signIn} onLanguageChange={setLanguage} />
{:else if tenantAccessError}
  <NoTenantAccessView labels={t} onLogout={signOut} />
{:else if !sessionReady}
  <p class="loading">{t.loadingTenantData}</p>
{:else}
  <div class="app-shell">
    <AppHeader username={headerUsername} {language} {view} labels={t} tenantName={$currentTenant?.name} tenantLogoUrl={$currentTenant?.logoUrl} showTenantSwitch={($profile?.authorizedForTenants?.length ?? 0) > 1} moreLinks={homeQuickLinks} onNavigate={navigate} onLanguageChange={setLanguage} onLogout={signOut} />
    <main class="content">
      {#if view === 'home'}
        <HomeView matches={$matches} competitions={$competitions} {language} labels={t} quickLinks={homeQuickLinks} onOpenMatch={openMatch} onNavigate={navigate} onDeactivateAll={deactivateAllMatches} />
      {:else if view === 'matches'}
        <MatchesView {api} matches={$matches} templates={$templates} defaultNarrowcastScope={effectiveDefaultNarrowcastScope} {language} labels={t} onOpenMatch={openMatch} onChanged={loadMatchesList} />
      {:else if view === 'match' && selectedMatch}
        {@const currentMatch = selectedMatch}
        <MatchDetailView {api} match={currentMatch} categories={$categories} {language} labels={t} headerHandlers={matchHeaderHandlers} onBack={() => navigate('/matches')} onAddParticipants={() => navigate(matchAddParticipantsPath(currentMatch.id))} onOpenParticipant={openParticipant} />
      {:else if view === 'match-add-participants' && selectedMatch}
        {@const currentMatch = selectedMatch}
        <MatchAddParticipantsView {api} match={currentMatch} categories={$categories} sourceList={matchSourceList} {language} labels={t} headerHandlers={matchHeaderHandlers} onBack={() => navigate(`/matches/${currentMatch.id}`)} onChanged={refreshSelectedMatch} />
      {:else if view === 'match-qr' && selectedMatch}
        {@const currentMatch = selectedMatch}
        <MatchQrCodesView {api} match={currentMatch} tenantId={tenant} scorekeeperBaseUrl={$currentTenant?.scorekeeperBaseUrl} {language} labels={t} headerHandlers={matchHeaderHandlers} onBack={() => navigate(matchPath(currentMatch.id))} />
      {:else if view === 'match-print' && selectedMatch}
        {@const currentMatch = selectedMatch}
        <MatchPrintView {api} match={currentMatch} categories={$categories} tenantLogoUrl={$currentTenant?.logoUrl} {language} labels={t} headerHandlers={matchHeaderHandlers} onBack={() => navigate(matchPath(currentMatch.id))} />
      {:else if view === 'match-results-scope' && selectedMatch && selectedResultsScope}
        {@const currentMatch = selectedMatch}
        {#key `${currentMatch.id}/${selectedResultsScope}`}
          <MatchResultsScopeView {api} match={currentMatch} scope={selectedResultsScope} {language} labels={t} headerHandlers={matchHeaderHandlers} onBack={() => navigate(matchPath(currentMatch.id))} />
        {/key}
      {:else if view === 'match-metadata' && selectedMatch}
        {@const currentMatch = selectedMatch}
        <MatchMetadataEditView {api} match={currentMatch} categories={$categories} participantLists={$participantLists} {language} labels={t} headerHandlers={matchHeaderHandlers} onBack={() => navigate(`/matches/${currentMatch.id}`)} onSaved={refreshSelectedMatch} />
      {:else if view === 'match-devices' && selectedMatch}
        {@const currentMatch = selectedMatch}
        <MatchDevicesView {api} match={currentMatch} categories={$categories} {language} labels={t} headerHandlers={matchHeaderHandlers} onBack={() => navigate(`/matches/${currentMatch.id}`)} onChanged={refreshSelectedMatch} onOpenParticipant={openParticipant} />
      {:else if view === 'match-lane-editor' && selectedMatch}
        {@const currentMatch = selectedMatch}
        {#key currentMatch.id}
          <MatchLaneEditorView {api} match={currentMatch} categories={$categories} labels={t} onClose={() => navigate(matchDevicesPath(currentMatch.id))} onChanged={refreshSelectedMatch} />
        {/key}
      {:else if view === 'match-participant' && selectedMatch && selectedParticipant}
        {@const currentMatch = selectedMatch}
        {@const currentParticipant = selectedParticipant}
        <MatchParticipantView
          {api}
          match={currentMatch}
          participant={currentParticipant}
          categories={$categories}
          sourceList={matchSourceList}
          {canManage}
          {language}
          labels={t}
          headerHandlers={matchHeaderHandlers}
          onBack={returnToSelectedMatch}
          onChanged={refreshSelectedMatch}
          onRemoved={() => navigate(`/matches/${currentMatch.id}`)}
          onAddToList={() => matchSourceList && beginAddParticipantToList(currentMatch.id, currentParticipant, matchSourceList.id)}
          onEditSharedDetails={() => matchSourceList && currentParticipant.participantListMemberId && beginEditSharedDetails(currentMatch.id, currentParticipant.id, matchSourceList.id, currentParticipant.participantListMemberId)}
          onEditDetails={() => navigate(matchParticipantEditPath(currentMatch.id, currentParticipant.id))}
          onChangeParticipant={() => navigate(matchParticipantReplacePath(currentMatch.id, currentParticipant.id))}
          onViewScores={() => navigate(matchParticipantScorePath(currentMatch.id, currentParticipant.id))}
        />
      {:else if view === 'match-participant-edit' && selectedMatch && selectedParticipant}
        {@const currentMatch = selectedMatch}
        {@const currentParticipant = selectedParticipant}
        <MatchParticipantEditView {api} match={currentMatch} participant={currentParticipant} categories={$categories} {language} labels={t} headerHandlers={matchHeaderHandlers} onBack={() => navigate(matchParticipantPath(currentMatch.id, currentParticipant.id))} onSaved={() => navigate(matchParticipantPath(currentMatch.id, currentParticipant.id))} />
      {:else if view === 'match-participant-replace' && selectedMatch && selectedParticipant}
        {@const currentMatch = selectedMatch}
        {@const currentParticipant = selectedParticipant}
        <MatchParticipantReplaceView {api} match={currentMatch} participant={currentParticipant} categories={$categories} sourceList={matchSourceList} {language} labels={t} headerHandlers={matchHeaderHandlers} onBack={() => navigate(matchParticipantPath(currentMatch.id, currentParticipant.id))} onSaved={() => navigate(matchParticipantPath(currentMatch.id, currentParticipant.id))} />
      {:else if view === 'match-participant-scores' && selectedMatch && selectedParticipant}
        {@const currentMatch = selectedMatch}
        {@const currentParticipant = selectedParticipant}
        <MatchParticipantScoreView {api} match={currentMatch} participant={currentParticipant} {canManage} {language} labels={t} headerHandlers={matchHeaderHandlers} onBack={() => navigate(matchParticipantPath(currentMatch.id, currentParticipant.id))} />
      {:else if view === 'competitions'}
        <CompetitionsView {api} competitions={$competitions} {language} labels={t} onOpenCompetition={openCompetition} onChanged={loadCompetitionsList} />
      {:else if view === 'competition-results' && selectedCompetitionId}
        {@const currentCompetitionId = selectedCompetitionId}
        {#key currentCompetitionId}
          <CompetitionResultsView {api} competitionId={currentCompetitionId} tenantLogoUrl={$currentTenant?.logoUrl} {canManage} {language} labels={t} onBack={() => navigate(competitionPath(currentCompetitionId))} />
        {/key}
      {:else if view === 'competition' && selectedCompetition}
        {@const currentCompetition = selectedCompetition}
        <CompetitionDetailView {api} competition={currentCompetition} categories={$categories} matches={$matches} {canManage} {language} labels={t} onBack={() => navigate('/competitions')} onChanged={onCompetitionChanged} onDeleted={onCompetitionDeleted} onCopied={(copy) => { loadCompetitionsList(); openCompetition(copy) }} onViewResults={() => navigate(competitionResultsPath(currentCompetition.id))} />
      {:else if view === 'profile'}
        <ProfileView {api} labels={t} mustChangePassword={!!$profile?.mustChangePassword} onPasswordChanged={onPasswordChanged} onBack={() => navigate('/')} />
      {:else if view === 'select-tenant'}
        <SelectTenantView authorizedForTenants={$profile?.authorizedForTenants ?? []} labels={t} onSelectTenant={onTenantSelected} onBack={() => navigate('/')} />
      {:else if view === 'tenants' && isAdmin}
        <TenantsView tenants={$childTenants} labels={t} onOpenTenant={openTenant} onCreateTenant={createChildTenant} onBack={() => navigate('/')} />
      {:else if view === 'tenant' && selectedTenantId && isAdmin}
        <TenantEditView {api} tenantId={selectedTenantId} labels={t} onBack={() => navigate('/tenants')} onDeleted={onTenantDeleted} />
      {:else if view === 'accounts' && isAdmin}
        <AccountsView {api} accounts={$accounts} labels={t} onOpenAccount={openAccount} onBack={() => navigate('/')} />
      {:else if view === 'account' && selectedAccountId && isAdmin}
        <AccountEditView {api} accountId={selectedAccountId} currentAccountId={$profile?.id ?? null} labels={t} onBack={() => navigate('/accounts')} />
      {:else if view === 'backup-restore' && isAdmin}
        <BackupRestoreView {api} labels={t} onBack={() => navigate('/')} />
      {:else if view === 'categories'}
        <CategoriesView {api} categories={$categories} labels={t} onOpenCategory={openCategory} onChanged={refreshCategories} onBack={() => navigate('/')} />
      {:else if view === 'category' && selectedCategory}
        <CategoryDetailView {api} category={selectedCategory} labels={t} onChanged={refreshCategories} onDeleted={onCategoryDeleted} onBack={() => navigate('/categories')} />
      {:else if view === 'participants'}
        <ParticipantListsView {api} lists={$participantLists} labels={t} onOpenList={openList} onChanged={refreshParticipantLists} onBack={() => navigate('/')} />
      {:else if view === 'participant-list' && selectedList}
        <ParticipantListDetailView {api} list={selectedList} categories={$categories} {language} {canManage} labels={t} onOpenMember={openMember} onAddMember={addMember} onChanged={onParticipantListChanged} onDeleted={onParticipantListDeleted} onBack={() => navigate('/participants')} />
      {:else if view === 'participant' && selectedListId}
        <ParticipantMemberView {api} listId={selectedListId} member={selectedMember} prefill={memberPrefill} categories={$categories} labels={t} {language} onBack={onMemberBack} onSaved={onMemberSaved} onDeleted={onMemberDeleted} />
      {:else if view === 'templates'}
        <TemplatesView {api} templates={$templates} participantLists={$participantLists} defaultNarrowcastScope={effectiveDefaultNarrowcastScope} labels={t} onOpenTemplate={openTemplate} onChanged={refreshTemplates} onBack={() => navigate('/')} />
      {:else if view === 'template' && selectedTemplate}
        <TemplateEditView {api} template={selectedTemplate} categories={$categories} participantLists={$participantLists} labels={t} onBack={() => navigate('/templates')} onSaved={refreshTemplates} onDeleted={onTemplateDeleted} />
      {:else if view === 'tenant-settings' && canManage}
        <TenantSettingsView {api} labels={t} onBack={() => navigate('/')} onSaved={() => Promise.all([fetchDefaultScopeSettings(api), fetchCurrentTenant(api)])} />
      {:else if view === 'personal-best'}
        <PersonalBestView {api} status={$personalBestStatus} labels={t} onBack={() => navigate('/')} onNavigate={navigate} onChanged={refreshPersonalBestStatus} />
      {:else if view === 'personal-best-classifiers'}
        <PersonalBestClassifiersView {api} labels={t} onBack={() => navigate('/personal-best')} />
      {:else if view === 'personal-best-disciplines'}
        <PersonalBestDisciplinesView {api} labels={t} onBack={() => navigate('/personal-best')} />
      {:else if view === 'personal-best-export-config'}
        <PersonalBestExportConfigView {api} labels={t} onBack={() => navigate('/personal-best')} />
      {:else if view === 'personal-best-import-config'}
        <PersonalBestImportConfigView {api} labels={t} onBack={() => navigate('/personal-best')} />
      {:else if view === 'personal-best-log'}
        <PersonalBestLogView {api} {language} labels={t} onBack={() => navigate('/personal-best')} />
      {/if}
      {#if loading}<p class="loading">{t.loadingTenantData}</p>{/if}
    </main>
  </div>
{/if}
