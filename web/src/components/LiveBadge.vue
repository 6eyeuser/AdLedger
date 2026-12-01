<script setup lang="ts">
import { computed } from 'vue'
import { useLiveStore } from '../stores/live'
import { formatDateTime } from '../lib/format'

const live = useLiveStore()

const label = computed(() => {
  if (live.status === 'paused') return 'Paused'
  if (live.status === 'reconnecting') return 'Reconnecting'
  return 'Live'
})

const updated = computed(() => (live.lastUpdated ? formatDateTime(live.lastUpdated.toISOString()) : 'waiting'))

function toggle(): void {
  live.toggle()
}
</script>

<template>
  <div class="live" role="group" aria-label="Live updates">
    <span class="live__status">
      <span class="live__dot" :class="`live__dot--${live.status}`" aria-hidden="true" />
      {{ label }}
    </span>
    <span class="live__time" :title="`Updated ${updated}`">Updated {{ updated }}</span>
    <button
      type="button"
      class="live__toggle"
      :aria-pressed="live.status === 'paused'"
      :title="live.status === 'paused' ? 'Resume live updates' : 'Pause live updates'"
      @click="toggle"
    >
      {{ live.status === 'paused' ? 'Resume' : 'Pause' }}
    </button>
  </div>
</template>

<style scoped>
.live {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  height: 26px;
  padding: 0 3px 0 9px;
  border: 1px solid var(--al-border-solid);
  border-radius: 999px;
  background: var(--al-surface-raised);
}

.live__status {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  font-size: 11px;
  font-weight: 600;
  letter-spacing: 0.02em;
  color: var(--al-text);
}

.live__dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: var(--al-success);
  box-shadow: 0 0 0 0 rgba(52, 211, 153, 0.5);
  animation: live-pulse 2.4s ease-out infinite;
}

.live__dot--paused {
  background: var(--al-muted-dim);
  box-shadow: none;
  animation: none;
}

.live__dot--reconnecting {
  background: var(--al-warning);
  animation: live-pulse-warn 1.4s ease-out infinite;
}

@keyframes live-pulse {
  0% {
    box-shadow: 0 0 0 0 rgba(52, 211, 153, 0.45);
  }
  70% {
    box-shadow: 0 0 0 5px rgba(52, 211, 153, 0);
  }
  100% {
    box-shadow: 0 0 0 0 rgba(52, 211, 153, 0);
  }
}

@keyframes live-pulse-warn {
  0% {
    box-shadow: 0 0 0 0 rgba(251, 191, 36, 0.45);
  }
  70% {
    box-shadow: 0 0 0 5px rgba(251, 191, 36, 0);
  }
  100% {
    box-shadow: 0 0 0 0 rgba(251, 191, 36, 0);
  }
}

.live__time {
  font-size: 10.5px;
  color: var(--al-muted-dim);
  white-space: nowrap;
}

.live__toggle {
  border: 1px solid transparent;
  background: rgba(255, 255, 255, 0.04);
  color: var(--al-muted);
  font-size: 10.5px;
  font-weight: 600;
  height: 20px;
  padding: 0 8px;
  border-radius: 999px;
  cursor: pointer;
  transition: background-color var(--al-motion), color var(--al-motion);
}

.live__toggle:hover {
  background: var(--al-accent-soft);
  color: var(--al-accent);
}

@media (max-width: 1280px) {
  .live__time {
    display: none;
  }
}

@media (prefers-reduced-motion: reduce) {
  .live__dot {
    animation: none;
  }
}
</style>
