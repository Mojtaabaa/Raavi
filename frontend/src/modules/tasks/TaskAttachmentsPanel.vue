<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import { tasksApi, type Task, type TaskAttachment } from '@/core/api/tasks'
import { errorMessage } from '@/core/api/errors'
import AttachmentInlinePreview from '@/core/components/AttachmentInlinePreview.vue'
import { attachmentPreviewKind, type AttachmentPreviewKind } from '@/core/media/attachmentPreview'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'

const props = defineProps<{ taskId: string; canEdit?: boolean }>()
const emit = defineEmits<{ refreshed: [Task]; loaded: [count: number] }>()

const { t, te } = useI18n()
const toast = useToast()
const locale = useLocaleStore()

const attachments = ref<TaskAttachment[]>([])
const loading = ref(true)
const uploading = ref(false)
const selectedId = ref<string | null>(null)
const fileInput = ref<HTMLInputElement | null>(null)

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })

const selected = computed(() => attachments.value.find((a) => a.id === selectedId.value) ?? null)

const selectedKind = computed(() =>
  selected.value ? attachmentPreviewKind(selected.value.mediaType, selected.value.fileName) : null,
)

function hasPreview(a: TaskAttachment) {
  return attachmentPreviewKind(a.mediaType, a.fileName) != null
}

function iconForKind(kind: AttachmentPreviewKind): string {
  if (kind === 'image' || kind === 'svg') return 'pi pi-image'
  if (kind === 'pdf') return 'pi pi-file-pdf'
  if (kind === 'office') return 'pi pi-file'
  if (kind === 'audio') return 'pi pi-volume-up'
  if (kind === 'video') return 'pi pi-video'
  if (kind === 'text') return 'pi pi-file-edit'
  return 'pi pi-paperclip'
}

function formatSize(n: number): string {
  if (n < 1024) return `${n} B`
  if (n < 1024 * 1024) return `${(n / 1024).toFixed(1)} KB`
  return `${(n / (1024 * 1024)).toFixed(1)} MB`
}

function pickDefaultSelection() {
  if (!attachments.value.length) {
    selectedId.value = null
    return
  }
  if (selectedId.value && attachments.value.some((a) => a.id === selectedId.value)) return
  const firstPreview = attachments.value.find((a) => hasPreview(a))
  selectedId.value = firstPreview ? firstPreview.id : null
}

async function load() {
  loading.value = true
  try {
    attachments.value = await tasksApi.attachments(props.taskId)
    emit('loaded', attachments.value.length)
    pickDefaultSelection()
  } catch (e) {
    fail(e)
  } finally {
    loading.value = false
  }
}

async function notifyParent() {
  try {
    emit('refreshed', await tasksApi.one(props.taskId))
  } catch {
    /* list already updated; parent may refresh on next open */
  }
}

onMounted(load)
watch(() => props.taskId, load)

async function onFiles(ev: Event) {
  const input = ev.target as HTMLInputElement
  const files = [...(input.files ?? [])]
  input.value = ''
  if (!files.length) return
  uploading.value = true
  try {
    for (const file of files) {
      await tasksApi.uploadAttachment(props.taskId, file)
    }
    await load()
    await notifyParent()
  } catch (e) {
    fail(e)
  } finally {
    uploading.value = false
  }
}

async function removeAttachment(id: string) {
  try {
    await tasksApi.deleteAttachment(id)
    await load()
    await notifyParent()
  } catch (e) {
    fail(e)
  }
}

function openDownload(id: string) {
  window.open(tasksApi.attachmentUrl(id), '_blank', 'noopener,noreferrer')
}
</script>

