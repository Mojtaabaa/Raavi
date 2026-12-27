import { describe, expect, it } from 'vitest'
import { keyMapSuggestionLines, mergeKeyMapText, suggestRaaviSpaceKey } from '@/core/api/migrationKeyMap'

describe('migration key map helpers', () => {
  it('suggests Raavi keys like the server', () => {
    expect(suggestRaaviSpaceKey('eng')).toBe('ENG')
    expect(suggestRaaviSpaceKey('~user')).toBe('USER')
    expect(suggestRaaviSpaceKey('1abc')).toBe('S1ABC')
  })

  it('builds conflict lines and merges without duplicates', () => {
    const lines = keyMapSuggestionLines([
      { sourceKey: 'docs', raaviKey: null, keyConflict: true },
      { sourceKey: 'eng', raaviKey: 'ENG', keyConflict: false },
    ])
    expect(lines).toEqual(['docs=DOCS'])
    expect(mergeKeyMapText('docs=OLD', ['docs=NEW', 'ops=OPS'])).toBe('docs=NEW\nops=OPS')
  })
})