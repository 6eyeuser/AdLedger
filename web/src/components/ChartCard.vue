<script setup lang="ts">
defineProps<{ title: string; subtitle?: string }>()
</script>

<template>
  <section class="chart-card al-card" :aria-label="title">
    <header class="chart-card__header">
      <div class="chart-card__titles">
        <h2 class="chart-card__title">{{ title }}</h2>
        <p v-if="subtitle" class="chart-card__subtitle">{{ subtitle }}</p>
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
  padding: 14px 16px 10px;
  display: flex;
  flex-direction: column;
  gap: 8px;
  min-width: 0;
  transition: border-color var(--al-motion);
}

.chart-card:hover {
  border-color: rgba(194, 224, 255, 0.14);
}

.chart-card__header {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
}

.chart-card__titles {
  min-width: 0;
}

.chart-card__title {
  font-size: 13px;
  line-height: 18px;
  font-weight: 600;
  letter-spacing: -0.01em;
  color: var(--al-text);
}

.chart-card__subtitle {
  margin-top: 2px;
  font-size: 11px;
  line-height: 15px;
  color: var(--al-muted-dim);
}

.chart-card__actions {
  display: flex;
  align-items: center;
  gap: 8px;
}
</style>
