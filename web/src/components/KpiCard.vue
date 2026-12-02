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
    accent?: string
  }>(),
  { change: null, sparkline: () => [], hint: '', accent: '#4F7DF3' },
)

const tone = computed(() => {
  if (!props.change) return 'neutral'
  return goodnessFor(props.metric, props.change.direction)
})

const points = computed(() => sparklinePoints(props.sparkline, 120, 34, 2))
const areaPoints = computed(() => {
  if (!points.value) return ''
  return `2,34 ${points.value} 118,34`
})
const gradientId = computed(() => `kpi-spark-${props.caption.toLowerCase().replace(/[^a-z0-9]+/g, '-')}`)

const changeLabel = computed(() => (props.change ? changeText(props.change) : 'No comparison'))
const aria = computed(() =>
  props.change ? changeAriaLabel(props.metric, props.change) : `${props.metric} has no comparison period`,
)
</script>

<template>
  <div class="kpi al-card">
    <div class="kpi__top">
      <p class="kpi__caption">{{ caption }}</p>
      <span class="kpi__icon" aria-hidden="true">
        <el-icon><slot name="icon" /></el-icon>
      </span>
    </div>

    <p class="kpi__value">{{ value }}</p>

    <div class="kpi__bottom">
      <span class="kpi__change" :class="`kpi__change--${tone}`" :aria-label="aria">
        {{ changeLabel }}
      </span>
      <svg v-if="points" class="kpi__spark" viewBox="0 0 120 34" width="120" height="34" aria-hidden="true">
        <defs>
          <linearGradient :id="gradientId" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" :stop-color="accent" stop-opacity="0.35" />
            <stop offset="100%" :stop-color="accent" stop-opacity="0" />
          </linearGradient>
        </defs>
        <polygon :points="areaPoints" :fill="`url(#${gradientId})`" />
        <polyline
          :points="points"
          fill="none"
          :stroke="accent"
          stroke-width="1.8"
          stroke-linecap="round"
          stroke-linejoin="round"
        />
      </svg>
    </div>

    <p v-if="hint" class="kpi__hint">{{ hint }}</p>
  </div>
</template>

<style scoped>
.kpi {
  position: relative;
  padding: 14px 16px 12px;
  display: flex;
  flex-direction: column;
  gap: 6px;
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

.kpi::before {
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

.kpi:hover::before {
  opacity: 1;
}

.kpi:hover {
  border-color: rgba(51, 153, 255, 0.38);
  transform: translateY(-1px);
  box-shadow:
    inset 0 1px 0 rgba(255, 255, 255, 0.10),
    0 12px 32px rgba(0, 0, 0, 0.4);
}

.kpi > * {
  position: relative;
  z-index: 1;
}

.kpi__top {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}

.kpi__caption {
  font-size: 11px;
  line-height: 16px;
  font-weight: 600;
  letter-spacing: 0.06em;
  text-transform: uppercase;
  color: var(--al-muted-dim);
}

.kpi__icon {
  display: grid;
  place-items: center;
  width: 26px;
  height: 26px;
  border-radius: 7px;
  background: var(--al-accent-soft);
  color: var(--al-accent);
  font-size: 14px;
}

.kpi__value {
  font-size: 27px;
  line-height: 34px;
  font-weight: 650;
  font-variant-numeric: tabular-nums;
  letter-spacing: -0.025em;
  color: var(--al-text);
}

.kpi__bottom {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  min-height: 26px;
}

.kpi__change {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 2px 7px;
  border-radius: 999px;
  font-size: 11px;
  line-height: 16px;
  font-weight: 600;
  font-variant-numeric: tabular-nums;
  white-space: nowrap;
}

.kpi__change--good {
  background: var(--al-success-soft);
  border: 1px solid var(--al-success-line);
  color: var(--al-success);
}

.kpi__change--bad {
  background: var(--al-danger-soft);
  border: 1px solid rgba(248, 113, 113, 0.3);
  color: var(--al-danger);
}

.kpi__change--neutral {
  background: rgba(157, 168, 183, 0.1);
  border: 1px solid rgba(157, 168, 183, 0.2);
  color: var(--al-muted);
}

.kpi__spark {
  flex: 0 0 auto;
  height: 34px;
}

.kpi__hint {
  font-size: 11px;
  line-height: 15px;
  color: var(--al-muted-dim);
  margin-top: -2px;
}

@media (max-width: 1023px) {
  .kpi__spark {
    display: none;
  }
}
</style>
