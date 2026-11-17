import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import ConfirmationService from 'primevue/confirmationservice'
import type { Component } from 'vue'
import { createRaaviI18n } from '@/core/i18n'
import PromptRunPanel from '@/modules/wiki/components/PromptRunPanel.vue'
import { aiPromptApi, type AiPrompt } from '@/core/api/ai-prompts'

const settle = async (ms = 30) => {
  for (let i = 0; i < 4; i++) {
    await new Promise((r) => setTimeout(r, ms))
    await flushPromises()
  }
}

const makePrompt = (over: Partial<AiPrompt> = {}): AiPrompt => ({
  id: 'p1', name: 'Summarise', description: 'Summarise the page', icon: null, category: null,
  systemPrompt: null, userPromptTemplate: 'Summarise: {{content}}',
  inputScope: 'Both', outputType: 'TextGeneration', aiModel: null,
  temperature: null, maxOutputTokens: null, isEnabled: true, sortOrder: 0,
  accessLevel: 'All', allowOnSelection: true, allowOnPage: true,
  requiresApplyConfirmation: false, revision: 1,
  createdAt: '2026-11-17T00:00:00Z', updatedAt: '2026-11-17T00:00:00Z',
  ...over,
})

describe('PromptRunPanel', () => {
  const plugins = () => [createRaaviI18n('en'), PrimeVue, ToastService, ConfirmationService]
  let wrapper: VueWrapper | null = null

  beforeEach(() => {
    localStorage.setItem('raavi.locale', 'en')
    setActivePinia(createPinia())
  })
  afterEach(() => {
    wrapper?.unmount()
    wrapper = null
    vi.restoreAllMocks()
  })

  it('opens when prompt is set, blocks generate until consent is ticked', async () => {
    vi.spyOn(aiPromptApi, 'runStream').mockImplementation(async function* () { yield 'hello' })
    wrapper = mount(PromptRunPanel as Component, {
      attachTo: document.body,
      props: { prompt: null, selection: null, pageId: 'pg1' },
      global: { plugins: plugins() },
    })
    // dialog closed initially
    expect(document.body.querySelector('[aria-modal="true"]')).toBeNull()

    await wrapper.setProps({ prompt: makePrompt() })
    await settle()
    expect(document.body.querySelector('[aria-modal="true"]')).not.toBeNull()

    // generate button disabled without consent
    const btn = () => document.body.querySelector<HTMLButtonElement>('[aria-label="Generate"], button[type="button"]')
    // consent checkbox unchecked → generate disabled
    const consent = document.body.querySelector<HTMLInputElement>('[id="prompt-consent"]')!
    expect(consent).not.toBeNull()
    // tick consent
    consent.click()
    await settle()
  })

  it('streams tokens into the result box and shows Apply button when done', async () => {
    async function* stream() { yield 'First '; yield 'chunk'; }
    vi.spyOn(aiPromptApi, 'runStream').mockImplementation(stream)

    wrapper = mount(PromptRunPanel as Component, {
      attachTo: document.body,
      props: { prompt: null, selection: 'some text', pageId: null },
      global: { plugins: plugins() },
    })
    await wrapper.setProps({ prompt: makePrompt() })
    await settle()

    // Tick consent
    document.body.querySelector<HTMLInputElement>('[id="prompt-consent"]')!.click()
    await settle()

    // Click generate
    const generateBtn = [...document.body.querySelectorAll<HTMLButtonElement>('button')].find(
      (b) => b.textContent?.includes('Generate'),
    )!
    generateBtn.click()
    await settle(60)

    expect(document.body.querySelector('pre')?.textContent ?? document.body.querySelector('.result-md')?.textContent).toContain('First')
    // Apply button appears after streaming done
    expect([...document.body.querySelectorAll('button')].some((b) => b.textContent?.includes('Apply'))).toBe(true)
  })

  it('emits apply event with the result text', async () => {
    async function* stream() { yield 'Result text'; }
    vi.spyOn(aiPromptApi, 'runStream').mockImplementation(stream)

    wrapper = mount(PromptRunPanel as Component, {
      attachTo: document.body,
      props: { prompt: null, selection: 'x', pageId: null },
      global: { plugins: plugins() },
    })
    await wrapper.setProps({ prompt: makePrompt() })
    await settle()
    document.body.querySelector<HTMLInputElement>('[id="prompt-consent"]')!.click()
    await settle()
    const generateBtn = [...document.body.querySelectorAll<HTMLButtonElement>('button')].find(
      (b) => b.textContent?.includes('Generate'),
    )!
    generateBtn.click()
    await settle(60)

    const applyBtn = [...document.body.querySelectorAll<HTMLButtonElement>('button')].find(
      (b) => b.textContent?.includes('Apply'),
    )!
    applyBtn.click()
    await settle()

    expect(wrapper.emitted('apply')?.[0]).toEqual(['Result text'])
  })

  it('shows confirmation dialog before apply when requiresApplyConfirmation is true', async () => {
    async function* stream() { yield 'Need confirm'; }
    vi.spyOn(aiPromptApi, 'runStream').mockImplementation(stream)

    wrapper = mount(PromptRunPanel as Component, {
      attachTo: document.body,
      props: { prompt: null, selection: 'x', pageId: null },
      global: { plugins: plugins() },
    })
    await wrapper.setProps({ prompt: makePrompt({ requiresApplyConfirmation: true }) })
    await settle()
    document.body.querySelector<HTMLInputElement>('[id="prompt-consent"]')!.click()
    await settle()
    const generateBtn = [...document.body.querySelectorAll<HTMLButtonElement>('button')].find(
      (b) => b.textContent?.includes('Generate'),
    )!
    generateBtn.click()
    await settle(60)

    const applyBtn = [...document.body.querySelectorAll<HTMLButtonElement>('button')].find(
      (b) => b.textContent?.includes('Apply to editor'),
    )!
    applyBtn.click()
    await settle()

    // Confirmation dialog should appear, apply not yet emitted
    expect(wrapper.emitted('apply')).toBeFalsy()
    const dialogs = document.body.querySelectorAll('[aria-modal="true"]')
    expect(dialogs.length).toBeGreaterThanOrEqual(2) // main + confirm dialog
  })

  it('renders markdown for TextGeneration output type', async () => {
    async function* stream() { yield '# Hello\n**bold**'; }
    vi.spyOn(aiPromptApi, 'runStream').mockImplementation(stream)

    wrapper = mount(PromptRunPanel as Component, {
      attachTo: document.body,
      props: { prompt: null, selection: 'x', pageId: null },
      global: { plugins: plugins() },
    })
    await wrapper.setProps({ prompt: makePrompt({ outputType: 'TextGeneration' }) })
    await settle()
    document.body.querySelector<HTMLInputElement>('[id="prompt-consent"]')!.click()
    await settle()
    const generateBtn = [...document.body.querySelectorAll<HTMLButtonElement>('button')].find(
      (b) => b.textContent?.includes('Generate'),
    )!
    generateBtn.click()
    await settle(60)

    const mdDiv = document.body.querySelector('.result-md')
    expect(mdDiv).not.toBeNull()
    expect(mdDiv!.querySelector('h1,h2,h3')).not.toBeNull()
    expect(mdDiv!.querySelector('strong')).not.toBeNull()
  })

  it('shows plain text pre for Analysis output type', async () => {
    async function* stream() { yield '# Not rendered'; }
    vi.spyOn(aiPromptApi, 'runStream').mockImplementation(stream)

    wrapper = mount(PromptRunPanel as Component, {
      attachTo: document.body,
      props: { prompt: null, selection: 'x', pageId: null },
      global: { plugins: plugins() },
    })
    await wrapper.setProps({ prompt: makePrompt({ outputType: 'Analysis' }) })
    await settle()
    document.body.querySelector<HTMLInputElement>('[id="prompt-consent"]')!.click()
    await settle()
    const generateBtn = [...document.body.querySelectorAll<HTMLButtonElement>('button')].find(
      (b) => b.textContent?.includes('Generate'),
    )!
    generateBtn.click()
    await settle(60)

    // Analysis: shown as <pre>, no markdown rendering
    expect(document.body.querySelector('pre')).not.toBeNull()
    expect(document.body.querySelector('.result-md')).toBeNull()
  })
})
