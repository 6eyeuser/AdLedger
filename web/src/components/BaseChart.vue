<script setup lang="ts">
import { computed } from 'vue'
import VChart from 'vue-echarts'
import '../lib/echarts'
import type { EChartsOption } from 'echarts'
import StateBlock from './StateBlock.vue'

const props = withDefaults(
  defineProps<{
    option: EChartsOption
    summary: string
    height?: number
    loading?: boolean
    empty?: boolean
    error?: string | null
    emptyMessage?: string
  }>(),
  { height: 320, loading: false, empty: false, error: null, emptyMessage: '' },
)

defineEmits<{ retry: [] }>()

const showChart = computed(() => !props.loading && !props.empty && !props.error)
</script>

<template>
  <div class="base-chart">
    <p class="al-visually-hidden">{{ summary }}</p>
    <div :style="{ height: `${height}px` }" class="base-chart__canvas">
      <StateBlock v-if="loading" variant="loading" />
      <StateBlock v-else-if="error" variant="error" :message="error" @retry="$emit('retry')" />
      <StateBlock v-else-if="empty" variant="empty" :message="emptyMessage" />
      <VChart v-else-if="showChart" :option="option" autoresize class="base-chart__chart" />
    </div>
    <p class="base-chart__summary">{{ summary }}</p>
  </div>
</template>

<style scoped>
.base-chart {
  display: flex;
  flex-direction: column;
  gap: 4px;
  min-width: 0;
}

.base-chart__canvas {
  position: relative;
  min-width: 0;
}

.base-chart__chart {
  width: 100%;
  height: 100%;
}

.base-chart__summary {
  margin-top: 2px;
  font-size: 10.5px;
  line-height: 15px;
  color: var(--al-muted-dim);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
</style>
