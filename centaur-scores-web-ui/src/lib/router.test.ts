import { describe, expect, it } from 'vitest'
import { resolveRoute, statusPath } from './router'

describe('resolveRoute', () => {
  it('resolves a narrowcast route with a scope', () => {
    expect(resolveRoute('/narrowcast/club-finals')).toEqual({
      view: 'narrowcast',
      scope: 'club-finals'
    })
  })

  it('resolves a published results route with a slug', () => {
    expect(resolveRoute('/results/winter-cup')).toEqual({ view: 'published-results', slug: 'winter-cup' })
  })

  it('resolves the public status page', () => {
    expect(resolveRoute('/status')).toEqual({ view: 'status' })
    expect(statusPath()).toBe('/status')
  })

  it('rejects a published results route without a slug', () => {
    expect(resolveRoute('/results')).toEqual({ view: 'home', invalid: true })
  })

  it('rejects a narrowcast route without a scope', () => {
    expect(resolveRoute('/narrowcast')).toEqual({ view: 'home', invalid: true })
  })

  it('resolves the match add-participants route', () => {
    expect(resolveRoute('/matches/match-1/add-participants')).toEqual({ view: 'match-add-participants', matchId: 'match-1' })
    expect(resolveRoute('/matches/match-1/devices')).toEqual({ view: 'match-devices', matchId: 'match-1' })
    expect(resolveRoute('/matches/match-1/devices/quick-edit')).toEqual({ view: 'match-lane-editor', matchId: 'match-1' })
  })

  it('resolves the select-tenant route', () => {
    expect(resolveRoute('/select-tenant')).toEqual({ view: 'select-tenant' })
  })

  it('resolves the personal best control, configuration, and log routes', () => {
    expect(resolveRoute('/personal-best')).toEqual({ view: 'personal-best' })
    expect(resolveRoute('/personal-best/classifiers')).toEqual({ view: 'personal-best-classifiers' })
    expect(resolveRoute('/personal-best/disciplines')).toEqual({ view: 'personal-best-disciplines' })
    expect(resolveRoute('/personal-best/export-configuration')).toEqual({ view: 'personal-best-export-config' })
    expect(resolveRoute('/personal-best/import-configuration')).toEqual({ view: 'personal-best-import-config' })
    expect(resolveRoute('/personal-best/log')).toEqual({ view: 'personal-best-log' })
  })
})