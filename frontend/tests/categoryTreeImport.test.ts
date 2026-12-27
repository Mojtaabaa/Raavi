import { describe, expect, it } from 'vitest'
import { parseCategoryTreeImport } from '@/modules/administration/parseCategoryTreeImport'

describe('parseCategoryTreeImport', () => {
  it('builds levels from indent', () => {
    const lines = parseCategoryTreeImport('Root\n  Child\n    Grand')
    expect(lines).toEqual([
      { name: 'Root', level: 0 },
      { name: 'Child', level: 1 },
      { name: 'Grand', level: 2 },
    ])
  })

  it('rejects skip-level indent', () => {
    expect(() => parseCategoryTreeImport('A\n    B')).toThrow('category_import_skip_level')
  })
})