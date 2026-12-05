<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Tag from 'primevue/tag'
import { collectionsApi, type CollectionDetail, type CollectionShare, type CollectionSummary } from '@/core/api/collections'
import { contentRoute } from '@/core/api/wiki'
import PrincipalPicker from '@/modules/wiki/components/PrincipalPicker.vue'

const { t } = useI18n()

const list = ref<CollectionSummary[]>([])
const detailOpen = ref(false)
const detail = ref<CollectionDetail | null>(null)
const shares = ref<CollectionShare[]>([])
const loading = ref(true)
const createOpen = ref(false)
const createName = ref('')
const busy = ref(false)

async function refreshList() {
  list.value = await collectionsApi.list()
}

async function openCollection(id: string) {
  detail.value = await collectionsApi.get(id)
  shares.value = detail.value.canEdit ? await collectionsApi.listShares(id) : []
  detailOpen.value = true
}

function closeDetail() {
  detailOpen.value = false
  detail.value = null
  shares.value = []
}

async function createCollection() {
  const name = createName.value.trim()
  if (!name || busy.value) return
  busy.value = true
  try {
    await collectionsApi.create(name)
    createName.value = ''
    createOpen.value = false
    await refreshList()
  } finally {
    busy.value = false
  }
}

async function dropCollection(col: CollectionSummary) {
  if (col.sharedWithMe || busy.value) return
  busy.value = true
  try {
    await collectionsApi.remove(col.id)
    if (detail.value?.id === col.id) closeDetail()
    await refreshList()
  } finally {
    busy.value = false
  }
}

async function dropItem(itemId: string) {
  if (!detail.value?.canEdit || busy.value) return
  busy.value = true
  try {
    await collectionsApi.removeItem(detail.value.id, itemId)
    detail.value = await collectionsApi.get(detail.value.id)
    await refreshList()
  } finally {
    busy.value = false
  }
}

function addShare(subject: { subjectType: string; subjectId: string | null; name: string }) {
  if (!detail.value?.canEdit || !subject.subjectId) return
  const subjectType = subject.subjectType === 'Group' ? 'group' : subject.subjectType === 'User' ? 'user' : null
  if (!subjectType) return
  if (shares.value.some((s) => s.subjectType === subjectType && s.subjectId === subject.subjectId)) return
  shares.value = [...shares.value, { subjectType, subjectId: subject.subjectId, displayName: subject.name }]
}

function removeShare(subjectType: CollectionShare['subjectType'], subjectId: string) {
  shares.value = shares.value.filter((s) => !(s.subjectType === subjectType && s.subjectId === subjectId))
}

async function saveShares() {
  if (!detail.value?.canEdit || busy.value) return
  busy.value = true
  try {
    shares.value = await collectionsApi.setShares(
      detail.value.id,
      shares.value.filter((s) => s.subjectType === 'user').map((s) => s.subjectId),
      shares.value.filter((s) => s.subjectType === 'group').map((s) => s.subjectId),
    )
  } finally {
    busy.value = false
  }
}

watch(detailOpen, (open) => {
  if (!open) shares.value = []
})

onMounted(async () => {
  try {
    await refreshList()
  } finally {
    loading.value = false
  }
})
</script>

