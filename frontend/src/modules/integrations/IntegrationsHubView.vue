<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'

const { t } = useI18n()
</script>

<template>
  <section class="page">
    <h1>{{ t('integrationsHub.title') }}</h1>
    <p class="muted">{{ t('integrationsHub.intro') }}</p>
    <ul class="hub-links">
      <li><RouterLink :to="{ name: 'admin-connectors' }">{{ t('nav.connectors') }}</RouterLink></li>
      <li><RouterLink :to="{ name: 'admin-messaging' }">{{ t('nav.messaging') }}</RouterLink></li>
      <li><RouterLink :to="{ name: 'admin-webhooks' }">{{ t('nav.webhooks') }}</RouterLink></li>
      <li><RouterLink :to="{ name: 'profile' }">{{ t('integrationsHub.calendarProfile') }}</RouterLink></li>
    </ul>
    <p class="muted">{{ t('integrationsHub.calendarNote') }}</p>
  </section>
</template>

<style scoped>
.hub-links {
  list-style: none;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 0.5rem;
}
</style>