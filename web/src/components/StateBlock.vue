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
  gap: 6px;
  padding: 32px 16px;
  text-align: center;
  color: var(--al-muted);
}

.state--loading {
  display: block;
  text-align: left;
  padding: 12px 0;
}

.state__icon {
  display: grid;
  place-items: center;
  width: 36px;
  height: 36px;
  border-radius: 10px;
  background: var(--al-tint);
  color: var(--al-primary);
  font-size: 18px;
  font-weight: 600;
}

.state--error .state__icon {
  background: #fef3f2;
  color: var(--al-danger);
}

.state__title {
  font-weight: 600;
  color: var(--al-text);
}

.state__message {
  max-width: 44ch;
  font-size: 14px;
}

.state__trace {
  font-family: ui-monospace, SFMono-Regular, Menlo, monospace;
}
</style>
