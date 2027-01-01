<script lang="ts">
  import { onDestroy, onMount } from 'svelte'
  import { ApiRequestError, fetchSystemHealth } from '../api'
  import type { Language, SystemHealthReport } from '../types'

  // Anonymous, standalone system status page (/status) - no login, no management chrome, like the published results
  // page. Anyone sees the overall status and each check's status (the API leaves the security checks out for them); the
  // stored session token, if any, adds the version for any signed-in user and per-check details for a root-tenant
  // administrator. The API caches a run for 15s, so the auto refresh is cheap.
  export let language: Language
  export let labels: Record<string, string>
  export let onLanguageChange: (language: string) => void

  const refreshIntervalMs = 60_000

  let report: SystemHealthReport | null = null
  let state: 'loading' | 'ready' | 'rate-limited' | 'error' = 'loading'
  let timer: ReturnType<typeof setInterval> | undefined

  $: checkedAt = report ? new Date(report.checkedAtUtc).toLocaleString(language === 'nl' ? 'nl-NL' : 'en-GB') : ''

  function checkLabel(name: string): string {
    return labels[`healthCheck_${name}`] ?? name
  }

  async function load() {
    if (!report) state = 'loading'
    try {
      report = await fetchSystemHealth(localStorage.getItem('centaur-token'))
      state = 'ready'
    } catch (error) {
      state = error instanceof ApiRequestError && error.status === 429 ? 'rate-limited' : 'error'
    }
  }

  onMount(() => {
    load()
    timer = setInterval(load, refreshIntervalMs)
  })

  onDestroy(() => clearInterval(timer))
</script>

<svelte:head>
  <meta name="robots" content="noindex, nofollow, noarchive" />
  <title>{labels.statusPageTitle} - CentaurScores</title>
</svelte:head>

<div class="status-shell">
  <div class="status-header">
    <div class="heading">
      <p class="eyebrow">CentaurScores</p>
      <h1>{labels.statusPageTitle}</h1>
    </div>
    <select class="language" aria-label="Language" value={language} on:change={(event) => onLanguageChange(event.currentTarget.value)}>
      <option value="nl">NL</option>
      <option value="en">EN</option>
    </select>
  </div>

  {#if state === 'loading'}
    <p class="muted">…</p>
  {:else if state === 'error' || state === 'rate-limited'}
    <div class="overall status-failed">
      <span class="dot" aria-hidden="true"></span>
      <span>{state === 'rate-limited' ? labels.statusRateLimited : labels.statusLoadError}</span>
    </div>
  {:else if report}
    <div class={`overall status-${report.status}`}>
      <span class="dot" aria-hidden="true"></span>
      <span>{labels[`statusOverall_${report.status}`]}</span>
    </div>

    <section class="block">
      <table class="checks">
        <thead>
          <tr>
            <th>{labels.statusCheckColumn}</th>
            <th>{labels.statusStatusColumn}</th>
            {#if report.detailsIncluded}<th>{labels.statusDetailColumn}</th>{/if}
          </tr>
        </thead>
        <tbody>
          {#each report.checks as check (check.name)}
            <tr>
              <td>{checkLabel(check.name)}</td>
              <td><span class={`badge status-${check.status}`}>{labels[`status_${check.status}`]}</span></td>
              {#if report.detailsIncluded}
                <td class="detail">{check.detail ?? ''}{#if check.durationMs !== null}<span class="muted"> · {check.durationMs} ms</span>{/if}</td>
              {/if}
            </tr>
          {/each}
        </tbody>
      </table>
    </section>

    <p class="muted meta">
      {labels.statusCheckedAt.replace('{time}', checkedAt)}{#if report.version} · {labels.statusVersion.replace('{version}', report.version)}{/if}
    </p>
    {#if !report.detailsIncluded}<p class="muted meta">{labels.statusDetailsHidden}</p>{/if}
  {/if}

  <div class="actions">
    <!-- A full page load on purpose: the app only starts its session (or the login redirect) when it is loaded. -->
    <a class="primary" href="/">{labels.statusOpenApp}</a>
    <button on:click={load}>{labels.statusRefresh}</button>
  </div>
</div>

<style>
  .status-shell {
    max-width: 900px;
    margin: 0 auto;
    padding: 32px 24px 48px;
  }

  .status-header {
    display: flex;
    align-items: flex-start;
    gap: 20px;
    margin-bottom: 24px;
  }

  .heading {
    flex: 1;
    min-width: 0;
  }

  .language {
    flex: 0 0 auto;
  }

  .overall {
    display: flex;
    align-items: center;
    gap: 12px;
    margin-bottom: 20px;
    padding: 14px 18px;
    border: 1px solid var(--line);
    border-left-width: 4px;
    background: var(--paper);
    font-weight: 600;
  }

  .dot {
    width: 12px;
    height: 12px;
    border-radius: 50%;
    flex: 0 0 auto;
  }

  .block {
    margin-bottom: 16px;
    padding: 8px 20px;
    background: var(--paper);
    border: 1px solid var(--line);
    overflow-x: auto;
  }

  .checks {
    width: 100%;
    border-collapse: collapse;
  }

  .checks th,
  .checks td {
    padding: 10px 8px;
    border-bottom: 1px solid var(--line);
    text-align: left;
    vertical-align: top;
  }

  .checks tr:last-child td {
    border-bottom: 0;
  }

  .checks th {
    font-size: 12px;
    font-weight: 600;
    color: var(--muted);
    text-transform: uppercase;
    letter-spacing: 0.5px;
  }

  .detail {
    font-size: 14px;
  }

  .badge {
    display: inline-block;
    padding: 2px 10px;
    border-radius: 999px;
    font-size: 13px;
    font-weight: 600;
    white-space: nowrap;
  }

  .meta {
    margin: 0 0 6px;
    font-size: 14px;
  }

  .actions {
    display: flex;
    flex-wrap: wrap;
    gap: 12px;
    margin-top: 24px;
  }

  .actions a {
    text-decoration: none;
  }

  /* Status colours: green / gold / red, matching the theme's primary, accent and danger colours. */
  .overall.status-ok { border-left-color: var(--green); }
  .overall.status-degraded { border-left-color: var(--accent); }
  .overall.status-failed { border-left-color: #e8755b; }
  .status-ok .dot { background: var(--green); }
  .status-degraded .dot { background: var(--accent); }
  .status-failed .dot { background: #e8755b; }
  .badge.status-ok { background: #e3eee2; color: var(--green); }
  .badge.status-degraded { background: #fdf0c7; color: #7a5a00; }
  .badge.status-failed { background: #fdeeea; color: #b84232; }
</style>
