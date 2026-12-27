<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import { calendarApi, type PersonalCalendarConnection } from '@/core/api/calendar'
import { errorMessage } from '@/core/api/errors'

const { t, te } = useI18n()
const toast = useToast()

const providers = ref<{ outlookEnabled: boolean; googleEnabled: boolean } | null>(null)
const connections = ref<PersonalCalendarConnection[]>([])
const loading = ref(false)
const connecting = ref<string | null>(null)
const disconnecting = ref<string | null>(null)

const fail = (e: unknown) => toast.add({ severity: 'error', summary: errorMessage(e, t, te), life: 6000 })

function connected(provider: string) {
  return connections.value.some((c) => c.provider === provider)
}

function connection(provider: string) {
  return connections.value.find((c) => c.provider === provider) ?? null
}

async function load() {
  loading.value = true
  try {
    const [p, c] = await Promise.all([calendarApi.connectionProviders(), calendarApi.connections()])
    providers.value = p
    connections.value = c
  } catch (e) {
    fail(e)
  } finally {
    loading.value = false
  }
}

async function connectOutlook() {
  connecting.value = 'outlook'
  try {
    const { url } = await calendarApi.outlookAuthorizeUrl()
    window.location.href = url
  } catch (e) {
    fail(e)
    connecting.value = null
  }
}

async function connectGoogle() {
  connecting.value = 'google'
  try {
    const { url } = await calendarApi.googleAuthorizeUrl()
    window.location.href = url
  } catch (e) {
    fail(e)
    connecting.value = null
  }
}

async function disconnect(provider: string) {
  disconnecting.value = provider
  try {
    await calendarApi.disconnect(provider)
    connections.value = connections.value.filter((c) => c.provider !== provider)
    toast.add({ severity: 'success', summary: t('calendar.connections.disconnected'), life: 3000 })
  } catch (e) {
    fail(e)
  } finally {
    disconnecting.value = null
  }
}

function formatDate(iso: string) {
  return new Date(iso).toLocaleDateString(undefined, { year: 'numeric', month: 'short', day: 'numeric' })
}

onMounted(load)
</script>

<template>
  <div class="personal-calendar-settings">
    <div v-if="loading" class="p-3 text-color-secondary">{{ $t('common.loading') }}</div>

    <template v-else-if="providers">
      <div v-if="!providers.outlookEnabled && !providers.googleEnabled" class="p-3 text-color-secondary">
        {{ $t('calendar.connections.notConfigured') }}
      </div>

      <div v-else class="flex flex-column gap-3">
        <!-- Outlook -->
        <div v-if="providers.outlookEnabled" class="connection-row surface-card border-round p-3 flex align-items-center gap-3">
          <div class="connection-icon outlook-icon">
            <i class="pi pi-envelope" />
          </div>
          <div class="flex-1">
            <div class="font-semibold">{{ $t('calendar.connections.outlook') }}</div>
            <div v-if="connected('outlook')" class="text-sm text-color-secondary">
              {{ connection('outlook')!.calendarEmail }} &mdash;
              {{ $t('calendar.connections.connectedOn', { date: formatDate(connection('outlook')!.connectedAt) }) }}
            </div>
            <div v-else class="text-sm text-color-secondary">{{ $t('calendar.connections.notConnected') }}</div>
          </div>
          <Button
            v-if="!connected('outlook')"
            :label="$t('calendar.connections.connect')"
            size="small"
            :loading="connecting === 'outlook'"
            @click="connectOutlook"
          />
          <Button
            v-else
            :label="$t('calendar.connections.disconnect')"
            severity="danger"
            size="small"
            outlined
            :loading="disconnecting === 'outlook'"
            @click="disconnect('outlook')"
          />
        </div>

        <!-- Google -->
        <div v-if="providers.googleEnabled" class="connection-row surface-card border-round p-3 flex align-items-center gap-3">
          <div class="connection-icon google-icon">
            <i class="pi pi-google" />
          </div>
          <div class="flex-1">
            <div class="font-semibold">{{ $t('calendar.connections.google') }}</div>
            <div v-if="connected('google')" class="text-sm text-color-secondary">
              {{ connection('google')!.calendarEmail }} &mdash;
              {{ $t('calendar.connections.connectedOn', { date: formatDate(connection('google')!.connectedAt) }) }}
            </div>
            <div v-else class="text-sm text-color-secondary">{{ $t('calendar.connections.notConnected') }}</div>
            <p class="text-sm text-color-secondary m-0 mt-2">{{ $t('calendar.connections.googleScopeHint') }}</p>
          </div>
          <Button
            v-if="!connected('google')"
            :label="$t('calendar.connections.connect')"
            size="small"
            :loading="connecting === 'google'"
            @click="connectGoogle"
          />
          <Button
            v-else
            :label="$t('calendar.connections.disconnect')"
            severity="danger"
            size="small"
            outlined
            :loading="disconnecting === 'google'"
            @click="disconnect('google')"
          />
        </div>
      </div>
    </template>
  </div>
</template>

<style scoped>
.connection-icon {
  width: 2.5rem;
  height: 2.5rem;
  border-radius: 50%;
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 1.1rem;
  flex-shrink: 0;
}
.outlook-icon {
  background: #0078d4;
  color: #fff;
}
.google-icon {
  background: #ea4335;
  color: #fff;
}
</style>
