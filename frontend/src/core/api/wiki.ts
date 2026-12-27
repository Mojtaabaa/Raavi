import { api, apiRequest, apiUpload } from './http'
import type { CellValue, DbColumn, ColumnType } from './databases'

/** Canonical page body (EDITOR_ARCHITECTURE.md §2). Phase 3: paragraphs of plain text; Phase 4 adds the editor schema. */
export interface RaaviDoc {
  schema: 'raavi.doc'
  schemaVersion: number
  doc: { type: 'doc'; content?: DocBlock[] }
}

export interface WebImportSource {
  requestUrl: string
  finalUrl: string
  canonicalUrl: string | null
  siteName: string | null
  author: string | null
  publishedAt: string | null
  modifiedAt: string | null
  description: string | null
  importMethod: string
  extractorVersion: string
  aiOperations: string[] | null
}

export interface WebImportPreview {
  previewId: string
  revision: number
  title: string
  body: RaaviDoc
  baselineBody: RaaviDoc | null
  source: WebImportSource
  warnings: string[]
  lowConfidence: boolean
  images: { orderIndex: number; alt: string | null; imported: boolean; previewPath: string | null }[]
  expiresAt: string
}

export interface WebImportAiResult {
  previewId: string
  revision: number
  title: string
  body: RaaviDoc
  suggestedLabels: string[] | null
}

export interface WebImportCreateBody {
  previewId: string
  revision: number
  title?: string | null
  body?: RaaviDoc | null
  parentId?: string | null
  labels?: string[] | null
  idempotencyKey?: string | null
}
export interface DocBlock {
  type: string
  attrs?: { dir?: 'auto' | 'ltr' | 'rtl' }
  content?: { type: string; text?: string }[]
}

export type SpaceType = 'Team' | 'Project' | 'Documentation' | 'Personal' | 'KnowledgeBase'
export const SPACE_TYPES: SpaceType[] = ['Team', 'Project', 'Documentation', 'KnowledgeBase', 'Personal']
export type SpaceVisibility = 'Open' | 'Private'
export type SubjectType = 'User' | 'Group' | 'AllMembers'
export type PermissionAction = 'View' | 'Create' | 'Edit' | 'Move' | 'Archive' | 'Delete' | 'Comment' | 'Publish' | 'ManageTemplates' | 'ManagePermissions'
export type ContentStatus = 'Current' | 'Archived' | 'Trashed' | 'Draft'