<template>
  <section class="page" data-testid="collections-view">
    <header class="head">
      <h1>{{ t('collections.title') }}</h1>
      <p class="muted">{{ t('collections.intro') }}</p>
      <Button :label="t('collections.create')" icon="pi pi-plus" size="small" @click="createOpen = true" />
    </header>

    <p v-if="!loading && !list.length" class="muted">{{ t('collections.empty') }}</p>
    <ul v-else class="list">
      <li v-for="c in list" :key="c.id" class="row">
        <button type="button" class="name" @click="openCollection(c.id)">{{ c.name }}</button>
        <Tag v-if="c.sharedWithMe" severity="secondary" :value="t('collections.sharedBadge')" />
        <small v-if="c.sharedWithMe && c.ownerDisplayName" class="muted">{{ t('collections.sharedBy', { name: c.ownerDisplayName }) }}</small>
        <small class="muted">{{ t('collections.itemCount', { n: c.itemCount }) }}</small>
        <Button
          v-if="!c.sharedWithMe"
          text
          rounded
          size="small"
          icon="pi pi-trash"
          severity="danger"
          :aria-label="t('collections.delete')"
          @click="dropCollection(c)"
        />
      </li>
    </ul>

    <Dialog v-model:visible="createOpen" modal :header="t('collections.create')" :style="{ inlineSize: 'min(24rem, 95vw)' }">
      <InputText v-model="createName" class="w-full" :placeholder="t('collections.namePlaceholder')" @keyup.enter="createCollection" />
      <template #footer>
        <Button :label="t('common.cancel')" text @click="createOpen = false" />
        <Button :label="t('common.save')" :loading="busy" @click="createCollection" />
      </template>
    </Dialog>

    <Dialog v-model:visible="detailOpen" modal :header="detail?.name ?? ''" :style="{ inlineSize: 'min(32rem, 95vw)' }" @hide="closeDetail">
      <template v-if="detail">
        <p v-if="!detail.canEdit && detail.ownerDisplayName" class="muted owner">{{ t('collections.sharedBy', { name: detail.ownerDisplayName }) }}</p>
        <p v-if="!detail.canEdit" class="muted">{{ t('collections.sharedReadOnly') }}</p>

        <section v-if="detail.canEdit" class="share" data-testid="collection-shares">
          <h2 class="share-title">{{ t('collections.shareTitle') }}</h2>
          <p class="muted share-intro">{{ t('collections.shareIntro') }}</p>
          <ul v-if="shares.length" class="share-list">
            <li v-for="s in shares" :key="`${s.subjectType}-${s.subjectId}`">
              <i :class="s.subjectType === 'group' ? 'pi pi-users' : 'pi pi-user'" class="share-icon" aria-hidden="true" />
              <span>{{ s.displayName }}</span>
              <Button
                text
                rounded
                size="small"
                icon="pi pi-times"
                :aria-label="t('collections.removeShare')"
                @click="removeShare(s.subjectType, s.subjectId)"
              />
            </li>
          </ul>
          <PrincipalPicker input-id="collection-share-pick" @pick="addShare" />
          <Button size="small" :label="t('collections.saveShares')" :loading="busy" data-testid="save-shares" @click="saveShares" />
        </section>

        <p v-if="!detail.items.length" class="muted">{{ t('collections.noItems') }}</p>
        <ul v-else class="items">
          <li v-for="item in detail.items" :key="item.id" class="item-row">
            <RouterLink
              v-if="item.kind === 'page'"
              :to="contentRoute({ id: item.targetId, spaceKey: item.spaceKey })"
              class="link"
              dir="auto"
            >
              {{ item.title }}
            </RouterLink>
            <RouterLink v-else :to="{ name: 'whiteboard', params: { id: item.targetId } }" class="link" dir="auto">{{ item.title }}</RouterLink>
            <small class="muted">{{ item.spaceKey }}</small>
            <Button
              v-if="detail.canEdit"
              text
              rounded
              size="small"
              icon="pi pi-times"
              :aria-label="t('collections.removeItem')"
              @click="dropItem(item.id)"
            />
          </li>
        </ul>
      </template>
    </Dialog>
  </section>
</template>

<style scoped>
.head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.75rem;
  margin-block-end: 1rem;
}
.head h1 {
  margin: 0;
  flex: 1 1 100%;
}
.list,
.items,
.share-list {
  list-style: none;
  margin: 0;
  padding: 0;
}
.row,
.item-row,
.share-list li {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem;
  padding-block: 0.5rem;
  border-block-end: 1px solid var(--p-content-border-color);
}
.share {
  display: grid;
  gap: 0.5rem;
  margin-block-end: 1rem;
  padding-block-end: 1rem;
  border-block-end: 1px solid var(--p-content-border-color);
}
.share-title {
  margin: 0;
  font-size: 1rem;
}
.share-intro {
  margin: 0;
  font-size: 0.9rem;
}
.share-icon {
  color: var(--raavi-text-muted);
}
.owner {
  margin-block-start: 0;
}
.name {
  font-weight: 600;
  background: none;
  border: none;
  cursor: pointer;
  padding: 0;
  color: inherit;
}
.name:hover {
  text-decoration: underline;
}
.link {
  font-weight: 600;
  text-decoration: none;
}
.link:hover {
  text-decoration: underline;
}
.w-full {
  inline-size: 100%;
}
</style>