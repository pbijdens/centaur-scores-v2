import { describe, expect, it } from 'vitest'
import { formatAverage, formatCompetitionTotal, formatRoundScore, lineScore, normalizeSlug, publishedResultsUrl, scoreLines, PUBLISHED_SLUG_MAX_LENGTH } from './publishedResults'
import type { PublishedCompetitionEntry, PublishedCompetitionRule } from './types'

describe('normalizeSlug', () => {
  it.each([
    ['Club Champs 2026!', 'club-champs-2026'],
    ['  --Één   Twee--  ', 'een-twee'],
    ['a/b_c.d', 'a-b-c-d'],
    ['!!!', ''],
    ['', '']
  ])('normalizes %j to %j (same as the API)', (input, expected) => {
    expect(normalizeSlug(input)).toBe(expected)
  })

  it('truncates without leaving a trailing dash', () => {
    const slug = normalizeSlug(`${'a'.repeat(PUBLISHED_SLUG_MAX_LENGTH - 1)} bcd`)
    expect(slug.length).toBeLessThanOrEqual(PUBLISHED_SLUG_MAX_LENGTH)
    expect(slug.endsWith('-')).toBe(false)
  })
})

describe('scoreLines', () => {
  const rounds = ['r1', 'r2', 'r3'].map((id) => ({ id, shortName: id, longName: id }))
  const rule = (name: string, roundIds: string[], usesF1 = false): PublishedCompetitionRule => ({ name, usesF1, roundIds })
  const shape = (rules: PublishedCompetitionRule[]) => scoreLines(rounds, rules).map((line) => [line.label, line.rounds.map((round) => round.id)])

  it('keeps all rounds on one unlabelled line for a single rule', () => {
    expect(shape([rule('18 m', ['r1', 'r2'])])).toEqual([[null, ['r1', 'r2', 'r3']]])
    expect(shape([])).toEqual([[null, ['r1', 'r2', 'r3']]])
  })

  it('gives every rule its own line, and uncovered rounds a last one', () => {
    expect(shape([rule('18 m', ['r1']), rule('25 m', ['r2', 'r3'])])).toEqual([['18 m', ['r1']], ['25 m', ['r2', 'r3']]])
    expect(shape([rule('18 m', ['r1']), rule('25 m', ['r2'])])).toEqual([['18 m', ['r1']], ['25 m', ['r2']], [null, ['r3']]])
  })

  it('judges a round shared by two rules per rule', () => {
    const lines = scoreLines(rounds, [rule('Total', ['r1', 'r2']), rule('F1', ['r1', 'r2', 'r3'], true)])
    const entry: PublishedCompetitionEntry = { position: '1', name: 'A', average: 9, total: 1, matchScoreTotal: 1, f1Points: 1, rounds: [{ roundId: 'r1', score: 270, f1Points: 12, counts: true }], countingRoundIdsByRule: [[], ['r1']] }
    expect(lineScore(entry, lines[0], 'r1')).toEqual({ roundId: 'r1', score: 270, f1Points: null, counts: false })
    expect(lineScore(entry, lines[1], 'r1')).toEqual({ roundId: 'r1', score: 270, f1Points: 12, counts: true })
    expect(lineScore(entry, lines[1], 'r2')).toBeUndefined()
  })
})

describe('published results formatting', () => {
  const entry: PublishedCompetitionEntry = { position: '1', name: 'A', average: 9, total: 22, matchScoreTotal: 540, f1Points: 22, rounds: [], countingRoundIdsByRule: [] }

  it('builds the public url on the given origin', () => {
    expect(publishedResultsUrl('winter-cup', 'https://scores.example.com')).toBe('https://scores.example.com/results/winter-cup')
  })

  it('shows "-" for a round not shot and f1 points in brackets', () => {
    expect(formatRoundScore(undefined)).toBe('-')
    expect(formatRoundScore({ roundId: 'r', score: null, f1Points: null, counts: false })).toBe('-')
    expect(formatRoundScore({ roundId: 'r', score: 270, f1Points: null, counts: true })).toBe('270')
    expect(formatRoundScore({ roundId: 'r', score: 270, f1Points: 12, counts: true })).toBe('270 (12)')
  })

  it('shows the match score total with f1 points in brackets only for f1 competitions', () => {
    expect(formatCompetitionTotal(entry, true)).toBe('540 (22)')
    expect(formatCompetitionTotal(entry, false)).toBe('22')
  })

  it('formats averages with two decimals per language', () => {
    expect(formatAverage(9, 'en')).toBe('9.00')
    expect(formatAverage(8.5, 'nl')).toBe('8,50')
    expect(formatAverage(null, 'en')).toBe('-')
  })
})
