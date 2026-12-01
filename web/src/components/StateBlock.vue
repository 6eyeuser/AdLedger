<script setup lang="ts">
withDefaults(
  defineProps<{
    variant: 'loading' | 'empty' | 'error' | 'not-found' | 'permission'
    title?: string
    message?: string
    traceId?: string | null
    retryLabel?: string
  }>(),
  { title: '', message: '', traceId: null, retryLabel: 'Retry' },
)

defineEmits<{ retry: [] }>()
</script>

<template>
  <div v-if="variant === 'loading'" class="state state--loading" role="status" aria-live="polite">
    <el-skeleton :rows="4" animated />
    <span class="al-visually-hidden">Loading</span>
  </div>

  <div v-else class="state" :class="`state--${variant}`" role="status">
    <div class="state__icon" aria-hidden="true">
      {{ variant === 'empty' ? '◌' : variant === 'permission' ? '⛔' : variant === 'not-found' ? '⌕' : '!' }}
    </div>
    <p class="state__title">
      {{ title || (variant === 'empty' ? 'Nothing to show' : variant === 'permission' ? 'Not permitted' : 'Could not load') }}
    </p>
    <p class="state__message">
      {{ message || (variant === 'empty' ? 'There is no data for this range yet.' : 'Try again in a moment.') }}
    </p>
    <p v-if="traceId" class="state__trace al-caption">Reference: {{ traceId }}</p>
    <el-button v-if="variant === 'error'" size="small" @click="$emit('retry')">{{ retryLabel }}</el-button>
    <slot name="action" />
  </div>
</template>

<style scoped>
.state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 7px;
  padding: 34px 16px;
  text-align: center;
  color: var(--al-muted-dim);
  border-radius: var(--al-radius-card);
  border: 1px dashed var(--al-border-solid);
  background: rgba(17, 22, 29, 0.5);
}

.state--loading {
  display: block;
  text-align: left;
  padding: 16px 4px;
  border: none;
  background: transparent;
}

.state__icon {
  display: grid;
  place-items: center;
  width: 34px;
  height: 34px;
  border-radius: 9px;
  background: var(--al-accent-soft);
  color: var(--al-accent);
  font-size: 16px;
  font-weight: 600;
}

.state--error .state__icon {
  background: var(--al-danger-soft);
  color: var(--al-danger);
}

.state--permission .state__icon,
.state--not-found .state__icon {
  background: rgba(157, 168, 183, 0.1);
  color: var(--al-muted);
}

.state__title {
  font-weight: 600;
  color: var(--al-text);
  font-size: 13.5px;
}

.state__message {
  max-width: 46ch;
  font-size: 12.5px;
  line-height: 18px;
}

.state__trace {
  font-family: var(--al-mono);
}
</style>