export interface SpaceSummary {
  id: string
  key: string
  name: string
  description: string | null
  type: SpaceType
  status: 'Active' | 'Archived'
  homePageId: string | null
  updatedAt: string
}
export interface Space extends SpaceSummary {
  createdBy: string
  createdByName: string | null
  createdAt: string
  revision: number
  rights: { canView: boolean; canCreate: boolean; canAdminister: boolean; canManageTemplates: boolean }
  requirePublishApproval: boolean
  showPageGovernance: boolean
  showPageRelationships: boolean
  showPageRelatedTasks: boolean
  showPageApprovals: boolean
  pageBodyDirection: 'auto' | 'rtl' | 'ltr'
  pageBodyExtraClass: string | null
}
export interface Grant {
  subjectType: SubjectType
  subjectId: string | null
  subjectName?: string | null
  action: PermissionAction
  effect: 'Allow' | 'Deny'
}
export interface TreeNode {
  id: string
  parentId: string | null
  contentType: 'page' | 'folder'
  title: string
  slug: string
  position: number
  hasChildren: boolean
  revision: number
  isUnpublished?: boolean
}
export interface Breadcrumb {
  id: string
  title: string
  contentType: string
}
export interface ContentRights {
  canEdit: boolean
  canCreateChild: boolean
  canMove: boolean
  canArchive: boolean
  canDelete: boolean
  canRestrict: boolean
  canPublish: boolean
  canApprove: boolean
  canComment: boolean
  canModerateComments: boolean
}
export interface ContentGrants {
  grants: Grant[]
}
export interface ShareLink {
  id: string
  contentId: string
  expiresAt: string
  allowComment: boolean
  createdAt: string
  active: boolean
}
export interface CreateShareLinkResult {
  link: ShareLink
  token: string
}
export interface ShareLinkPage {
  id: string
  title: string
  body: RaaviDoc | null
  allowComment: boolean
  expiresAt: string
}
export interface LabelInfo {
  id: string
  name: string
  displayName: string
  slug: string
  description: string | null
  color: string | null
  parentId: string | null
  displayOrder: number
  isActive: boolean
  archivedAt: string | null
  usageCount: number
  aliases: string[]
  createdAt: string
  updatedAt: string
}
export interface LabelDetail extends LabelInfo {
  parentSlug: string | null
  parentDisplayName: string | null
  children: LabelInfo[]
  related: LabelInfo[]
}
export interface LabelPageSearch {
  items: ContentListItem[]
  total: number
}
export interface LabelWrite {
  displayName: string
  description?: string | null
  color?: string | null
  parentId?: string | null
  displayOrder?: number
  aliases?: string[]
}
export interface LabelMergePreview {
  sourceId: string
  sourceDisplayName: string
  destinationId: string
  destinationDisplayName: string
  pageLinks: number
  aliasesToMove: number
  duplicateLinks: number
}
export interface LabelAnalytics {
  totalActive: number
  archived: number
  unused: number
  pagesWithoutLabels: number
  mostUsed: LabelInfo[]
  recentlyCreated: LabelInfo[]
}
/** EKOS-8 maintenance suggestion (tenant admin). */
export interface KnowledgeMaintenanceSuggestion {
  kind: string
  contentId: string
  title: string
  spaceKey: string
  spaceName: string
  updatedAt: string
  reviewAt: string | null
  relatedContentId: string | null
  relatedTitle: string | null
  score: number | null
  reason: string
}
export interface KnowledgeRelationship {
  id: string
  relationshipType: string
  direction: 'Outgoing' | 'Incoming'
  origin: string
  sourceSystem: string | null
  targetKind: string
  targetContentId: string | null
  targetExternalKey: string | null
  title: string | null
  spaceKey: string | null
  slug: string | null
  canRemove: boolean
  createdAt: string
}
export interface KnowledgeGraphNode {
  nodeKey: string
  kind: string
  contentId: string | null
  title: string
  spaceKey: string | null
  slug: string | null
  isRoot: boolean
}
export interface KnowledgeGraphEdge {
  id: string
  sourceNodeKey: string
  targetNodeKey: string
  relationshipType: string
  origin: string
}
export interface KnowledgeGraph {
  rootContentId: string
  depth: number
  truncated: boolean
  nodes: KnowledgeGraphNode[]
  edges: KnowledgeGraphEdge[]
}
export interface PageGovernance {
  ownerUserId: string
  ownerName: string | null
  reviewOwnerUserId: string | null
  reviewOwnerName: string | null
  reviewAt: string | null
  lastReviewedAt: string | null
  classification: string
  lifecycleStatus: string
  reviewDue: boolean
  recordKind: string | null
}
export interface ConfluencePageLink {
  sourceContentId: string
  sourceSystem: string
  confluenceUrl: string
  latestImportedVersion: number | null
  remoteVersion: number | null
  hasWorkspaceToken: boolean
  canSync: boolean
  hasRemoteUpdate: boolean
  remoteProbeFailed: boolean
}
export interface ConfluencePageSyncResult {
  changed: boolean
  versionsImported: number
  remoteVersion: number
  warnings: string[]
}
export interface MigratedPageResolve {
  contentId: string
  spaceKey: string
  title: string
  canonicalUrl: string
}
export interface Page {
  id: string
  spaceId: string
  spaceKey: string
  spaceName: string
  parentId: string | null
  contentType: 'page' | 'folder'
  title: string
  slug: string
  status: ContentStatus
  body: RaaviDoc | null
  version: number
  publishedChangeSummary: string | null
  labels: string[]
  breadcrumbs: Breadcrumb[]
  isRestricted: boolean
  createdBy: string
  createdByName: string | null
  createdAt: string
  updatedBy: string
  updatedByName: string | null
  updatedAt: string
  revision: number
  rights: ContentRights
  publishedAt: string | null
  hasDraft: boolean
  draftUpdatedAt: string | null
  scheduledPublishAt: string | null
  pendingApproval: boolean
  requirePublishApproval: boolean
  governance: PageGovernance | null
  showPageGovernance: boolean
  showPageRelationships: boolean
  showPageRelatedTasks: boolean
  showPageApprovals: boolean
}
export type VersionType = 'Published' | 'Restore' | 'Import' | 'Draft'
export interface VersionSummary {
  version: number
  title: string
  changeSummary: string | null
  createdByName: string | null
  createdAt: string
  type: VersionType
  restoredFrom: number | null
  contributors: string[]
}
export interface Version extends VersionSummary {
  body: RaaviDoc
}
export interface Draft {
  contentId: string
  exists: boolean
  title: string
  body: RaaviDoc
  baseVersion: number
  publishedVersion: number
  isStale: boolean
  revision: number
  updatedByName: string | null
  updatedAt: string | null
  contributors: string[]
  scheduledPublishAt: string | null
  scheduledByName: string | null
  pendingRequest: PublishRequest | null
}
export interface PublishRequest {
  id: string
  contentId: string
  title: string
  changeSummary: string | null
  status: 'Pending' | 'Approved' | 'Rejected' | 'Withdrawn' | 'Superseded'
  requestedByName: string | null
  requestedAt: string
  decidedByName: string | null
  decidedAt: string | null
  decisionComment: string | null
}
export type PublishOutcome = 'Published' | 'Scheduled' | 'PendingApproval' | 'RestoredToDraft'
export type DiffOp = 'Equal' | 'Insert' | 'Delete' | 'Change'
export interface DiffBlock {
  op: DiffOp
  type: string
  before: string | null
  after: string | null
  segments: { op: DiffOp; text: string }[] | null
}
export interface Diff {
  from: { label: string; version: number | null; title: string }
  to: { label: string; version: number | null; title: string }
  titleChanged: boolean
  blocks: DiffBlock[]
}
export interface TrashItem {
  id: string
  title: string
  contentType: string
  deletedAt: string
  deletedByName: string | null
  descendants: number
}
export interface RestrictionSubject {
  subjectType: 'User' | 'Group'
  subjectId: string
  name?: string | null
}
export interface Restrictions {
  view: RestrictionSubject[]
  edit: RestrictionSubject[]
  inheritedFrom: { contentId: string; title: string }[]
}
export interface QuickFindTask {
  id: string
  number: number
  displayNumber: string
  title: string
  spaceKey: string
  spaceName: string
  status: string
  categoryPath: string[]
}

export interface ContentListItem {
  id: string
  contentType: string
  title: string
  slug: string
  spaceId: string
  spaceKey: string
  spaceName: string
  updatedAt: string
  ownerUserId?: string | null
  classification?: string | null
  lifecycleStatus?: string | null
  reviewAt?: string | null
  reviewDue?: boolean
}
export interface TemplateVariable {
  key: string
  label: string
  kind: string
  required: boolean
  defaultValue: string | null
}

export interface Template {
  id: string
  spaceId: string | null
  name: string
  description: string | null
  body: RaaviDoc
  updatedAt: string
  revision: number
  canManage: boolean
  category: string
  isSystem?: boolean
  systemKey?: string | null
  variables?: TemplateVariable[] | null
}

