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
  min-height: 0;
  overflow: hidden;
  background: linear-gradient(155deg, rgba(22, 29, 41, 0.72) 0%, rgba(13, 17, 24, 0.64) 100%);
  -webkit-backdrop-filter: blur(10px) saturate(135%);
  backdrop-filter: blur(10px) saturate(135%);
  border: 1px solid rgba(194, 224, 255, 0.10);
  box-shadow:
    inset 0 1px 0 rgba(255, 255, 255, 0.08),
    0 8px 24px rgba(0, 0, 0, 0.35);
  border-radius: var(--al-radius-card);
  transition: border-color var(--al-motion), transform var(--al-motion), box-shadow var(--al-motion);
}

.chart-card::before {
  content: '';
  position: absolute;
  inset: 0;
  pointer-events: none;
  border-radius: inherit;
  background: radial-gradient(
    320px circle at var(--mx, 50%) var(--my, 50%),
    rgba(51, 153, 255, 0.11),
    rgba(255, 255, 255, 0.03) 45%,
    transparent 75%
  );
  opacity: 0;
  transition: opacity 180ms ease;
}

.chart-card:hover::before {
  opacity: 1;
}

.chart-card:hover {
  border-color: rgba(51, 153, 255, 0.38);
  transform: translateY(-1px);
  box-shadow:
    inset 0 1px 0 rgba(255, 255, 255, 0.10),
    0 12px 32px rgba(0, 0, 0, 0.4);
}

.chart-card > * {
  position: relative;
  z-index: 1;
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
