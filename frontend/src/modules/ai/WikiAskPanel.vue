<script setup lang="ts">
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import { aiApi, type AskAnswer } from '@/core/api/ai'
import { errorMessage } from '@/core/api/errors'

/**
 * Phase 11b: global wiki RAG in page context.
 * "Ask Wiki" panel: answers a question across all pages the user can access.
 */
defineProps<{ spaceKey?: string }>()
const { t, te } = useI18n()
const router = useRouter()

const open = ref(false)
const question = ref('')
const busy = ref(false)
const error = ref('')
const answer = ref<AskAnswer | null>(null)

async function ask() {
  const q = question.value.trim()
  if (!q) return
  busy.value = true
  error.value = ''
  answer.value = null
  try {
    answer.value = await aiApi.askWiki(q)
  } catch (e) {
    error.value = errorMessage(e, t, te)
  } finally {
    busy.value = false
  }
}

function openSource(src: AskAnswer['sources'][number]) {
  if (src.taskId) {
    void router.push({ name: 'tasks', query: { task: src.taskId } })
    return
  }

  void router.push({ name: 'page', params: { key: src.spaceKey, id: src.contentId } })
}
</script>

<template>
  <div class="wiki-ask" data-testid="wiki-ask-panel">
    <Button
      text
      :icon="open ? 'pi pi-times' : 'pi pi-search'"
      :label="open ? t('ai.wikiAsk.close') : t('ai.wikiAsk.open')"
      size="small"
      data-testid="wiki-ask-toggle"
      @click="open = !open"
    />
    <div v-if="open" class="panel">
      <div class="input-row">
        <InputText
          v-model="question"
          :placeholder="t('ai.wikiAsk.placeholder')"
          class="q-input"
          data-testid="wiki-ask-input"
          @keydown.enter="ask"
        />
        <Button
          icon="pi pi-send"
          :loading="busy"
          :disabled="!question.trim() || busy"
          data-testid="wiki-ask-send"
          @click="ask"
        />
      </div>
      <Message v-if="error" severity="error" :closable="false">{{ error }}</Message>
      <div v-if="answer" class="answer" data-testid="wiki-ask-answer">
        <p class="answer-text" dir="auto">{{ answer.text }}</p>
        <ul v-if="answer.sources?.length" class="sources">
          <li
            v-for="src in answer.sources"
            :key="src.taskId ?? src.contentId"
            class="source"
            :class="{ cited: src.cited }"
          >
            <button class="src-link" @click="openSource(src)">[{{ src.number }}] {{ src.title }}</button>
          </li>
        </ul>
        <p class="meta muted">{{ t('ai.wikiAsk.model', { model: answer.model }) }}</p>
      </div>
    </div>
  </div>
</template>

<style scoped>
.wiki-ask { margin-block-start: var(--raavi-space-3); }
.panel { margin-block-start: var(--raavi-space-2); display: grid; gap: var(--raavi-space-2); border: 1px solid var(--raavi-border); border-radius: var(--raavi-radius-sm); padding: var(--raavi-space-3); }
.input-row { display: flex; gap: var(--raavi-space-2); }
.q-input { flex: 1; }
.answer-text { margin: 0; white-space: pre-wrap; }
.sources { list-style: none; margin: var(--raavi-space-2) 0 0; padding: 0; display: grid; gap: var(--raavi-space-1); }
.src-link { background: none; border: none; padding: 0; cursor: pointer; color: var(--raavi-primary); font-size: 0.85rem; text-align: start; }
.src-link:hover { text-decoration: underline; }
.cited .src-link { font-weight: 600; }
.meta { font-size: 0.8rem; color: var(--raavi-text-muted); margin: 0; }
</style>