export interface TemplateRevision {
  revision: number
  name: string
  category: string
  savedAt: string
  savedBy: string
  savedByName: string | null
}
export interface Activity {
  id: string
  kind: string
  spaceId: string
  spaceKey: string
  contentId: string | null
  title: string
  version: number | null
  actorName: string | null
  occurredAt: string
}
export interface Attachment {
  id: string
  contentId: string
  fileName: string
  mediaType: string
  size: number
  isImage: boolean
  createdAt: string
}
export interface DirectoryEntry {
  kind: 'User' | 'Group'
  id: string
  displayName: string
  detail: string | null
  avatarVersion?: number | null
}

const enc = encodeURIComponent

/** Loaded resource plus its ETag for the next conditional update. */
export interface Versioned<T> {
  value: T
  etag: string | null
}

export interface PageFieldColumn extends DbColumn {
  required?: boolean
  onRequestForm?: boolean
}

export interface PageRequestApprovalConfig {
  enabled: boolean
  note: string | null
  userIds: string[]
  groupIds: string[]
}

export interface PageRequestFormConfig {
  enabled: boolean
  parentId: string | null
  canSubmit: boolean
  approval: PageRequestApprovalConfig
  playbookSteps: string[]
  playbookId: string | null
  playbookName: string | null
}

export interface SpaceRequestPlaybook {
  id: string
  name: string
  steps: string[]
  revision: number
}

export interface SpaceRequestPlaybookInput {
  name: string
  steps: string[]
}

export interface SpacePageFieldSchema {
  spaceKey: string
  fields: PageFieldColumn[]
  revision: number
  canManage: boolean
  requestForm: PageRequestFormConfig
}

export interface ContentCustomFields {
  contentId: string
  fields: PageFieldColumn[]
  values: Record<string, CellValue>
  revision: number
  canEdit: boolean
}

export interface SpacePageFieldSchemaInput {
  fields: {
    id?: string
    name: string
    type: ColumnType
    required?: boolean
    onRequestForm?: boolean
    options?: { id?: string; label: string }[]
  }[]
  requestForm?: {
    enabled?: boolean
    parentId?: string | null
    requestApproval?: boolean
    approvalNote?: string | null
    approvalUserIds?: string[]
    approvalGroupIds?: string[]
    playbookSteps?: string[]
    playbookId?: string | null
  }
}

export interface SubmitPageRequestBody {
  title: string
  parentId?: string | null
  values?: Record<string, CellValue>
}

export interface SubmitPageRequestResult {
  page: Page
  followUp: string[]
}

async function versioned<T>(p: Promise<{ data: T; etag: string | null }>): Promise<Versioned<T>> {
  const r = await p
  return { value: r.data, etag: r.etag }
}