<template>
  <section class="attach-panel" data-testid="task-attachments-panel">
    <p v-if="loading" class="muted">{{ t('common.loading') }}</p>
    <template v-else>
      <p v-if="!attachments.length" class="muted">{{ t('tasks.noAttachments') }}</p>
      <template v-else>
        <div class="layout" :class="{ 'has-preview': selected && selectedKind }">
          <ul class="list" data-testid="task-attachments">
            <li v-for="a in attachments" :key="a.id">
              <div v-if="!hasPreview(a)" class="row-static" :data-testid="`task-attach-row-${a.id}`">
                <i class="pi pi-file" aria-hidden="true" />
                <span class="name" dir="auto">{{ a.fileName }}</span>
                <span class="meta muted">{{ formatSize(a.size) }}</span>
                <Button
                  type="button"
                  size="small"
                  text
                  icon="pi pi-download"
                  :aria-label="t('tasks.downloadAttachment')"
                  data-testid="task-attachment-download-row"
                  @click="openDownload(a.id)"
                />
              </div>
              <button
                v-else
                type="button"
                class="row-btn"
                :class="{ active: a.id === selectedId }"
                :data-testid="`task-attach-row-${a.id}`"
                @click="selectedId = a.id"
              >
                <i :class="iconForKind(attachmentPreviewKind(a.mediaType, a.fileName))" aria-hidden="true" />
                <span class="name" dir="auto">{{ a.fileName }}</span>
                <span class="meta muted">{{ formatSize(a.size) }}</span>
              </button>
            </li>
          </ul>

          <div v-if="selected" class="detail" data-testid="task-attachment-detail">
            <header class="detail-hdr">
              <h3 class="detail-title" dir="auto">{{ selected.fileName }}</h3>
              <p class="detail-meta muted">
                {{ formatSize(selected.size) }}
                ·
                {{ selected.mediaType }}
                <template v-if="selected.createdByName || selected.createdAt">
                  ·
                  <span v-if="selected.createdByName">{{ selected.createdByName }}</span>
                  <time v-if="selected.createdAt" :datetime="selected.createdAt">
                    {{ formatDate(selected.createdAt, locale.locale, { dateStyle: 'medium', timeStyle: 'short' }) }}
                  </time>
                </template>
              </p>
            </header>

            <AttachmentInlinePreview
              v-if="selectedKind"
              class="preview-large"
              :preview-url="tasksApi.attachmentPreviewUrl(selected.id)"
              :office-preview-url="tasksApi.attachmentOfficePreviewUrl(selected.id)"
              :file-name="selected.fileName"
              :media-type="selected.mediaType"
            />
            <p v-else class="muted no-preview">{{ t('tasks.attachmentsNoPreview') }}</p>

            <div class="actions">
              <Button
                type="button"
                size="small"
                icon="pi pi-download"
                :label="t('tasks.downloadAttachment')"
                :aria-label="t('tasks.downloadAttachment')"
                data-testid="task-attachment-download"
                @click="openDownload(selected.id)"
              />
              <Button
                v-if="canEdit"
                type="button"
                size="small"
                text
                severity="danger"
                icon="pi pi-trash"
                :label="t('common.delete')"
                data-testid="task-attachment-delete"
                @click="removeAttachment(selected.id)"
              />
            </div>
          </div>
        </div>
      </template>

      <div v-if="canEdit" class="upload">
        <input ref="fileInput" type="file" multiple class="sr" data-testid="task-attach-input" @change="onFiles" />
        <Button type="button" size="small" icon="pi pi-upload" :label="t('tasks.upload')" :loading="uploading" @click="fileInput?.click()" />
        <span class="muted small">{{ t('tasks.uploadMultipleHint') }}</span>
      </div>
    </template>
  </section>
</template>

<style scoped>
.attach-panel {
  display: grid;
  gap: var(--raavi-space-3);
}
.layout {
  display: grid;
  gap: var(--raavi-space-3);
}
@media (min-width: 36rem) {
  .layout.has-preview {
    grid-template-columns: minmax(10rem, 12rem) 1fr;
    align-items: start;
  }
}
.list {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: 0.35rem;
  max-block-size: min(42vh, 22rem);
  overflow: auto;
}
.row-btn {
  display: grid;
  grid-template-columns: auto 1fr auto;
  gap: 0.5rem;
  align-items: center;
  inline-size: 100%;
  padding: 0.45rem 0.55rem;
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  background: var(--raavi-surface-2);
  cursor: pointer;
  text-align: start;
  font: inherit;
  color: inherit;
}
.row-btn:hover,
.row-btn.active {
  border-color: var(--p-primary-color);
  background: var(--raavi-hover);
}
.row-static {
  display: grid;
  grid-template-columns: auto 1fr auto auto;
  gap: 0.5rem;
  align-items: center;
  padding: 0.45rem 0.55rem;
  border: 1px solid var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  background: var(--raavi-surface-2);
}
.name {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-size: 0.9rem;
}
.meta {
  font-size: 0.75rem;
}
.detail {
  display: grid;
  gap: var(--raavi-space-2);
  min-inline-size: 0;
}
.detail-hdr {
  display: grid;
  gap: 0.2rem;
}
.detail-title {
  margin: 0;
  font-size: 0.95rem;
  overflow-wrap: anywhere;
}
.detail-meta {
  margin: 0;
  font-size: 0.82rem;
}
.no-preview {
  margin: 0;
  padding: var(--raavi-space-3);
  border: 1px dashed var(--raavi-border);
  border-radius: var(--raavi-radius-sm);
  text-align: center;
}
.preview-large :deep(.attach-preview-img) {
  max-block-size: min(38vh, 24rem);
}
.preview-large :deep(.attach-preview-frame) {
  min-block-size: 14rem;
  max-block-size: min(42vh, 26rem);
}
.preview-large :deep(.attach-preview-video) {
  max-block-size: min(42vh, 26rem);
}
.preview-large :deep(.attach-preview-text) {
  max-block-size: min(38vh, 22rem);
}
.actions {
  display: flex;
  flex-wrap: wrap;
  gap: var(--raavi-space-2);
}
.upload {
  display: flex;
  flex-wrap: wrap;
  gap: var(--raavi-space-2);
  align-items: center;
  border-block-start: 1px solid var(--raavi-border);
  padding-block-start: var(--raavi-space-2);
}
.muted {
  color: var(--raavi-text-muted);
  margin: 0;
}
.small {
  font-size: 0.85rem;
}
.sr {
  position: absolute;
  inline-size: 1px;
  block-size: 1px;
  overflow: hidden;
  clip: rect(0 0 0 0);
}
</style>