<script setup lang="ts">
defineProps<{ title: string; subtitle?: string }>()
</script>

<template>
  <section class="chart-card al-card" :aria-label="title">
    <header class="chart-card__header">
      <div>
        <h2 class="al-section-title">{{ title }}</h2>
        <p v-if="subtitle" class="al-caption">{{ subtitle }}</p>
      </div>
      <div v-if="$slots.actions" class="chart-card__actions">
        <slot name="actions" />
      </div>
    </header>
    <slot />
  </section>
</template>

<style scoped>
.chart-card {
  padding: 16px 20px 12px;
  display: flex;
  flex-direction: column;
  gap: 8px;
  min-width: 0;
}

.chart-card__header {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
}

.chart-card__actions {
  display: flex;
  align-items: center;
  gap: 8px;
}
</style>