export const wikiApi = {
  spaces: (opts: { includeArchived?: boolean; administration?: boolean } = {}) =>
    api<SpaceSummary[]>('GET', `/spaces?includeArchived=${opts.includeArchived ? 'true' : 'false'}${opts.administration ? '&scope=administration' : ''}`),
  capabilities: () => api<{ canCreateSpaces: boolean }>('GET', '/spaces-capabilities'),
  createSpace: (body: { key: string; name: string; description: string | null; type: SpaceType; visibility: SpaceVisibility }) => api<Space>('POST', '/spaces', body),
  space: (key: string) => versioned(apiRequest<Space>('GET', `/spaces/${enc(key)}`)),
  updateSpace: (key: string, etag: string | null, body: { name: string; description: string | null; type: SpaceType; homePageId: string | null }) =>
    versioned(apiRequest<Space>('PUT', `/spaces/${enc(key)}`, body, { ifMatch: etag })),
  archiveSpace: (key: string, etag: string | null, archive: boolean) => versioned(apiRequest<Space>('POST', `/spaces/${enc(key)}/${archive ? 'archive' : 'restore'}`, undefined, { ifMatch: etag })),
  permissions: (key: string) => api<{ grants: Grant[]; actions: PermissionAction[] }>('GET', `/spaces/${enc(key)}/permissions`),
  savePermissions: (key: string, grants: Grant[]) =>
    api<{ grants: Grant[]; actions: PermissionAction[] }>('PUT', `/spaces/${enc(key)}/permissions`, { grants: grants.map(({ subjectType, subjectId, action, effect }) => ({ subjectType, subjectId, action, effect })) }),
  tree: (key: string, parentId?: string | null) => api<TreeNode[]>('GET', `/spaces/${enc(key)}/tree${parentId ? `?parentId=${enc(parentId)}` : ''}`),
  recent: (key: string) => api<ContentListItem[]>('GET', `/spaces/${enc(key)}/recent?limit=10`),
  spaceActivity: (key: string) => api<Activity[]>('GET', `/spaces/${enc(key)}/activity?limit=20`),
  activity: () => api<Activity[]>('GET', '/activity?limit=20'),
  createContent: (key: string, body: { title: string; parentId: string | null; contentType: 'page' | 'folder'; body?: RaaviDoc; templateId?: string | null; publish?: boolean }) =>
    api<Page>('POST', `/spaces/${enc(key)}/content`, body),
  confluenceImportOptions: (key: string) => api<{ baseUrl: string; hasToken: boolean } | null>('GET', `/spaces/${enc(key)}/confluence-import`),
  importConfluencePage: (key: string, body: { pageUrl: string; token?: string | null }, parentId?: string | null) =>
    api<{ title: string; body: RaaviDoc; warnings: string[] }>('POST', `/spaces/${enc(key)}/confluence-import${parentId ? `?parentId=${enc(parentId)}` : ''}`, body),
  confluencePageLink: (id: string, opts: { probe?: boolean; token?: string | null } = {}) => {
    const q = new URLSearchParams()
    if (opts.probe) q.set('probe', 'true')
    if (opts.token) q.set('token', opts.token)
    const qs = q.toString()
    return api<ConfluencePageLink>('GET', `/content/${enc(id)}/confluence${qs ? `?${qs}` : ''}`)
  },
  confluencePageSync: (id: string, body: { token?: string | null } = {}) =>
    api<ConfluencePageSyncResult>('POST', `/content/${enc(id)}/confluence/sync`, body),
  resolveConfluencePage: (body: { pageUrl: string; token?: string | null }) =>
    api<MigratedPageResolve>('POST', '/confluence/resolve-page', body),
  importFilePage: (key: string, file: File, parentId?: string | null) => {
    const form = new FormData()
    form.append('file', file)
    const q = parentId ? `?parentId=${enc(parentId)}` : ''
    return apiUpload<{ title: string; body: RaaviDoc; warnings: string[] }>(`/spaces/${enc(key)}/file-import${q}`, form)
  },
  webImportPreview: (key: string, body: { url: string }, parentId?: string | null) =>
    api<WebImportPreview>('POST', `/spaces/${enc(key)}/web-import/preview${parentId ? `?parentId=${enc(parentId)}` : ''}`, body),
  webImportAi: (key: string, previewId: string, revision: number, operations: string[]) =>
    api<WebImportAiResult>('POST', `/spaces/${enc(key)}/web-import/previews/${enc(previewId)}/ai?revision=${revision}`, { operations }),
  webImportCommit: (key: string, body: WebImportCreateBody) =>
    api<Page>('POST', `/spaces/${enc(key)}/web-import/commit`, body),
  content: (id: string) => versioned(apiRequest<Page>('GET', `/content/${enc(id)}`)),
  updateContent: (id: string, etag: string | null, body: { title: string; body: RaaviDoc | null; changeSummary: string | null }) =>
    versioned(apiRequest<Page>('PUT', `/content/${enc(id)}`, body, { ifMatch: etag })),
  move: (id: string, etag: string | null, body: { spaceKey: string | null; parentId: string | null; position: number | null }) =>
    versioned(apiRequest<Page>('POST', `/content/${enc(id)}/move`, body, { ifMatch: etag })),
  archive: (id: string, etag: string | null, archive: boolean) => versioned(apiRequest<Page>('POST', `/content/${enc(id)}/${archive ? 'archive' : 'unarchive'}`, undefined, { ifMatch: etag })),
  trash: (id: string, etag: string | null) => apiRequest<void>('DELETE', `/content/${enc(id)}`, undefined, { ifMatch: etag }),
  versions: (id: string) => api<VersionSummary[]>('GET', `/content/${enc(id)}/versions`),
  restrictions: (id: string) => api<Restrictions>('GET', `/content/${enc(id)}/restrictions`),
  saveRestrictions: (id: string, view: RestrictionSubject[], edit: RestrictionSubject[]) =>
    api<Restrictions>('PUT', `/content/${enc(id)}/restrictions`, {
      view: view.map(({ subjectType, subjectId }) => ({ subjectType, subjectId })),
      edit: edit.map(({ subjectType, subjectId }) => ({ subjectType, subjectId })),
    }),
  contentGrants: (id: string) => api<ContentGrants>('GET', `/content/${enc(id)}/grants`),
  saveContentGrants: (id: string, grants: Grant[]) =>
    api<ContentGrants>('PUT', `/content/${enc(id)}/grants`, {
      grants: grants.map(({ subjectType, subjectId, action, effect }) => ({ subjectType, subjectId, action, effect })),
    }),
  shareLinks: (id: string) => api<ShareLink[]>('GET', `/content/${enc(id)}/share-links`),
  createShareLink: (id: string, body: { expiresAt: string; allowComment: boolean }) =>
    api<CreateShareLinkResult>('POST', `/content/${enc(id)}/share-links`, body),
  revokeShareLink: (id: string, linkId: string) => api<void>('DELETE', `/content/${enc(id)}/share-links/${enc(linkId)}`),
  resolveShareLink: (token: string) => api<ShareLinkPage>('GET', `/share/${enc(token)}`),
  addLabel: (id: string, name: string) => api<string[]>('POST', `/content/${enc(id)}/labels`, { name }),
  removeLabel: (id: string, name: string) => api<string[]>('DELETE', `/content/${enc(id)}/labels/${enc(name)}`),
  updateGovernance: (id: string, body: {
    ownerUserId?: string | null
    reviewOwnerUserId?: string | null
    clearReviewOwner?: boolean
    reviewAt?: string | null
    clearReviewAt?: boolean
    classification?: string | null
    lifecycleStatus?: string | null
    markReviewed?: boolean
  }) => api<Page>('PUT', `/content/${enc(id)}/governance`, body),
  reviewDue: (opts: { ownerUserId?: string; take?: number } = {}) => {
    const p = new URLSearchParams()
    if (opts.ownerUserId) p.set('ownerUserId', opts.ownerUserId)
    if (opts.take != null) p.set('take', String(opts.take))
    const qs = p.toString()
    return api<ContentListItem[]>('GET', `/content/review-due${qs ? `?${qs}` : ''}`)
  },
  relationships: (id: string) => api<KnowledgeRelationship[]>('GET', `/content/${enc(id)}/relationships`),
  knowledgeGraph: (id: string, depth?: number) =>
    api<KnowledgeGraph>('GET', `/content/${enc(id)}/graph${depth ? `?depth=${depth}` : ''}`),
  knowledgeRecords: (opts: { kind: string; spaceKey?: string; lifecycleStatus?: string; skip?: number; take?: number }) => {
    const p = new URLSearchParams({ kind: opts.kind })
    if (opts.spaceKey) p.set('spaceKey', opts.spaceKey)
    if (opts.lifecycleStatus) p.set('lifecycleStatus', opts.lifecycleStatus)
    if (opts.skip != null) p.set('skip', String(opts.skip))
    if (opts.take != null) p.set('take', String(opts.take))
    return api<ContentListItem[]>('GET', `/knowledge-records?${p}`)
  },
  createRelationship: (id: string, body: { relationshipType: string; targetContentId: string }) =>
    api<KnowledgeRelationship>('POST', `/content/${enc(id)}/relationships`, body),
  removeRelationship: (id: string, relationshipId: string) =>
    api<void>('DELETE', `/content/${enc(id)}/relationships/${enc(relationshipId)}`),
  suggestLabels: (prefix: string) => api<string[]>('GET', `/labels?prefix=${enc(prefix)}`),
  labelContent: (name: string) => api<ContentListItem[]>('GET', `/labels/${enc(name)}/content`),
  labelDetail: (slug: string) => api<LabelDetail>('GET', `/labels/${enc(slug)}`),
  labelSearch: (q: { tags: string; tagMode?: 'any' | 'all'; includeDescendants?: boolean; spaceKey?: string; skip?: number; take?: number }) => {
    const p = new URLSearchParams()
    p.set('tags', q.tags)
    if (q.tagMode) p.set('tagMode', q.tagMode)
    if (q.includeDescendants) p.set('includeDescendants', 'true')
    if (q.spaceKey) p.set('spaceKey', q.spaceKey)
    if (q.skip != null) p.set('skip', String(q.skip))
    if (q.take != null) p.set('take', String(q.take))
    return api<LabelPageSearch>('GET', `/labels/search?${p}`)
  },
  /** Heuristic suggestions (EKOS-9); AI suggestions come from `aiApi.labelSuggestions`. */
  labelSuggestionsForPage: (id: string) =>
    api<{ slug: string; displayName: string; source: string }[]>('GET', `/content/${enc(id)}/label-suggestions`),
  adminLabels: (q?: { q?: string; archived?: boolean; skip?: number; take?: number }) => {
    const p = new URLSearchParams()
    if (q?.q) p.set('q', q.q)
    if (q?.archived != null) p.set('archived', String(q.archived))
    if (q?.skip != null) p.set('skip', String(q.skip))
    if (q?.take != null) p.set('take', String(q.take))
    const qs = p.toString()
    return api<LabelInfo[]>('GET', `/admin/labels${qs ? `?${qs}` : ''}`)
  },
  adminCreateLabel: (body: LabelWrite) => api<LabelInfo>('POST', '/admin/labels', body),
  adminUpdateLabel: (id: string, body: LabelWrite) => api<LabelInfo>('PUT', `/admin/labels/${enc(id)}`, body),
  adminArchiveLabel: (id: string) => api<LabelInfo>('POST', `/admin/labels/${enc(id)}/archive`),
  adminRestoreLabel: (id: string) => api<LabelInfo>('POST', `/admin/labels/${enc(id)}/restore`),
  adminDeleteLabel: (id: string) => api<void>('DELETE', `/admin/labels/${enc(id)}`),
  adminMergeLabelsPreview: (sourceId: string, destinationId: string) =>
    api<LabelMergePreview>('POST', '/admin/labels/merge/preview', { sourceId, destinationId }),
  adminMergeLabels: (sourceId: string, destinationId: string) =>
    api<LabelInfo>('POST', '/admin/labels/merge', { sourceId, destinationId }),
  adminLabelAnalytics: () => api<LabelAnalytics>('GET', '/admin/labels/analytics'),
  knowledgeRecordsBackfill: () =>
    api<{ decisionTagged: number; incidentTagged: number; systemTagged: number; scanned: number; skipped: number }>(
      'POST',
      '/admin/knowledge-records/backfill',
      {},
    ),
  knowledgeMaintenance: (take = 50) =>
    api<KnowledgeMaintenanceSuggestion[]>('GET', `/admin/knowledge-maintenance?take=${take}`),
  quickFind: (q: string) =>
    api<{ spaces: SpaceSummary[]; content: ContentListItem[]; tasks: QuickFindTask[] }>('GET', `/quick-find?q=${enc(q)}&limit=10`),
  spaceTemplates: (key: string) => api<Template[]>('GET', `/spaces/${enc(key)}/templates`),
  createSpaceTemplate: (key: string, body: { name: string; description: string | null; body: RaaviDoc; category?: string | null; variables?: TemplateVariable[] | null }) =>
    api<Template>('POST', `/spaces/${enc(key)}/templates`, body),
  globalTemplates: () => api<Template[]>('GET', '/templates'),
  createGlobalTemplate: (body: { name: string; description: string | null; body: RaaviDoc; category?: string | null; variables?: TemplateVariable[] | null }) =>
    api<Template>('POST', '/templates', body),
  template: (id: string) => versioned(apiRequest<Template>('GET', `/templates/${enc(id)}`)),
  updateTemplate: (id: string, etag: string | null, body: { name: string; description: string | null; body: RaaviDoc; category?: string | null; variables?: TemplateVariable[] | null }) =>
    versioned(apiRequest<Template>('PUT', `/templates/${enc(id)}`, body, { ifMatch: etag })),
  templateRevisions: (id: string) => api<TemplateRevision[]>('GET', `/templates/${enc(id)}/revisions`),
  restoreTemplateRevision: (id: string, revision: number, etag: string | null) =>
    versioned(apiRequest<Template>('POST', `/templates/${enc(id)}/revisions/${revision}/restore`, {}, { ifMatch: etag })),
  deleteTemplate: (id: string) => api<void>('DELETE', `/templates/${enc(id)}`),
  spacePageFields: (key: string) => versioned(apiRequest<SpacePageFieldSchema>('GET', `/spaces/${enc(key)}/page-fields`)),
  updateSpacePageFields: (key: string, etag: string | null, body: SpacePageFieldSchemaInput) =>
    versioned(apiRequest<SpacePageFieldSchema>('PUT', `/spaces/${enc(key)}/page-fields`, body, { ifMatch: etag })),
  requestPlaybooks: (key: string) => api<SpaceRequestPlaybook[]>('GET', `/spaces/${enc(key)}/request-playbooks`),
  createRequestPlaybook: (key: string, body: SpaceRequestPlaybookInput) =>
    api<SpaceRequestPlaybook>('POST', `/spaces/${enc(key)}/request-playbooks`, body),
  updateRequestPlaybook: (key: string, id: string, etag: string | null, body: SpaceRequestPlaybookInput) =>
    versioned(apiRequest<SpaceRequestPlaybook>('PUT', `/spaces/${enc(key)}/request-playbooks/${enc(id)}`, body, { ifMatch: etag })),
  deleteRequestPlaybook: (key: string, id: string) => api<void>('DELETE', `/spaces/${enc(key)}/request-playbooks/${enc(id)}`),
  submitPageRequest: (key: string, body: SubmitPageRequestBody) =>
    api<SubmitPageRequestResult>('POST', `/spaces/${enc(key)}/page-requests`, body),
  contentCustomFields: (id: string) => versioned(apiRequest<ContentCustomFields>('GET', `/content/${enc(id)}/custom-fields`)),
  updateContentCustomFields: (id: string, etag: string | null, body: { values: Record<string, CellValue> }) =>
    versioned(apiRequest<ContentCustomFields>('PUT', `/content/${enc(id)}/custom-fields`, body, { ifMatch: etag })),
  tenantPermissions: () => api<{ grants: Grant[] }>('GET', '/tenant/permissions'),
  saveTenantPermissions: (grants: Grant[]) =>
    api<{ grants: Grant[] }>('PUT', '/tenant/permissions', { grants: grants.map(({ subjectType, subjectId, action, effect }) => ({ subjectType, subjectId, action, effect })) }),
  draft: (id: string) => versioned(apiRequest<Draft>('GET', `/content/${enc(id)}/draft`)),
  saveDraft: (id: string, etag: string | null, body: { title: string; body: RaaviDoc | null }) => versioned(apiRequest<Draft>('PUT', `/content/${enc(id)}/draft`, body, { ifMatch: etag })),
  discardDraft: (id: string) => api<void>('DELETE', `/content/${enc(id)}/draft`),
  publish: (id: string, draftEtag: string | null, body: { changeSummary: string | null; publishAt: string | null }) =>
    versioned(apiRequest<{ outcome: PublishOutcome; page: Page }>('POST', `/content/${enc(id)}/publish`, body, { ifMatch: draftEtag })),
  cancelSchedule: (id: string) => api<Draft>('DELETE', `/content/${enc(id)}/schedule`),
  version: (id: string, n: number) => api<Version>('GET', `/content/${enc(id)}/versions/${n}`),
  diff: (id: string, from: number, to: number | 'draft') => api<Diff>('GET', `/content/${enc(id)}/diff?from=${from}&to=${to}`),
  restoreVersion: (id: string, n: number, etag: string | null) =>
    versioned(apiRequest<{ outcome: PublishOutcome; page: Page }>('POST', `/content/${enc(id)}/versions/${n}/restore`, undefined, { ifMatch: etag })),
  publishRequests: (key: string) => api<PublishRequest[]>('GET', `/spaces/${enc(key)}/publish-requests?pending=true`),
  decide: (requestId: string, approve: boolean, comment: string | null) =>
    api<{ outcome: PublishOutcome; page: Page }>('POST', `/publish-requests/${enc(requestId)}/${approve ? 'approve' : 'reject'}`, { comment }),
  setPublishing: (key: string, etag: string | null, requireApproval: boolean) => versioned(apiRequest<Space>('PUT', `/spaces/${enc(key)}/publishing`, { requireApproval }, { ifMatch: etag })),
  setPageSidebar: (
    key: string,
    etag: string | null,
    body: { showGovernance: boolean; showRelationships: boolean; showRelatedTasks: boolean; showApprovals: boolean },
  ) =>
    versioned(
      apiRequest<Space>(
        'PUT',
        `/spaces/${enc(key)}/page-sidebar`,
        {
          showGovernance: body.showGovernance,
          showRelationships: body.showRelationships,
          showRelatedTasks: body.showRelatedTasks,
          showApprovals: body.showApprovals,
        },
        { ifMatch: etag },
      ),
    ),
  setSpacePresentation: (key: string, etag: string | null, body: { pageBodyDirection: string; pageBodyExtraClass: string | null }) =>
    versioned(apiRequest<Space>('PUT', `/spaces/${enc(key)}/presentation`, body, { ifMatch: etag })),
  trashList: (key: string) => api<TrashItem[]>('GET', `/spaces/${enc(key)}/trash`),
  restoreFromTrash: (id: string) => api<Page>('POST', `/content/${enc(id)}/restore-from-trash`),
  purge: (id: string) => api<void>('DELETE', `/content/${enc(id)}/purge`),
  collaborationConfig: () => api<{ enabled: boolean }>('GET', '/collaboration/config'),
  collaborationTicket: (contentId: string) => api<{ ticket: string; documentName: string; url: string; permission: string; expiresAt: string }>('POST', '/collaboration/tickets', { contentId }),
  saveDraftTitle: (id: string, title: string) => api<Draft>('PUT', `/content/${enc(id)}/draft/title`, { title }),
  myDrafts: () => api<ContentListItem[]>('GET', '/me/drafts'),
  directory: (q: string) => api<DirectoryEntry[]>('GET', `/directory?q=${enc(q)}`),
  editorSchema: () => api<{ schema: string; schemaVersion: number; maxBytes: number; extensions: { id: string; name: string; version: number; kind: string; insertable: boolean }[] }>('GET', '/editor/schema'),
  linkRewrites: () => api<{ prefix: string; baseUrl: string }[]>('GET', '/editor/link-rewrites'),
  contentHtml: (id: string) => api<{ html: string }>('GET', `/content/${enc(id)}/html`),
  upload: (contentId: string, file: File) => {
    const form = new FormData()
    form.append('file', file, file.name)
    return apiUpload<Attachment>(`/content/${enc(contentId)}/attachments`, form)
  },
  publicPortalAdmin: (key: string) => api<PublicPortalAdmin>('GET', `/spaces/${enc(key)}/public-portal`),
  updatePublicPortal: (key: string, body: UpdatePublicPortalRequest) => api<PublicPortalAdmin>('PUT', `/spaces/${enc(key)}/public-portal`, body),
  publicPagesMatrix: (key: string) => api<PublicPageMatrixItem[]>('GET', `/spaces/${enc(key)}/public-pages`),
  pagePublicAccess: (contentId: string) => api<PagePublicAccess>('GET', `/content/${enc(contentId)}/public-access`),
  pageSeo: (contentId: string) => api<PageSeo>('GET', `/content/${enc(contentId)}/seo`),
  updatePageSeo: (contentId: string, body: UpdatePageSeoRequest) =>
    api<PageSeo>('PUT', `/content/${enc(contentId)}/seo`, body),
  pageHighlights: (contentId: string) => api<PageHighlights>('GET', `/content/${enc(contentId)}/highlights`),
  putPageHighlights: (contentId: string, items: PageHighlight[]) =>
    api<PageHighlights>('PUT', `/content/${enc(contentId)}/highlights`, { items }),
  mergeGuestHighlights: () =>
    api<{ pagesMerged: number; highlightsAdded: number }>('POST', '/me/highlights/merge-guest', {}),
  updatePagePublicSettings: (contentId: string, body: UpdatePagePublicSettingsRequest) =>
    api<PublicPageMatrixItem>('PUT', `/content/${enc(contentId)}/public-settings`, body),
  createPublicPreviewToken: (key: string, contentId: string) =>
    api<{ token: string; expiresAt: string }>('POST', `/spaces/${enc(key)}/public-portal/preview-token`, { contentId }),
  bulkPublishSpacePages: (key: string) =>
    api<{ published: number; skipped: number }>('POST', `/spaces/${enc(key)}/public-pages/bulk-publish`),
  shortcuts: (key: string) => api<Shortcut[]>('GET', `/spaces/${enc(key)}/shortcuts`),
  saveShortcuts: (key: string, items: { label: string; href: string; icon?: string | null }[]) =>
    api<Shortcut[]>('PUT', `/spaces/${enc(key)}/shortcuts`, items),
  blogPosts: (key: string, page = 1, pageSize = 20) =>
    api<BlogPostSummary[]>('GET', `/spaces/${enc(key)}/blog?page=${page}&pageSize=${pageSize}`),
  createBlogPost: (key: string, body: { title: string; body?: unknown; featured?: boolean }) =>
    api<BlogPost>('POST', `/spaces/${enc(key)}/blog`, body),
  blogPost: (id: string) => api<BlogPost>('GET', `/blog/${enc(id)}`),
  unfurl: (url: string) => api<{ url: string; title: string | null; description: string | null; image: string | null; provider: string | null }>('GET', `/content/unfurl?url=${enc(url)}`),
  search: (
    q: string,
    spaces?: string[],
    page = 1,
    pageSize = 20,
    facets?: {
      authorId?: string
      updatedAfter?: string
      updatedBefore?: string
      contentType?: string
      labels?: string[]
      customFields?: { fieldId: string; value: string }[]
      taskCategory?: string
    },
  ) => {
    const p = new URLSearchParams({ page: String(page), pageSize: String(pageSize) })
    if (q.trim()) p.set('q', q.trim())
    if (facets?.taskCategory) p.set('taskCategory', facets.taskCategory)
    spaces?.forEach(s => p.append('spaces', s))
    if (facets?.authorId) p.set('authorId', facets.authorId)
    if (facets?.updatedAfter) p.set('updatedAfter', facets.updatedAfter)
    if (facets?.updatedBefore) p.set('updatedBefore', facets.updatedBefore)
    if (facets?.contentType) p.set('contentType', facets.contentType)
    if (facets?.labels?.length) p.set('labels', facets.labels.join(','))
    facets?.customFields?.forEach((cf) => p.append('cf', `${cf.fieldId}:${cf.value}`))
    return api<WikiSearchPage>('GET', `/search?${p}`)
  },
  attachmentQuota: () => api<AttachmentQuota>('GET', '/attachments/quota'),
  pushKey: () => api<{ publicKey: string }>('GET', '/notifications/push/key'),
  pushSubscribe: (body: { endpoint: string; p256dh: string; auth: string }) =>
    api<void>('POST', '/notifications/push/subscribe', body),
  pushUnsubscribe: (body: { endpoint: string }) =>
    api<void>('DELETE', '/notifications/push/subscribe', body),
  recentlyUpdated: (spaceKey: string, limit: number) =>
    api<{ id: string; title: string; slug: string; spaceKey: string; updatedAt: string }[]>(
      'GET', `/spaces/${enc(spaceKey)}/recent?limit=${limit}`),
  getExcerpt: (pageId: string) =>
    api<{ pageId: string; title: string; html: string }>('GET', `/content/${enc(pageId)}/excerpt`),
  searchPages: (q: string, limit = 10) =>
    api<{ id: string; title: string; spaceKey: string }[]>('GET', `/content/search-titles?q=${enc(q)}&limit=${limit}`),
  exportPageUrl: (contentId: string, format: 'html' | 'docx' = 'html') =>
    `/api/v1/content/${enc(contentId)}/export?format=${format}`,
  pageAnalytics: (contentId: string) =>
    api<{ totalViews: number; last30DaysViews: number; daily: { date: string; views: number }[] }>('GET', `/content/${enc(contentId)}/analytics`),
  popularPages: (spaceKey: string, days = 30) =>
    api<{ contentId: string; title: string | null; spaceKey: string | null; views: number }[]>('GET', `/spaces/${enc(spaceKey)}/analytics/popular?days=${days}`),
  spaceQuality: (spaceKey: string, take = 30) =>
    api<KnowledgeMaintenanceSuggestion[]>('GET', `/spaces/${enc(spaceKey)}/quality?take=${take}`),
  spaceQualityTrends: (spaceKey: string, days = 30) =>
    api<SpaceQualityTrendPoint[]>('GET', `/spaces/${enc(spaceKey)}/quality/trends?days=${days}`),
}

