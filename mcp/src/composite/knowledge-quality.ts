/** Maintenance row shape from GET /admin/knowledge-maintenance (EKOS-8). */
export interface MaintenanceSuggestion {
  kind: string
  contentId: string
  title: string
  spaceKey: string
  relatedContentId?: string | null
  relatedTitle?: string | null
  score?: number | null
  reason?: string
  reviewAt?: string | null
}

export interface RelationshipEdge {
  targetContentId?: string | null
  relationshipType: string
  direction?: string
}

export interface KnowledgeLinkGap {
  kind: 'near_duplicate_unlinked'
  contentId: string
  contentTitle: string
  relatedContentId: string
  relatedTitle: string | null
  spaceKey: string
  score: number | null
  reason: string | null
  /** Agent may prepare `content.relationship.create` with this type after human approval. */
  suggestedRelationshipType: 'RelatedTo'
}

export function parseMaintenanceSuggestions(data: unknown): MaintenanceSuggestion[] {
  if (!Array.isArray(data)) return []
  const out: MaintenanceSuggestion[] = []
  for (const row of data) {
    if (!row || typeof row !== 'object') continue
    const r = row as Record<string, unknown>
    const contentId = typeof r.contentId === 'string' ? r.contentId : null
    const kind = typeof r.kind === 'string' ? r.kind : null
    if (!contentId || !kind) continue
    out.push({
      kind,
      contentId,
      title: typeof r.title === 'string' ? r.title : '',
      spaceKey: typeof r.spaceKey === 'string' ? r.spaceKey : '',
      relatedContentId: typeof r.relatedContentId === 'string' ? r.relatedContentId : null,
      relatedTitle: typeof r.relatedTitle === 'string' ? r.relatedTitle : null,
      score: typeof r.score === 'number' ? r.score : null,
      reason: typeof r.reason === 'string' ? r.reason : undefined,
      reviewAt: typeof r.reviewAt === 'string' ? r.reviewAt : null,
    })
  }
  return out
}

export function summarizeMaintenance(rows: MaintenanceSuggestion[]): Record<string, number> {
  const counts: Record<string, number> = {}
  for (const r of rows) {
    counts[r.kind] = (counts[r.kind] ?? 0) + 1
  }
  return counts
}

function hasLinkTo(rels: RelationshipEdge[], targetId: string): boolean {
  return rels.some((e) => e.targetContentId?.toLowerCase() === targetId.toLowerCase())
}

/** Near-duplicate pairs from maintenance that have no explicit knowledge edge in either direction. */
export function findMissingKnowledgeLinks(
  rows: MaintenanceSuggestion[],
  relationshipsByPage: Map<string, RelationshipEdge[]>,
): KnowledgeLinkGap[] {
  const gaps: KnowledgeLinkGap[] = []
  const seen = new Set<string>()

  for (const row of rows) {
    if (row.kind !== 'near_duplicate') continue
    const related = row.relatedContentId
    if (!related) continue
    const a = row.contentId.toLowerCase()
    const b = related.toLowerCase()
    const key = a < b ? `${a}|${b}` : `${b}|${a}`
    if (seen.has(key)) continue
    seen.add(key)

    const fromA = relationshipsByPage.get(row.contentId) ?? []
    const fromB = relationshipsByPage.get(related) ?? []
    if (hasLinkTo(fromA, related) || hasLinkTo(fromB, row.contentId)) continue

    gaps.push({
      kind: 'near_duplicate_unlinked',
      contentId: row.contentId,
      contentTitle: row.title,
      relatedContentId: related,
      relatedTitle: row.relatedTitle ?? null,
      spaceKey: row.spaceKey,
      score: row.score ?? null,
      reason: row.reason ?? null,
      suggestedRelationshipType: 'RelatedTo',
    })
  }

  return gaps
}

export function parseRelationships(data: unknown): RelationshipEdge[] {
  if (!Array.isArray(data)) return []
  return data
    .filter((x): x is Record<string, unknown> => !!x && typeof x === 'object')
    .map((r) => ({
      targetContentId: typeof r.targetContentId === 'string' ? r.targetContentId : null,
      relationshipType: typeof r.relationshipType === 'string' ? r.relationshipType : '',
      direction: typeof r.direction === 'string' ? r.direction : undefined,
    }))
}

export interface ReviewDueItem {
  id: string
  title: string
  spaceKey: string
  reviewAt?: string | null
  classification?: string | null
  lifecycleStatus?: string | null
  reviewDue: boolean
}

/** `GET /content/review-due` list items (camelCase from API). */
export function parseReviewDueList(data: unknown): ReviewDueItem[] {
  if (!Array.isArray(data)) return []
  const out: ReviewDueItem[] = []
  for (const row of data) {
    if (!row || typeof row !== 'object') continue
    const r = row as Record<string, unknown>
    const id = typeof r.id === 'string' ? r.id : null
    if (!id) continue
    out.push({
      id,
      title: typeof r.title === 'string' ? r.title : '',
      spaceKey: typeof r.spaceKey === 'string' ? r.spaceKey : '',
      reviewAt: typeof r.reviewAt === 'string' ? r.reviewAt : null,
      classification: typeof r.classification === 'string' ? r.classification : null,
      lifecycleStatus: typeof r.lifecycleStatus === 'string' ? r.lifecycleStatus : null,
      reviewDue: r.reviewDue === true,
    })
  }
  return out
}

export interface PageQualitySnapshot {
  pageId: string
  title: string | null | undefined
  governance: unknown
  relationshipCount: number
  relationships: RelationshipEdge[] | undefined
  partialErrors?: { part: string; error: string }[]
}

export function buildPageQualitySnapshot(
  pageId: string,
  pageData: unknown,
  relationshipData: unknown,
  partialErrors: { part: string; error: string }[],
): PageQualitySnapshot {
  const page = pageData && typeof pageData === 'object' ? (pageData as Record<string, unknown>) : {}
  const title = typeof page.title === 'string' ? page.title : undefined
  const governance = page.governance ?? null
  const relationships = parseRelationships(relationshipData)
  return {
    pageId,
    title,
    governance,
    relationshipCount: relationships.length,
    relationships: relationshipData != null ? relationships : undefined,
    partialErrors: partialErrors.length ? partialErrors : undefined,
  }
}