import type { Template } from '@/core/api/wiki'

/** Mirrors backend `TemplateCategories.BuiltIn` (canonical casing). */
export const BUILTIN_TEMPLATE_CATEGORIES = ['General', 'Meeting', 'Decision', 'Incident', 'System', 'Runbook', 'Policy'] as const

export type BuiltinTemplateCategory = (typeof BUILTIN_TEMPLATE_CATEGORIES)[number]

export function templateCategoryI18nKey(category: string): string {
  return `wiki.templates.category.${category}`
}

const SYSTEM_TEMPLATE_I18N: Record<string, string> = {
  'decision-record': 'wiki.templates.system.decision',
  'incident-record': 'wiki.templates.system.incident',
  'meeting-minutes': 'wiki.templates.system.meetingMinutes',
  'system-catalog': 'wiki.templates.system.systemCatalog',
}

export function systemTemplateI18nKey(systemKey: string | null | undefined): string | null {
  if (!systemKey) return null
  return SYSTEM_TEMPLATE_I18N[systemKey] ?? null
}

export function groupTemplatesByCategory(templates: Template[]): { category: string; items: Template[] }[] {
  const map = new Map<string, Template[]>()
  for (const tpl of templates) {
    const c = tpl.category?.trim() || 'General'
    const bucket = map.get(c) ?? []
    bucket.push(tpl)
    map.set(c, bucket)
  }
  return [...map.entries()]
    .map(([category, items]) => ({
      category,
      items: [...items].sort((a, b) => a.name.localeCompare(b.name)),
    }))
    .sort((a, b) => a.category.localeCompare(b.category, undefined, { sensitivity: 'base' }))
}