export interface SpaceQualityTrendPoint {
  day: string
  reviewDue: number
  stale: number
  nearDuplicate: number
}

export interface Shortcut {
  id: string
  label: string
  href: string
  icon: string | null
  order: number
}

export interface BlogPostSummary {
  id: string
  spaceKey: string
  title: string
  slug: string
  status: ContentStatus
  createdBy: string
  createdByName: string | null
  createdAt: string
  updatedAt: string
  featured: boolean
  version: number
}

export interface BlogPost extends BlogPostSummary {
  spaceId: string
  spaceName: string
  body: unknown | null
  revision: number
  rights: ContentRights
}

export interface PublicPortalAdmin {
  tenantFeatureEnabled: boolean
  enabled: boolean
  portalTitle: string | null
  portalDescription: string | null
  defaultLocale: string
  homePageContentId: string | null
  showSearch: boolean
  showToc: boolean
  showBreadcrumbs: boolean
  showLastUpdated: boolean
  showContributors: boolean
  footerMarkdown: string | null
  seoSiteName: string | null
  defaultOgImageUrl: string | null
  portalRevision: number
  updatedAt: string
}

export interface UpdatePublicPortalRequest {
  enabled: boolean
  portalTitle: string | null
  portalDescription: string | null
  defaultLocale: string
  homePageContentId: string | null
  showSearch: boolean
  showToc: boolean
  showBreadcrumbs: boolean
  showLastUpdated: boolean
  showContributors: boolean
  footerMarkdown: string | null
  seoSiteName: string | null
  defaultOgImageUrl: string | null
}

