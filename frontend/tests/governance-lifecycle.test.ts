import { describe, expect, it } from 'vitest'
import { mount, flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import GovernancePanel from '@/modules/wiki/components/GovernancePanel.vue'
import { createRaaviI18n } from '@/core/i18n'
import type { Page } from '@/core/api/wiki'
import { textToDoc } from '@/modules/wiki/docText'

function pageWithLife(lifecycleStatus: string): Page {
  return {
    id: 'p1',
    spaceId: 's1',
    spaceKey: 'ENG',
    spaceName: 'Eng',
    parentId: null,
    contentType: 'page',
    title: 'ADR-1',
    slug: 'adr-1',
    status: 'Current',
    body: textToDoc('x'),
    version: 1,
    publishedChangeSummary: null,
    labels: [],
    breadcrumbs: [],
    isRestricted: false,
    createdBy: 'u1',
    createdByName: 'Sara',
    createdAt: '2026-12-05T12:00:00Z',
    updatedBy: 'u1',
    updatedByName: 'Sara',
    updatedAt: '2026-12-05T12:00:00Z',
    revision: 1,
    rights: { canEdit: true, canCreateChild: true, canMove: true, canArchive: true, canDelete: true, canRestrict: true, canPublish: true, canApprove: true, canComment: true, canModerateComments: true },
    publishedAt: '2026-12-05T12:00:00Z',
    hasDraft: false,
    draftUpdatedAt: null,
    scheduledPublishAt: null,
    pendingApproval: false,
    requirePublishApproval: false,
    governance: {
      ownerUserId: 'u1',
      ownerName: 'Sara',
      reviewOwnerUserId: null,
      reviewOwnerName: null,
      reviewAt: null,
      lastReviewedAt: null,
      classification: 'Internal',
      lifecycleStatus,
      recordKind: 'Decision',
      reviewDue: false,
    },
    showPageGovernance: true,
    showPageRelationships: true,
    showPageRelatedTasks: true,
    showPageApprovals: true,
  }
}

describe('governance lifecycle actions', () => {
  it('shows submit for review when stewardship is Draft', async () => {
    setActivePinia(createPinia())
    const wrapper = mount(GovernancePanel, {
      props: { page: pageWithLife('Draft'), canEdit: true },
      global: { plugins: [createRaaviI18n('en'), PrimeVue, ToastService] },
    })
    await flushPromises()
    expect(wrapper.find('[data-testid="gov-submit-review"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="gov-mark-approved"]').exists()).toBe(false)
    wrapper.unmount()
  })

  it('shows approve and mark current when InReview', async () => {
    setActivePinia(createPinia())
    const wrapper = mount(GovernancePanel, {
      props: { page: pageWithLife('InReview'), canEdit: true },
      global: { plugins: [createRaaviI18n('en'), PrimeVue, ToastService] },
    })
    await flushPromises()
    expect(wrapper.find('[data-testid="gov-mark-approved"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="gov-mark-current"]').exists()).toBe(true)
    wrapper.unmount()
  })
})