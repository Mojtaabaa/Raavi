<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import { useConfirm } from 'primevue/useconfirm'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Checkbox from 'primevue/checkbox'
import Tree from 'primevue/tree'
import type { TreeNode as PrimeTreeNode } from 'primevue/treenode'
import type { TreeNodeDropEvent } from 'primevue/tree'
import Select from 'primevue/select'
import Message from 'primevue/message'
import { PrincipalPicker } from '@/modules/wiki'
import { TECHNICAL_HELP_PATH } from '@/app/helpUrls'
import { errorMessage } from '@/core/api/errors'
import { taskCategoriesApi, type TaskCategory, type TaskCategoryTreeNode, type TaskPriority } from '@/core/api/tasks'
import { CATEGORY_IMPORT_SAMPLE, parseCategoryTreeImport } from '@/modules/administration/parseCategoryTreeImport'

const { t, te } = useI18n()
const toast = useToast()
const confirm = useConfirm()

const loading = ref(false)
const showImport = ref(false)
const importText = ref(CATEGORY_IMPORT_SAMPLE)
const importBusy = ref(false)
const tree = ref<TaskCategoryTreeNode[]>([])
const showEdit = ref(false)
const editing = ref<TaskCategory | 'new' | null>(null)
const parentForNew = ref<string | null>(null)
const form = ref({
  name: '',
  code: '',
  description: '',
  isActive: true,
  allowTaskCreation: true,
  defaultAssigneeUserId: null as string | null,
  defaultAssigneeName: '',
  setDefaultAssignee: false,
  defaultPriority: 'Normal' as TaskPriority,
  setDefaultPriority: false,
})

const priorityOptions = computed(() =>
  (['Lowest', 'Low', 'Normal', 'High', 'Highest'] as TaskPriority[]).map((value) => ({
    value,
    label: t(`tasks.priority${value}`),
  })),
)

function toPrime(nodes: TaskCategoryTreeNode[]): PrimeTreeNode[] {
  return [...nodes]
    .sort((a, b) => a.sortOrder - b.sortOrder || a.name.localeCompare(b.name))
    .map((n) => ({
      key: n.id,
      label: n.isActive ? n.name : `${n.name} (${t('tasks.categories.inactive')})`,
      icon: 'pi pi-folder',
      children: n.children.length ? toPrime(n.children) : undefined,
      data: n,
    }))
}

const primeNodes = computed(() => toPrime(tree.value))

async function load() {
  loading.value = true
  try {
    tree.value = await taskCategoriesApi.tree(true)
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    loading.value = false
  }
}

function openNew(parentId: string | null) {
  parentForNew.value = parentId
  editing.value = 'new'
  form.value = {
    name: '',
    code: '',
    description: '',
    isActive: true,
    allowTaskCreation: true,
    defaultAssigneeUserId: null,
    defaultAssigneeName: '',
    setDefaultAssignee: false,
    defaultPriority: 'Normal',
    setDefaultPriority: false,
  }
  showEdit.value = true
}

async function openEdit(node: TaskCategoryTreeNode) {
  try {
    const cat = await taskCategoriesApi.one(node.id)
    editing.value = cat
    form.value = {
      name: cat.name,
      code: cat.code ?? '',
      description: cat.description ?? '',
      isActive: cat.isActive,
      allowTaskCreation: cat.allowTaskCreation,
      defaultAssigneeUserId: cat.defaultAssigneeUserId,
      defaultAssigneeName: '',
      setDefaultAssignee: false,
      defaultPriority: (cat.defaultPriority as TaskPriority) || 'Normal',
      setDefaultPriority: false,
    }
    showEdit.value = true
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  }
}

function pickAssignee(s: { subjectType: string; subjectId: string | null; name: string }) {
  if (s.subjectType !== 'User' || !s.subjectId) return
  form.value.defaultAssigneeUserId = s.subjectId
  form.value.defaultAssigneeName = s.name
  form.value.setDefaultAssignee = true
}

async function save() {
  if (!form.value.name.trim()) return
  try {
    if (editing.value === 'new') {
      await taskCategoriesApi.create({
        name: form.value.name.trim(),
        code: form.value.code.trim() || null,
        description: form.value.description.trim() || null,
        parentCategoryId: parentForNew.value,
      })
    } else if (editing.value) {
      await taskCategoriesApi.update(editing.value, {
        name: form.value.name.trim(),
        code: form.value.code.trim() || null,
        description: form.value.description.trim() || null,
        isActive: form.value.isActive,
        allowTaskCreation: form.value.allowTaskCreation,
        setDefaultAssignee: form.value.setDefaultAssignee,
        defaultAssigneeUserId: form.value.setDefaultAssignee ? form.value.defaultAssigneeUserId : null,
        setDefaultPriority: form.value.setDefaultPriority,
        defaultPriority: form.value.setDefaultPriority ? form.value.defaultPriority : null,
      })
    }
    showEdit.value = false
    toast.add({ severity: 'success', summary: t('common.saved'), life: 2500 })
    await load()
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  }
}

