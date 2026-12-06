import { describe, expect, it } from 'vitest'
import type { Template } from '@/core/api/wiki'
import { BUILTIN_TEMPLATE_CATEGORIES, groupTemplatesByCategory } from '@/modules/wiki/templateCategories'

function tpl(partial: Partial<Template> & Pick<Template, 'id' | 'name'>): Template {
  return {
    spaceId: 's',
    description: null,
    body: { schema: 'raavi.doc', schemaVersion: 3, doc: { type: 'doc', content: [] } },
    updatedAt: '2026-01-01T00:00:00Z',
    revision: 1,
    canManage: true,
    category: 'General',
    ...partial,
  }
}

describe('templateCategories', () => {
  it('groups and sorts by category then name', () => {
    const groups = groupTemplatesByCategory([
      tpl({ id: '1', name: 'B', category: 'Runbook' }),
      tpl({ id: '2', name: 'A', category: 'Runbook' }),
      tpl({ id: '3', name: 'Z', category: 'General' }),
    ])
    expect(groups.map((g) => g.category)).toEqual(['General', 'Runbook'])
    const runbook = groups.find((g) => g.category === 'Runbook')
    expect(runbook?.items.map((x) => x.name)).toEqual(['A', 'B'])
  })

  it('lists built-in categories aligned with backend', () => {
    expect(BUILTIN_TEMPLATE_CATEGORIES).toContain('Meeting')
    expect(BUILTIN_TEMPLATE_CATEGORIES).toHaveLength(7)
  })
})