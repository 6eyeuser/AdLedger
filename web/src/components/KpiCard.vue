<script setup lang="ts">
import { computed } from 'vue'
import { changeAriaLabel, changeText, goodnessFor, type Change, type MetricKey } from '../lib/metrics'
import { sparklinePoints } from '../lib/sparkline'

const props = withDefaults(
  defineProps<{
    caption: string
    value: string
    metric: MetricKey
    change?: Change | null
    sparkline?: number[]
    hint?: string
  }>(),
  { change: null, sparkline: () => [], hint: '' },
)

const tone = computed(() => {
  if (!props.change) return 'neutral'
  const goodness = goodnessFor(props.metric, props.change.direction)
  return goodness
})

const points = computed(() => sparklinePoints(props.sparkline))

const changeLabel = computed(() => (props.change ? changeText(props.change) : 'No comparison'))
const aria = computed(() => (props.change ? changeAriaLabel(props.metric, props.change) : `${props.metric} has no comparison period`))
</script>

<template>
  <div class="kpi al-card">
    <div class="kpi__top">
      <p class="kpi__caption al-caption">{{ caption }}</p>
      <span class="kpi__icon" aria-hidden="true">
        <el-icon><slot name="icon" /></el-icon>
      </span>
    </div>
    <p class="kpi__value">{{ value }}</p>
    <div class="kpi__bottom">
      <span
        class="kpi__change"
        :class="[`kpi__change--${tone}`]"
        :aria-label="aria"
      >
        {{ changeLabel }}
      </span>
      <svg v-if="points" class="kpi__spark" viewBox="0 0 96 28" width="96" height="28" aria-hidden="true">
        <polyline :points="points" fill="none" stroke="var(--al-primary)" stroke-width="1.75" stroke-linecap="round" />
      </svg>
    </div>
    <p v-if="hint" class="al-caption kpi__hint">{{ hint }}</p>
  </div>
</template>

<style scoped>
.kpi {
  padding: 16px 20px;
  display: flex;
  flex-direction: column;
  gap: 8px;
  transition: box-shadow var(--al-motion);
}

.kpi:hover {
  box-shadow: var(--al-shadow-hover);
}

.kpi__top {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 8px;
}

.kpi__caption {
  font-weight: 500;
  letter-spacing: 0.01em;
}

.kpi__icon {
  display: grid;
  place-items: center;
  width: 32px;
  height: 32px;
  border-radius: 8px;
  background: var(--al-accent-soft);
  color: var(--al-accent-strong);
  font-size: 16px;
}

.kpi__value {
  font-size: 28px;
  line-height: 36px;
  font-weight: 600;
  font-variant-numeric: tabular-nums;
  letter-spacing: -0.02em;
}

.kpi__bottom {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  min-height: 28px;
}

.kpi__change {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 2px 8px;
  border-radius: 999px;
  font-size: 12px;
  line-height: 16px;
  font-weight: 500;
  white-space: nowrap;
}

.kpi__change--good {
  background: #ecfdf3;
  color: var(--al-success);
}

.kpi__change--bad {
  background: #fef3f2;
  color: var(--al-danger);
}

.kpi__change--neutral {
  background: #f2f4f7;
  color: var(--al-muted);
}

.kpi__spark {
  flex: 0 0 auto;
}

.kpi__hint {
  margin-top: -2px;
}

@media (max-width: 1023px) {
  .kpi__spark {
    display: none;
  }
}
</style>
