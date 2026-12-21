import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mount, flushPromises } from '@vue/test-utils'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import TaskAttachmentsPanel from '@/modules/tasks/TaskAttachmentsPanel.vue'
import { createRaaviI18n } from '@/core/i18n'
import * as tasksApiModule from '@/core/api/tasks'
import { createPinia, setActivePinia } from 'pinia'

describe('TaskAttachmentsPanel', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    setActivePinia(createPinia())
  })

  it('shows preview for images and download-only row for zip', async () => {
    vi.spyOn(tasksApiModule.tasksApi, 'attachments').mockResolvedValue([
      {
        id: 'a1',
        taskId: 't1',
        commentId: null,
        fileName: 'photo.png',
        mediaType: 'image/png',
        size: 1024,
        isImage: true,
        createdAt: '2026-12-01T10:00:00Z',
        createdBy: 'u1',
        createdByName: 'Sara',
      },
      {
        id: 'a2',
        taskId: 't1',
        commentId: null,
        fileName: 'data.zip',
        mediaType: 'application/zip',
        size: 2048,
        isImage: false,
        createdAt: '2026-12-01T10:00:00Z',
        createdBy: 'u1',
        createdByName: null,
      },
    ])

    const w = mount(TaskAttachmentsPanel, {
      props: { taskId: 't1', canEdit: false },
      global: { plugins: [createRaaviI18n('en'), PrimeVue, ToastService] },
    })
    await flushPromises()

    expect(w.find('[data-testid="attach-preview-img"]').exists()).toBe(true)
    expect(w.findAll('[data-testid="task-attachment-download-row"]')).toHaveLength(1)
    expect(w.find('[data-testid="task-attachment-download"]').exists()).toBe(true)
  })
})