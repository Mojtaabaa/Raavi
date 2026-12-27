import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import PrimeVue from 'primevue/config'
import { createRaaviI18n } from '@/core/i18n'
import EditorAiDialog from '@/modules/ai/EditorAiDialog.vue'

const { editorSummarize, editorContinue } = vi.hoisted(() => {
  const answer = { text: 'Shorter text.', model: 'test', promptTokens: 1, completionTokens: 1, truncated: false }
  return {
    editorSummarize: vi.fn(async () => answer),
    editorContinue: vi.fn(async () => ({ ...answer, text: ' Next.' })),
  }
})

vi.mock('@/core/api/ai', () => ({
  aiApi: { editorSummarize, editorContinue },
}))

async function settle(ms = 40) {
  await flushPromises()
  await new Promise((r) => setTimeout(r, ms))
}

const q = <T extends Element>(sel: string) => document.body.querySelector<T>(sel)!

describe('editor AI dialog', () => {
  let w: VueWrapper

  beforeEach(() => {
    editorSummarize.mockClear()
    editorContinue.mockClear()
  })

  afterEach(() => {
    w?.unmount()
    document.body.innerHTML = ''
  })

  it('requires consent before calling the API and emits apply with replace range', async () => {
    w = mount(EditorAiDialog, {
      attachTo: document.body,
      props: {
        pageId: 'p1',
        selection: 'Long paragraph to shorten.',
        from: 10,
        to: 38,
        action: 'summarize',
      },
      global: { plugins: [createRaaviI18n('en'), PrimeVue] },
    })
    await settle()

    expect(q<HTMLButtonElement>('[data-testid="editor-ai-run"]').disabled).toBe(true)
    q<HTMLInputElement>('#ai-consent').click()
    await settle()
    expect(q<HTMLButtonElement>('[data-testid="editor-ai-run"]').disabled).toBe(false)

    q<HTMLButtonElement>('[data-testid="editor-ai-run"]').click()
    await settle()

    expect(editorSummarize).toHaveBeenCalledWith('p1', 'Long paragraph to shorten.', true)
    q<HTMLButtonElement>('[data-testid="editor-ai-apply"]').click()
    expect(w.emitted('apply')![0]).toEqual(['Shorter text.', 10, 38, true])
  })

  it('inserts after the selection for continue action', async () => {
    w = mount(EditorAiDialog, {
      attachTo: document.body,
      props: { pageId: 'p1', selection: 'End.', from: 5, to: 9, action: 'continue' },
      global: { plugins: [createRaaviI18n('en'), PrimeVue] },
    })
    await settle()
    q<HTMLInputElement>('#ai-consent').click()
    await settle()
    q<HTMLButtonElement>('[data-testid="editor-ai-run"]').click()
    await settle()
    q<HTMLButtonElement>('[data-testid="editor-ai-apply"]').click()
    expect(editorContinue).toHaveBeenCalled()
    expect(w.emitted('apply')![0]).toEqual([' Next.', 5, 9, false])
  })
})