function archiveNode(node: TaskCategoryTreeNode) {
  confirm.require({
    header: t('common.confirmTitle'),
    message: t('tasks.categories.confirmArchive', { name: node.name }),
    acceptLabel: t('common.yes'),
    rejectLabel: t('common.no'),
    accept: async () => {
      try {
        const cat = await taskCategoriesApi.one(node.id)
        await taskCategoriesApi.archive(cat)
        toast.add({ severity: 'success', summary: t('tasks.categories.archived'), life: 2500 })
        await load()
      } catch (e) {
        toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
      }
    },
  })
}

function resolveMoveTarget(event: TreeNodeDropEvent): { parentCategoryId: string | null; insertIndex: number } | null {
  const drop = event.dropNode
  if (!drop) return null
  if (event.dropPosition === 0) {
    return { parentCategoryId: String(drop.key), insertIndex: event.index }
  }

  const parent = drop.parent
  const parentCategoryId = parent ? String(parent.key) : null
  return { parentCategoryId, insertIndex: event.index }
}

async function onNodeDrop(event: TreeNodeDropEvent) {
  const node = event.dragNode?.data as TaskCategoryTreeNode | undefined
  const target = resolveMoveTarget(event)
  if (!node || !target) return

  loading.value = true
  try {
    const cat = await taskCategoriesApi.one(node.id)
    await taskCategoriesApi.move(cat, target.parentCategoryId, target.insertIndex)
    await load()
    toast.add({ severity: 'success', summary: t('tasks.categories.moved'), life: 3000 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
    await load()
  } finally {
    loading.value = false
  }
}

async function runImport() {
  importBusy.value = true
  try {
    const lines = parseCategoryTreeImport(importText.value)
    const parentAtLevel: (string | null)[] = []
    for (const { name, level } of lines) {
      const parentCategoryId = level === 0 ? null : (parentAtLevel[level - 1] ?? null)
      const created = await taskCategoriesApi.create({
        name,
        code: null,
        description: null,
        parentCategoryId,
      })
      parentAtLevel[level] = created.id
      parentAtLevel.length = level + 1
    }

    showImport.value = false
    toast.add({ severity: 'success', summary: t('tasks.categories.importDone', { count: lines.length }), life: 3500 })
    await load()
  } catch (e) {
    const key = e instanceof Error && (e.message === 'category_import_first_root' || e.message === 'category_import_skip_level') ? e.message : null
    toast.add({
      severity: 'error',
      summary: key ? t(`tasks.categories.${key}`) : errorMessage(e, t, te),
      life: 6000,
    })
  } finally {
    importBusy.value = false
  }
}

onMounted(() => void load())
</script>

<template>
  <div class="admin-page" data-testid="task-categories-admin">
    <header class="head">
      <h1>{{ t('tasks.categories.adminTitle') }}</h1>
      <p class="muted">{{ t('tasks.categories.adminLead') }} {{ t('tasks.categories.dragHint') }}</p>
      <Message severity="info" :closable="false" class="deploy-hint">
        {{ t('tasks.categories.adminDeployHint') }}
        <a class="deploy-link" :href="`${TECHNICAL_HELP_PATH}#tm2`" target="_blank" rel="noopener">{{ t('tasks.categories.adminDeployLink') }}</a>
      </Message>
      <div class="head-actions">
        <Button icon="pi pi-plus" :label="t('tasks.categories.addRoot')" data-testid="category-add-root" @click="openNew(null)" />
        <Button icon="pi pi-file-import" outlined :label="t('tasks.categories.import')" data-testid="category-import-open" @click="showImport = true" />
      </div>
    </header>

    <p v-if="loading" class="muted" role="status" aria-busy="true">{{ t('common.loading') }}</p>
  <Tree
    v-else
    :value="primeNodes"
    class="cat-tree"
    :draggable-nodes="true"
    :droppable-nodes="true"
    @node-drop="onNodeDrop"
  >
    <template #default="{ node }">
        <div class="cat-row">
          <span dir="auto">{{ node.label }}</span>
          <span class="cat-actions">
            <Button
              text
              size="small"
              icon="pi pi-plus"
              :aria-label="t('tasks.categories.addChild')"
              @click.stop="openNew(String(node.key))"
            />
            <Button text size="small" icon="pi pi-pencil" :aria-label="t('common.edit')" @click.stop="openEdit(node.data)" />
            <Button
              text
              size="small"
              severity="danger"
              icon="pi pi-trash"
              :disabled="node.data.subtreeHasTasks"
              v-tooltip.top="node.data.subtreeHasTasks ? t('tasks.categories.cannotArchiveInUse') : undefined"
              :aria-label="t('tasks.categories.archive')"
              @click.stop="archiveNode(node.data)"
            />
          </span>
        </div>
      </template>
    </Tree>

    <Dialog v-model:visible="showEdit" modal :header="editing === 'new' ? t('tasks.categories.add') : t('tasks.categories.edit')" :style="{ inlineSize: 'min(28rem, 95vw)' }">
      <form class="form" @submit.prevent="save">
        <label for="cat-name">{{ t('tasks.categories.name') }}</label>
        <InputText id="cat-name" v-model="form.name" maxlength="200" required data-testid="category-name" />
        <label for="cat-code">{{ t('tasks.categories.code') }}</label>
        <InputText id="cat-code" v-model="form.code" maxlength="64" />
        <label for="cat-desc">{{ t('tasks.categories.description') }}</label>
        <Textarea id="cat-desc" v-model="form.description" rows="2" auto-resize maxlength="2000" />
        <label class="row-check">
          <Checkbox v-model="form.isActive" binary input-id="cat-active" />
          <span>{{ t('tasks.categories.active') }}</span>
        </label>
        <label class="row-check">
          <Checkbox v-model="form.allowTaskCreation" binary input-id="cat-allow-create" />
          <span>{{ t('tasks.categories.allowCreate') }}</span>
        </label>
        <label>{{ t('tasks.categories.defaultAssignee') }}</label>
        <p v-if="form.defaultAssigneeUserId" class="muted" dir="auto">
          {{ form.defaultAssigneeName || form.defaultAssigneeUserId }}
          <Button text size="small" type="button" :label="t('tasks.unassign')" @click="form.defaultAssigneeUserId = null; form.setDefaultAssignee = true" />
        </p>
        <PrincipalPicker input-id="cat-assignee" users-only @pick="pickAssignee" />
        <label for="cat-priority">{{ t('tasks.categories.defaultPriority') }}</label>
        <Select id="cat-priority" v-model="form.defaultPriority" :options="priorityOptions" option-label="label" option-value="value" @update:model-value="form.setDefaultPriority = true" />
        <div class="dialog-actions">
          <Button type="submit" :label="t('common.save')" data-testid="category-save" />
          <Button type="button" text :label="t('common.cancel')" @click="showEdit = false" />
        </div>
      </form>
    </Dialog>

    <Dialog v-model:visible="showImport" modal :header="t('tasks.categories.importTitle')" :style="{ inlineSize: 'min(32rem, 95vw)' }">
      <p class="muted">{{ t('tasks.categories.importLead') }}</p>
      <Textarea v-model="importText" rows="12" class="import-area" data-testid="category-import-text" auto-resize />
      <p class="muted small">{{ t('tasks.categories.importHint') }}</p>
      <div class="dialog-actions">
        <Button :label="t('tasks.categories.importRun')" icon="pi pi-check" :loading="importBusy" data-testid="category-import-run" @click="runImport" />
        <Button text :label="t('common.cancel')" @click="showImport = false" />
      </div>
    </Dialog>
  </div>
</template>

<style scoped>
.head {
  display: flex;
  flex-direction: column;
  gap: 0.5rem;
  margin-block-end: 1rem;
}
.cat-tree {
  max-inline-size: 40rem;
}
.cat-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.5rem;
  inline-size: 100%;
}
.cat-actions {
  display: flex;
  flex-shrink: 0;
  gap: 0.25rem;
}
.form {
  display: flex;
  flex-direction: column;
  gap: 0.5rem;
}
.row-check {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}
.dialog-actions {
  display: flex;
  gap: 0.5rem;
  margin-block-start: 0.75rem;
}
.deploy-hint { margin-block: var(--raavi-space-2) 0; }
.deploy-link { color: var(--raavi-link); margin-inline-start: var(--raavi-space-1); }
.head-actions { display: flex; flex-wrap: wrap; gap: 0.5rem; }
.import-area { font-family: var(--raavi-font-mono, monospace); white-space: pre; }
.small { font-size: 0.875rem; }
</style>