export interface PagePublicAccess {
  isPublic: boolean
  allowSearchIndexing: boolean
  metaDescription: string | null
  seoTitle: string | null
  canonicalUrl: string | null
  ogImageUrl: string | null
  robotsNoArchive: boolean
  suggestedMetaDescription: string | null
  defaultCanonicalPath: string
  spaceKey: string
  slug: string
  publicPath: string
  wikiPublished: boolean
  canManage: boolean
}

export interface PageSeo {
  seoTitle: string | null
  metaDescription: string | null
  canonicalUrl: string | null
  ogImageUrl: string | null
  robotsNoArchive: boolean
  allowSearchIndexing: boolean
  isPublic: boolean
  suggestedMetaDescription: string | null
  defaultCanonicalPath: string
  canEdit: boolean
  titleLength: number
  titleLong: boolean
  descriptionLength: number
  descriptionShort: boolean
  descriptionLong: boolean
  imagesMissingAlt: number
}

export interface UpdatePageSeoRequest {
  seoTitle: string | null
  metaDescription: string | null
  canonicalUrl: string | null
  ogImageUrl: string | null
  robotsNoArchive: boolean
}

export interface PageHighlight {
  id: string
  color: string
  exact: string
  prefix: string
  suffix: string
  savedAtVersionId: string | null
  createdAt: string
}

