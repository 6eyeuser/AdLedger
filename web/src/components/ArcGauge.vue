<script setup lang="ts">
import { computed } from 'vue'

const props = withDefaults(
  defineProps<{
    items: { label: string; value: number; color: string }[]
    centerLabel: string
    centerCaption?: string
  }>(),
  { centerCaption: '' },
)

const CX = 110
const CY = 104
const R = 82
const ARC_LENGTH = Math.PI * R
const GAP = 7

const total = computed(() => props.items.reduce((sum, item) => sum + item.value, 0))

const segments = computed(() => {
  const sum = total.value || 1
  let acc = 0
  return props.items.map((item) => {
    const fraction = item.value / sum
    const start = acc * ARC_LENGTH
    const length = Math.max(fraction * ARC_LENGTH - GAP, 0.5)
    acc += fraction
    return {
      label: item.label,
      color: item.color,
      dash: `${length} ${ARC_LENGTH}`,
      offset: -start,
      percent: fraction * 100,
    }
  })
})
</script>

<template>
  <div class="gauge">
    <svg class="gauge__svg" viewBox="0 0 220 118" role="img" :aria-label="centerLabel">
      <path
        :d="`M ${CX - R} ${CY} A ${R} ${R} 0 0 1 ${CX + R} ${CY}`"
        fill="none"
        stroke="rgba(255, 255, 255, 0.06)"
        stroke-width="13"
        stroke-linecap="round"
      />
      <path
        v-for="segment in segments"
        :key="segment.label"
        :d="`M ${CX - R} ${CY} A ${R} ${R} 0 0 1 ${CX + R} ${CY}`"
        fill="none"
        :stroke="segment.color"
        stroke-width="13"
        stroke-linecap="round"
        :stroke-dasharray="segment.dash"
        :stroke-dashoffset="segment.offset"
      />
    </svg>
    <div class="gauge__center">
      <p class="gauge__value">{{ centerLabel }}</p>
      <p v-if="centerCaption" class="gauge__caption">{{ centerCaption }}</p>
    </div>
  </div>
</template>

<style scoped>
.gauge {
  position: relative;
  width: 100%;
  max-width: 260px;
  margin: 0 auto;
}

.gauge__svg {
  display: block;
  width: 100%;
  height: auto;
  overflow: visible;
  filter: drop-shadow(0 6px 18px rgba(0, 0, 0, 0.4));
}

.gauge__center {
  position: absolute;
  left: 0;
  right: 0;
  bottom: 2px;
  text-align: center;
}

.gauge__value {
  font-size: 21px;
  line-height: 26px;
  font-weight: 650;
  letter-spacing: -0.02em;
  font-variant-numeric: tabular-nums;
  color: var(--al-text);
}

.gauge__caption {
  font-size: 10.5px;
  line-height: 14px;
  letter-spacing: 0.05em;
  text-transform: uppercase;
  color: var(--al-muted-dim);
}
</style>
