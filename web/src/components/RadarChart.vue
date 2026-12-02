<script setup lang="ts">
import { computed, ref } from 'vue'

interface Series {
  label: string
  data: number[]
  color?: string
}

interface Radar {
  max?: number
  metrics: string[]
}

const props = withDefaults(
  defineProps<{
    height?: number
    series: Series[]
    radar: Radar
  }>(),
  { height: 300 },
)

const tooltip = ref<{ series: string; metric: string; value: number } | null>(null)
const hoverIndex = ref<number | null>(null)

const colors = ['#4f7df3', '#fbbf24', '#f87171', '#38bdf8', '#34d399', '#fb923c']

const max = computed(() => props.radar.max ?? Math.max(100, ...props.series.flatMap((s) => s.data)))
const metrics = computed(() => props.radar.metrics)
const rings = 4

const center = 160
const radius = 110

function scale(value: number): number {
  return (value / max.value) * radius
}

function polarToCartesian(index: number, r: number): { x: number; y: number } {
  const angle = ((2 * Math.PI) / metrics.value.length) * index - Math.PI / 2
  return {
    x: center + r * Math.cos(angle),
    y: center + r * Math.sin(angle),
  }
}

function polygonPoints(data: number[]): string {
  return metrics.value
    .map((_, index) => {
      const p = polarToCartesian(index, scale(data[index]))
      return `${p.x},${p.y}`
    })
    .join(' ')
}

const ringsGrid = computed(() => {
  const items: { points: string; r: number }[] = []
  for (let i = 1; i <= rings; i += 1) {
    const r = (radius / rings) * i
    const points = metrics.value
      .map((_, index) => polarToCartesian(index, r))
      .map((p) => `${p.x},${p.y}`)
      .join(' ')
    items.push({ points, r })
  }
  return items
})

const spokes = computed(() => {
  return metrics.value.map((metric, index) => {
    const outer = polarToCartesian(index, radius)
    return { metric, x1: center, y1: center, x2: outer.x, y2: outer.y, index }
  })
})

const labelPositions = computed(() => {
  return metrics.value.map((metric, index) => {
    const outer = polarToCartesian(index, radius + 28)
    return { metric, x: outer.x, y: outer.y, index }
  })
})

const dotPositions = computed(() => {
  const dots: Array<{
    cx: number
    cy: number
    r: number
    fill: string
    seriesLabel: string
    metric: string
    value: number
    seriesIndex: number
    metricIndex: number
  }> = []
  for (let si = 0; si < props.series.length; si += 1) {
    const s = props.series[si]
    const color = s.color ?? colors[si % colors.length]
    for (let mi = 0; mi < s.data.length; mi += 1) {
      const value = s.data[mi]
      const pos = polarToCartesian(mi, scale(value))
      dots.push({
        cx: pos.x,
        cy: pos.y,
        r: 3,
        fill: color,
        seriesLabel: s.label,
        metric: metrics.value[mi] || '',
        value,
        seriesIndex: si,
        metricIndex: mi,
      })
    }
  }
  return dots
})

const legend = computed(() =>
  props.series.map((s, index) => ({
    label: s.label,
    color: s.color ?? colors[index % colors.length],
    index,
  })),
)

function onHover(seriesLabel: string, metric: string, value: number, index: number): void {
  tooltip.value = { series: seriesLabel, metric, value }
  hoverIndex.value = index
}

function offHover(): void {
  tooltip.value = null
  hoverIndex.value = null
}
</script>

