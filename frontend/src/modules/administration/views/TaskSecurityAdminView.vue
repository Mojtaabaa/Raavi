<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import MultiSelect from 'primevue/multiselect'
import Select from 'primevue/select'
import PrincipalPicker from '@/modules/wiki/components/PrincipalPicker.vue'
import TaskCategoryPicker from '@/modules/tasks/TaskCategoryPicker.vue'
import { errorMessage } from '@/core/api/errors'
import {
  taskSecurityApi,
  type TaskCustomRole,
  type TaskRoleAssignment,
  type TaskSecurityCatalog,
} from '@/core/api/tasks'

const { t, te } = useI18n()
const toast = useToast()

const loading = ref(false)
const catalog = ref<TaskSecurityCatalog | null>(null)
const roles = ref<TaskCustomRole[]>([])
const assignments = ref<TaskRoleAssignment[]>([])

const showRoleDialog = ref(false)
const editingRole = ref<TaskCustomRole | null>(null)
const roleForm = ref({ name: '', description: '', permissions: [] as string[] })

const showAssignDialog = ref(false)
const assignForm = ref({
  userId: null as string | null,
  userLabel: '',
  roleKind: 'Builtin' as 'Builtin' | 'Custom',
  builtinRoleKey: 'category_manager',
  customRoleId: null as string | null,
  scope: 'CategorySubtree' as 'Tenant' | 'CategorySubtree',
  categoryId: null as string | null,
})

const permissionOptions = computed(() =>
  (catalog.value?.permissions ?? []).map((p) => ({ value: p.key, label: p.key })),
)
const builtinOptions = computed(() =>
  (catalog.value?.builtinRoles ?? []).map((r) => ({ value: r.key, label: r.name })),
)
const customRoleOptions = computed(() => roles.value.map((r) => ({ value: r.id, label: r.name })))

async function load() {
  loading.value = true
  try {
    ;[catalog.value, roles.value, assignments.value] = await Promise.all([
      taskSecurityApi.catalog(),
      taskSecurityApi.listRoles(),
      taskSecurityApi.listAssignments(),
    ])
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  } finally {
    loading.value = false
  }
}

function openNewRole() {
  editingRole.value = null
  roleForm.value = { name: '', description: '', permissions: [] }
  showRoleDialog.value = true
}

function openEditRole(role: TaskCustomRole) {
  editingRole.value = role
  roleForm.value = { name: role.name, description: role.description ?? '', permissions: [...role.permissions] }
  showRoleDialog.value = true
}

async function saveRole() {
  try {
    if (editingRole.value) {
      await taskSecurityApi.updateRole(editingRole.value, {
        name: roleForm.value.name,
        description: roleForm.value.description || null,
        permissions: roleForm.value.permissions,
      })
    } else {
      await taskSecurityApi.createRole({
        name: roleForm.value.name,
        description: roleForm.value.description || null,
        permissions: roleForm.value.permissions,
      })
    }
    showRoleDialog.value = false
    await load()
    toast.add({ severity: 'success', summary: t('tasks.security.saved'), life: 3000 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  }
}

async function removeRole(role: TaskCustomRole) {
  try {
    await taskSecurityApi.deleteRole(role.id)
    await load()
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  }
}

function openAssign() {
  assignForm.value = {
    userId: null,
    userLabel: '',
    roleKind: 'Builtin',
    builtinRoleKey: 'category_manager',
    customRoleId: null,
    scope: 'CategorySubtree',
    categoryId: null,
  }
  showAssignDialog.value = true
}

async function saveAssignment() {
  if (!assignForm.value.userId) return
  try {
    await taskSecurityApi.assign({
      userId: assignForm.value.userId,
      roleKind: assignForm.value.roleKind,
      builtinRoleKey: assignForm.value.roleKind === 'Builtin' ? assignForm.value.builtinRoleKey : null,
      customRoleId: assignForm.value.roleKind === 'Custom' ? assignForm.value.customRoleId : null,
      scope: assignForm.value.scope,
      categoryId: assignForm.value.scope === 'CategorySubtree' ? assignForm.value.categoryId : null,
    })
    showAssignDialog.value = false
    await load()
    toast.add({ severity: 'success', summary: t('tasks.security.assigned'), life: 3000 })
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  }
}

async function removeAssignment(row: TaskRoleAssignment) {
  try {
    await taskSecurityApi.unassign(row.id)
    await load()
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 5000 })
  }
}

onMounted(load)
</script>

