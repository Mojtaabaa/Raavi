<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import Button from 'primevue/button'
import { useFeatureStore } from '@/stores/features'
import type { CalendarEvent } from '@/core/api/calendar'
import { formatDate } from '@/core/i18n/locales'
import { useLocaleStore } from '@/stores/locale'
import { meetingMinutesCreateRoute } from './meetingKnowledge'

const props = defineProps<{ event: CalendarEvent; canEdit: boolean }>()

const { t } = useI18n()
const router = useRouter()
const features = useFeatureStore()
const locale = useLocaleStore()

const show = computed(() => props.event.type === 'Meeting' && features.on('Wiki'))
const hasLink = computed(() => !!props.event.linkedPageId?.trim())

function startMinutes() {
  const key = props.event.spaceKey
  if (!key) return
  void router.push(meetingMinutesCreateRoute(key, props.event))
}

function openMinutes() {
  const key = props.event.spaceKey
  const id = props.event.linkedPageId
  if (!key || !id) return
  void router.push({ name: 'page-edit', params: { key, id } })
}
</script>

<template>
  <fieldset v-if="show" class="meeting-knowledge" data-testid="meeting-knowledge">
    <legend>{{ t('calendar.meetingKnowledge.title') }}</legend>
    <p class="muted hint">{{ t('calendar.meetingKnowledge.hint') }}</p>
    <div class="actions">
      <Button
        v-if="hasLink"
        type="button"
        size="small"
        icon="pi pi-file-edit"
        :label="t('calendar.meetingKnowledge.open')"
        data-testid="meeting-knowledge-open"
        @click="openMinutes"
      />
      <Button
        v-else-if="canEdit && event.spaceKey"
        type="button"
        size="small"
        icon="pi pi-file-plus"
        :label="t('calendar.meetingKnowledge.create')"
        data-testid="meeting-knowledge-create"
        @click="startMinutes"
      />
      <p v-else-if="!event.spaceKey" class="muted small">{{ t('calendar.meetingKnowledge.needSpace') }}</p>
    </div>
    <p v-if="!hasLink && canEdit && event.spaceKey" class="muted small">
      {{ t('calendar.meetingKnowledge.prefill', { date: formatDate(event.startDate, locale.locale, { dateStyle: 'medium' }) }) }}
    </p>
  </fieldset>
</template>

<style scoped>
.meeting-knowledge { margin-block-start: var(--raavi-space-2); }
.hint { margin-block: var(--raavi-space-1); font-size: 0.9rem; }
.actions { display: flex; flex-wrap: wrap; gap: var(--raavi-space-2); }
.small { font-size: 0.85rem; margin: var(--raavi-space-1) 0 0; }
</style>