<template>
  <div class="radar">
    <svg
      :height="height"
      :viewBox="`0 0 320 ${height}`"
      class="radar__svg"
      role="img"
      :aria-label="`Radar chart comparing ${series.map((s) => s.label).join(', ')}`"
    >
      <defs>
        <filter id="radar-shadow">
          <feDropShadow dx="0" dy="1" stdDeviation="2" flood-color="#000" flood-opacity="0.4" />
        </filter>
      </defs>

      <!-- concentric rings -->
      <g class="radar__rings">
        <polygon
          v-for="(ring, i) in ringsGrid"
          :key="i"
          :points="ring.points"
          fill="none"
          :stroke="rgba(194, 224, 255, 0.12)"
          stroke-width="1"
        />
      </g>

      <!-- spokes -->
      <g class="radar__spokes">
        <line
          v-for="spoke in spokes"
          :key="spoke.index"
          :x1="spoke.x1"
          :y1="spoke.y1"
          :x2="spoke.x2"
          :y2="spoke.y2"
          :stroke="rgba(194, 224, 255, 0.10)"
          stroke-width="1"
        />
      </g>

      <!-- center dot -->
      <circle cx="center" cy="center" :r="3" fill="#6b7785" />

      <!-- series areas and strokes -->
      <g class="radar__series">
        <polygon
          v-for="(s, si) in series"
          :key="s.label"
          :points="polygonPoints(s.data)"
          :fill="s.color ?? colors[si % colors.length]"
          :fill-opacity="0.18"
          :stroke="s.color ?? colors[si % colors.length]"
          stroke-width="2"
          stroke-linejoin="round"
          class="radar__polygon"
          :class="{ 'radar__polygon--hover': hoverIndex === si }"
          @mouseenter="onHover(s.label, metrics[si < metrics.length ? si : 0], s.data[0] || 0, si)"
          @mouseleave="offHover"
        />
      </g>

      <!-- vertex dots -->
      <g class="radar__dots">
        <circle
          v-for="(dot, di) in dotPositions"
          :key="di"
          :cx="dot.cx"
          :cy="dot.cy"
          :r="hoverIndex === dot.seriesIndex && dot.metricIndex === hoverIndex ? 5 : 3"
          :fill="dot.fill"
          class="radar__dot"
          :class="{ 'radar__dot--active': hoverIndex === dot.seriesIndex && dot.metricIndex === hoverIndex }"
          @mouseenter="onHover(dot.seriesLabel, dot.metric, dot.value, dot.seriesIndex)"
          @mouseleave="offHover"
        />
      </g>

      <!-- metric labels -->
      <g class="radar__labels">
        <text
          v-for="lp in labelPositions"
          :key="lp.metric"
          :x="lp.x"
          :y="lp.y"
          text-anchor="middle"
          dominant-baseline="middle"
          fill="#c7d2e0"
          font-size="12"
          font-weight="500"
          letter-spacing="0.01em"
        >
          {{ lp.metric }}
        </text>
      </g>
    </svg>

    <!-- legend pills -->
    <div class="radar__legend">
      <span
        v-for="item in legend"
        :key="item.label"
        class="radar__legend-item"
        :class="{ 'radar__legend-item--active': hoverIndex === item.index }"
        @mouseenter="hoverIndex = item.index"
        @mouseleave="hoverIndex = null"
      >
        <span class="radar__legend-dot" :style="{ background: item.color }" aria-hidden="true" />
        <span class="radar__legend-label">{{ item.label }}</span>
      </span>
    </div>

    <!-- floating tooltip -->
    <Transition name="radar-tooltip">
      <div
        v-if="tooltip"
        class="radar__tooltip"
        :style="{
          left: '50%',
          top: '50%',
          transform: 'translate(-50%, -50%)',
        }"
      >
        <p class="radar__tooltip-series" :style="{ color: legend.find((l) => l.label === tooltip?.series)?.color }">
          {{ tooltip.series }}
        </p>
        <p class="radar__tooltip-metric">{{ tooltip.metric }}: <strong>{{ tooltip.value.toFixed(1) }}</strong> / {{ max }}</p>
      </div>
    </Transition>
  </div>
</template>

<script lang="ts">
function rgba(r: number, g: number, b: number, a: number): string {
  return `rgba(${r}, ${g}, ${b}, ${a})`
}
</script>

<style scoped>
.radar {
  position: relative;
  display: flex;
  flex-direction: column;
  align-items: center;
  height: 100%;
  min-height: 0;
  user-select: none;
}

.radar__svg {
  width: 100%;
  max-width: 320px;
  height: auto;
  margin: 0 auto;
  flex: 1 1 auto;
  min-height: 0;
}

.radar__rings,
.radar__spokes {
  pointer-events: none;
}

.radar__polygon {
  transition: fill-opacity 160ms ease, stroke-width 160ms ease;
}

.radar__polygon--hover {
  fill-opacity: 0.32;
  stroke-width: 2.4;
}

.radar__dot {
  transition: r 160ms ease, fill-opacity 160ms ease;
  cursor: inherit;
}

.radar__dot--active {
  fill-opacity: 1;
}

.radar__labels {
  pointer-events: none;
}

.radar__legend {
  display: flex;
  flex-wrap: wrap;
  justify-content: center;
  gap: 10px 16px;
  margin-top: 8px;
  padding: 0 4px;
}

.radar__legend-item {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 3px 9px 3px 7px;
  border-radius: 999px;
  border: 1px solid rgba(194, 224, 255, 0.12);
  background: rgba(17, 22, 29, 0.4);
  cursor: default;
  transition: border-color var(--al-motion), background-color var(--al-motion);
}

.radar__legend-item:hover,
.radar__legend-item--active {
  border-color: rgba(51, 153, 255, 0.4);
  background: rgba(51, 153, 255, 0.1);
}

.radar__legend-dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  flex: 0 0 auto;
}

.radar__legend-label {
  font-size: 11px;
  font-weight: 500;
  color: var(--al-muted);
  font-variant-numeric: tabular-nums;
}

.radar__tooltip {
  position: absolute;
  transform: translate(-50%, -50%);
  padding: 8px 12px;
  border-radius: 9px;
  border: 1px solid rgba(194, 224, 255, 0.14);
  background: rgba(22, 28, 36, 0.96);
  backdrop-filter: blur(8px);
  box-shadow: 0 8px 24px rgba(0, 0, 0, 0.5);
  pointer-events: none;
  min-width: 140px;
}

.radar__tooltip-series {
  font-size: 11px;
  font-weight: 600;
  margin-bottom: 2px;
}

.radar__tooltip-metric {
  font-size: 11px;
  color: var(--al-muted);
  font-variant-numeric: tabular-nums;
}

.radar-tooltip-enter-active,
.radar-tooltip-leave-active {
  transition: opacity 160ms ease, transform 160ms ease;
}

.radar-tooltip-enter-from,
.radar-tooltip-leave-to {
  opacity: 0;
  transform: translate(-50%, -40%);
}
</style>