<template>
  <div class="admin-page" data-testid="task-security-admin">
    <header class="admin-page__header">
      <div>
        <h1>{{ t('tasks.security.title') }}</h1>
        <p class="admin-page__subtitle">{{ t('tasks.security.subtitle') }}</p>
      </div>
    </header>

    <section class="admin-section">
      <div class="admin-section__toolbar">
        <h2>{{ t('tasks.security.customRoles') }}</h2>
        <Button :label="t('tasks.security.newRole')" icon="pi pi-plus" @click="openNewRole" />
      </div>
      <DataTable :value="roles" :loading="loading" size="small">
        <Column field="name" :header="t('tasks.security.roleName')" />
        <Column :header="t('tasks.security.permissions')">
          <template #body="{ data }">
            <span class="muted">{{ data.permissions.join(', ') }}</span>
          </template>
        </Column>
        <Column :header="t('tasks.security.actions')">
          <template #body="{ data }">
            <Button icon="pi pi-pencil" text rounded @click="openEditRole(data)" />
            <Button icon="pi pi-trash" text rounded severity="danger" @click="removeRole(data)" />
          </template>
        </Column>
      </DataTable>
    </section>

    <section class="admin-section">
      <div class="admin-section__toolbar">
        <h2>{{ t('tasks.security.assignments') }}</h2>
        <Button :label="t('tasks.security.newAssignment')" icon="pi pi-user-plus" @click="openAssign" />
      </div>
      <DataTable :value="assignments" :loading="loading" size="small">
        <Column field="userId" :header="t('tasks.security.user')" />
        <Column :header="t('tasks.security.role')">
          <template #body="{ data }">
            {{ data.roleKind === 'Builtin' ? data.builtinRoleKey : data.customRoleId }}
          </template>
        </Column>
        <Column field="scope" :header="t('tasks.security.scope')" />
        <Column field="categoryId" :header="t('tasks.security.category')" />
        <Column :header="t('tasks.security.actions')">
          <template #body="{ data }">
            <Button icon="pi pi-trash" text rounded severity="danger" @click="removeAssignment(data)" />
          </template>
        </Column>
      </DataTable>
    </section>

    <Dialog v-model:visible="showRoleDialog" modal :header="t('tasks.security.roleDialog')" class="dialog-narrow">
      <label>{{ t('tasks.security.roleName') }}</label>
      <InputText v-model="roleForm.name" class="w-full" />
      <label>{{ t('tasks.security.description') }}</label>
      <InputText v-model="roleForm.description" class="w-full" />
      <label>{{ t('tasks.security.permissions') }}</label>
      <MultiSelect v-model="roleForm.permissions" :options="permissionOptions" option-label="label" option-value="value" class="w-full" display="chip" />
      <template #footer>
        <Button :label="t('common.save')" @click="saveRole" />
      </template>
    </Dialog>

    <Dialog v-model:visible="showAssignDialog" modal :header="t('tasks.security.assignDialog')" class="dialog-narrow">
      <PrincipalPicker
        input-id="task-security-user"
        users-only
        @pick="(s) => { assignForm.userId = s.subjectId; assignForm.userLabel = s.name }"
      />
      <p v-if="assignForm.userLabel" class="muted">{{ assignForm.userLabel }}</p>
      <label>{{ t('tasks.security.roleKind') }}</label>
      <Select v-model="assignForm.roleKind" :options="['Builtin', 'Custom']" class="w-full" />
      <template v-if="assignForm.roleKind === 'Builtin'">
        <label>{{ t('tasks.security.builtinRole') }}</label>
        <Select v-model="assignForm.builtinRoleKey" :options="builtinOptions" option-label="label" option-value="value" class="w-full" />
      </template>
      <template v-else>
        <label>{{ t('tasks.security.customRole') }}</label>
        <Select v-model="assignForm.customRoleId" :options="customRoleOptions" option-label="label" option-value="value" class="w-full" />
      </template>
      <label>{{ t('tasks.security.scope') }}</label>
      <Select v-model="assignForm.scope" :options="['Tenant', 'CategorySubtree']" class="w-full" />
      <template v-if="assignForm.scope === 'CategorySubtree'">
        <label>{{ t('tasks.security.category') }}</label>
        <TaskCategoryPicker :model-value="assignForm.categoryId" @update:model-value="assignForm.categoryId = $event" />
      </template>
      <template #footer>
        <Button :label="t('common.save')" @click="saveAssignment" />
      </template>
    </Dialog>
  </div>
</template>