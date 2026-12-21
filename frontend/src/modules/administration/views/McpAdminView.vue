<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Tag from 'primevue/tag'
import { RouterLink } from 'vue-router'
import { agentOperationsApi, type AgentOperationAnalytics, type McpGatewayStatus } from '@/core/api/agent-operations'
import { aiApi, type IndexStatus } from '@/core/api/ai'
import { errorMessage } from '@/core/api/errors'

const { t, te } = useI18n()
const toast = useToast()

const loading = ref(false)
const days = ref(30)
const analytics = ref<AgentOperationAnalytics | null>(null)
const index = ref<IndexStatus | null>(null)
const gateway = ref<McpGatewayStatus | null>(null)

const statusRows = computed(() => {
  const a = analytics.value
  if (!a) return []
  return Object.entries(a.byStatus).map(([status, count]) => ({ status, count }))
})

const channelRows = computed(() => {
  const a = analytics.value
  if (!a) return []
  return Object.entries(a.byChannel).map(([channel, count]) => ({ channel, count }))
})

function statusLabel(status: string) {
  const key = `mcpAdmin.statuses.${status}`
  return te(key) ? t(key) : status
}

async function load() {
  loading.value = true
  try {
    const [summary, ix, gw] = await Promise.all([
      agentOperationsApi.adminSummary(days.value),
      aiApi.indexStatus().catch(() => null),
      agentOperationsApi.mcpGatewayStatus().catch(() => null),
    ])
    analytics.value = summary
    index.value = ix
    gateway.value = gw
  } catch (e) {
    toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })
  } finally {
    loading.value = false
  }
}

onMounted(load)
</script>

<template>
  <div class="stack" data-testid="mcp-admin-view">
    <h1>{{ t('mcpAdmin.title') }}</h1>
    <p class="muted">{{ t('mcpAdmin.intro') }}</p>

    <section class="card stack">
      <h2>{{ t('mcpAdmin.analyticsTitle', { days }) }}</h2>
      <p class="muted small">{{ t('mcpAdmin.analyticsIntro') }}</p>
      <p v-if="analytics" class="total">
        <Tag severity="info" :value="t('mcpAdmin.totalOps', { count: analytics.totalOperations })" />
      </p>

      <div class="grid-2">
        <div>
          <h3>{{ t('mcpAdmin.byStatus') }}</h3>
          <DataTable :value="statusRows" size="small" :loading="loading">
            <Column field="status" :header="t('mcpAdmin.status')">
              <template #body="{ data }">{{ statusLabel(data.status) }}</template>
            </Column>
            <Column field="count" :header="t('mcpAdmin.count')" />
          </DataTable>
        </div>
        <div>
          <h3>{{ t('mcpAdmin.byChannel') }}</h3>
          <DataTable :value="channelRows" size="small" :loading="loading">
            <Column field="channel" :header="t('mcpAdmin.channel')" />
            <Column field="count" :header="t('mcpAdmin.count')" />
          </DataTable>
        </div>
      </div>

      <h3>{{ t('mcpAdmin.byOperationType') }}</h3>
      <DataTable :value="analytics?.byOperationType ?? []" size="small" :loading="loading">
        <Column field="operationType" :header="t('mcpAdmin.operationType')" />
        <Column field="count" :header="t('mcpAdmin.count')" />
      </DataTable>
    </section>

    <section v-if="index" class="card stack">
      <h2>{{ t('mcpAdmin.indexTitle') }}</h2>
      <p class="muted small">
        {{ t('mcpAdmin.indexStats', { pages: index.pagesToIndex, chunks: index.chunks }) }}
        <template v-if="(index.tasksToIndex ?? 0) > 0 || (index.taskChunks ?? 0) > 0">
          · {{ t('ai.index.tasksPending', { n: index.tasksToIndex ?? 0 }) }}
        </template>
      </p>
      <RouterLink :to="{ name: 'admin-ai' }" data-testid="mcp-admin-ai-link">{{ t('mcpAdmin.openAiSettings') }}</RouterLink>
    </section>

    <section v-if="gateway" class="card stack" data-testid="mcp-gateway-status">
      <h2>{{ t('mcpAdmin.gatewayTitle') }}</h2>
      <p class="muted small">{{ t('mcpAdmin.gatewayIntro') }}</p>
      <p v-if="!gateway.configured" class="warn">{{ t('mcpAdmin.gatewayNotConfigured') }}</p>
      <ul v-else class="gateway-list">
        <li>
          <Tag :severity="gateway.reachable ? 'success' : 'danger'" :value="gateway.reachable ? t('mcpAdmin.gatewayUp') : t('mcpAdmin.gatewayDown')" />
        </li>
        <li v-if="gateway.httpStatus != null" dir="ltr">{{ t('mcpAdmin.gatewayHttp', { code: gateway.httpStatus }) }}</li>
        <li v-if="gateway.product" dir="ltr">{{ gateway.product }}{{ gateway.version ? ` ${gateway.version}` : '' }}</li>
        <li v-if="gateway.detail && !gateway.reachable" class="muted small">{{ gateway.detail }}</li>
      </ul>
    </section>

    <section class="card stack">
      <h2>{{ t('mcpAdmin.deploymentTitle') }}</h2>
      <p class="muted small">{{ t('mcpAdmin.deploymentIntro') }}</p>
      <ul class="deploy-list">
        <li><code>RAAVI_MCP_PROFILE</code> — {{ t('mcpAdmin.profileHint') }}</li>
        <li><code>KnowledgeReader</code> / <code>GovernanceAgent</code> / <code>AdminAgent</code> …</li>
        <li>{{ t('mcpAdmin.patHint') }}</li>
      </ul>
    </section>
  </div>
</template>

<style scoped>
.stack {
  display: flex;
  flex-direction: column;
  gap: 1rem;
}
.grid-2 {
  display: grid;
  gap: 1rem;
  grid-template-columns: repeat(auto-fit, minmax(16rem, 1fr));
}
.card {
  padding: 1rem;
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--p-border-radius-md);
}
.deploy-list {
  margin: 0;
  padding-inline-start: 1.25rem;
}
.total {
  margin: 0;
}
.gateway-list {
  margin: 0;
  padding-inline-start: 1.25rem;
}
.warn {
  color: var(--p-orange-500);
}
</style>