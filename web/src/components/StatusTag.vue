<script setup lang="ts">
import { computed } from 'vue'

const props = defineProps<{ status: string }>()

const tone = computed(() => {
  switch (props.status) {
    case 'succeeded':
      return 'good'
    case 'running':
      return 'active'
    case 'queued':
      return 'muted'
    case 'failed':
      return 'bad'
    default:
      return 'muted'
  }
})

const label = computed(() => {
  switch (props.status) {
    case 'succeeded':
      return 'Succeeded'
    case 'running':
      return 'Running'
    case 'queued':
      return 'Queued'
    case 'failed':
      return 'Failed'
    default:
      return props.status
  }
})
</script>

<template>
  <span class="status" :class="`status--${tone}`">
    <span class="status__dot" aria-hidden="true" />
    {{ label }}
  </span>
</template>

<style scoped>
.status {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  height: 21px;
  padding: 0 8px;
  border-radius: 999px;
  font-size: 10.5px;
  font-weight: 600;
  letter-spacing: 0.02em;
  white-space: nowrap;
  border: 1px solid transparent;
}

.status__dot {
  width: 5px;
  height: 5px;
  border-radius: 50%;
  background: currentColor;
}

.status--good {
  color: var(--al-success);
  background: var(--al-success-soft);
  border-color: var(--al-success-line);
}

.status--active {
  color: var(--al-accent);
  background: var(--al-accent-soft);
  border-color: rgba(51, 153, 255, 0.3);
}

.status--bad {
  color: var(--al-danger);
  background: var(--al-danger-soft);
  border-color: rgba(248, 113, 113, 0.3);
}

.status--muted {
  color: var(--al-muted);
  background: rgba(157, 168, 183, 0.1);
  border-color: rgba(157, 168, 183, 0.2);
}
</style>
