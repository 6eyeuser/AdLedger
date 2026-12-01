<script setup lang="ts">
defineProps<{ title: string; subtitle?: string }>()
</script>

<template>
  <div class="page-header">
    <div class="page-header__text">
      <h1 class="page-header__title">{{ title }}</h1>
      <p v-if="subtitle" class="page-header__subtitle">{{ subtitle }}</p>
    </div>
    <div v-if="$slots.actions" class="page-header__actions">
      <slot name="actions" />
    </div>
  </div>
</template>

<style scoped>
.page-header {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 16px;
  flex-wrap: wrap;
  padding: 2px 2px 0;
}

.page-header__title {
  font-size: 22px;
  line-height: 28px;
  font-weight: 650;
  letter-spacing: -0.025em;
  color: var(--al-text);
}

.page-header__subtitle {
  margin-top: 3px;
  font-size: 12.5px;
  line-height: 18px;
  color: var(--al-muted-dim);
}

.page-header__actions {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
}

@media (max-width: 767px) {
  .page-header {
    flex-direction: column;
  }
}
</style>
