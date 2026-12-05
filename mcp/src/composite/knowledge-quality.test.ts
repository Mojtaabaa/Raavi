import { describe, it } from 'node:test'
import assert from 'node:assert/strict'
import {
  findMissingKnowledgeLinks,
  parseMaintenanceSuggestions,
  parseReviewDueList,
  summarizeMaintenance,
} from './knowledge-quality.js'

describe('knowledge-quality', () => {
  it('finds near-duplicate pairs without mutual relationships', () => {
    const rows = parseMaintenanceSuggestions([
      {
        kind: 'near_duplicate',
        contentId: 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',
        title: 'A',
        spaceKey: 'ENG',
        relatedContentId: 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb',
        relatedTitle: 'B',
        score: 0.9,
        reason: 'similar titles',
      },
    ])
    const rels = new Map<string, { targetContentId?: string | null; relationshipType: string }[]>()
    rels.set('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa', [])
    rels.set('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb', [])
    const gaps = findMissingKnowledgeLinks(rows, rels)
    assert.equal(gaps.length, 1)
    assert.equal(gaps[0]?.suggestedRelationshipType, 'RelatedTo')
  })

  it('skips pairs already linked from source', () => {
    const idA = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa'
    const idB = 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb'
    const rows = parseMaintenanceSuggestions([
      { kind: 'near_duplicate', contentId: idA, title: 'A', spaceKey: 'X', relatedContentId: idB, score: 0.8 },
    ])
    const rels = new Map([[idA, [{ targetContentId: idB, relationshipType: 'RelatedTo' }]]])
    assert.equal(findMissingKnowledgeLinks(rows, rels).length, 0)
  })

  it('parses review-due list items', () => {
    const id = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa'
    const items = parseReviewDueList([
      {
        id,
        title: 'Policy',
        spaceKey: 'GOV',
        reviewAt: '2026-01-01T00:00:00Z',
        classification: 'Internal',
        reviewDue: true,
      },
    ])
    assert.equal(items.length, 1)
    assert.equal(items[0]?.id, id)
    assert.equal(items[0]?.reviewDue, true)
  })

  it('summarizes maintenance kinds', () => {
    const rows = parseMaintenanceSuggestions([
      { kind: 'review_due', contentId: idA(), title: 't', spaceKey: 's' },
      { kind: 'near_duplicate', contentId: idA(), title: 't', spaceKey: 's' },
    ])
    assert.deepEqual(summarizeMaintenance(rows), { review_due: 1, near_duplicate: 1 })
  })
})

function idA() {
  return 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa'
}