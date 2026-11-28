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
    <span class="al-caption live__time">Updated {{ updated }}</span>
    <el-button
      size="small"
      text
      :aria-pressed="live.status === 'paused'"
      :title="live.status === 'paused' ? 'Resume live updates' : 'Pause live updates'"
      @click="toggle"
    >
      {{ live.status === 'paused' ? 'Resume' : 'Pause' }}
    </el-button>
  </div>
</template>

<style scoped>
.live {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  padding: 2px 4px 2px 10px;
  border: 1px solid var(--al-border);
  border-radius: 999px;
  background: var(--al-surface);
}

.live__status {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  font-size: 12px;
  font-weight: 600;
  color: var(--al-text);
}

.live__dot {
  width: 7px;
  height: 7px;
  border-radius: 50%;
  background: var(--al-success);
}

.live__dot--paused {
  background: var(--al-muted);
}

.live__dot--reconnecting {
  background: var(--al-warning);
}

.live__time {
  white-space: nowrap;
}

@media (max-width: 1100px) {
  .live__time {
    display: none;
  }
}
</style>