export interface PageHighlights {
  items: PageHighlight[]
  contentVersionId: string | null
}

export interface PublicPageMatrixItem {
  contentId: string
  title: string
  slug: string
  wikiPublished: boolean
  isPublic: boolean
  allowSearchIndexing: boolean
  viewRestrictionsBlockPublic: boolean
  metaDescription: string | null
  seoTitle: string | null
  robotsNoArchive: boolean
  settingsRevision: number
}

export interface UpdatePagePublicSettingsRequest {
  isPublic: boolean
  allowSearchIndexing: boolean
  metaDescription: string | null
  seoTitle?: string | null
  canonicalUrl?: string | null
  ogImageUrl?: string | null
  robotsNoArchive?: boolean
}

/** Router location of a content item (ids identify content; the slug only decorates the URL). */
export function contentRoute(item: { id: string; slug?: string; spaceKey: string }) {
  return { name: 'page', params: { key: item.spaceKey, id: item.id, slug: item.slug || undefined } }
}

/** Same-site href stored in the document for a page (opaque path; no structured pageId attrs). */
export function contentHref(item: { id: string; spaceKey: string }) {
  return `/spaces/${item.spaceKey}/pages/${item.id}`
}

export interface WikiSearchHit {
  contentId: string
  spaceId: string
  spaceKey: string
  title: string
  score: number
}

export interface WikiTaskSearchHit {
  taskId: string
  displayNumber: string
  spaceKey: string
  title: string
  status: string
}

export interface WikiSearchPage {
  items: WikiSearchHit[]
  total: number
  page: number
  pageSize: number
  tasks?: WikiTaskSearchHit[]
}

export interface AttachmentQuota {
  usedBytes: number
  limitBytes: number
}
