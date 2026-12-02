<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { AssistantChartSpec } from '../api/types'

const props = withDefaults(
  defineProps<{
    chart: AssistantChartSpec
    columns: string[]
    rows: unknown[][]
    height?: number
  }>(),
  { height: 280 },
)

type ViewKind = 'bar' | 'horizontal_bar' | 'line' | 'area' | 'donut' | 'kpi' | 'table'

const COLORS = ['#4f7df3', '#fbbf24', '#34d399', '#f87171', '#38bdf8']
const VIEWS: { key: ViewKind; label: string }[] = [
  { key: 'bar', label: 'Bar' },
  { key: 'line', label: 'Line' },
  { key: 'donut', label: 'Donut' },
  { key: 'table', label: 'Table' },
]

function baseView(type: string): ViewKind {
  if (type === 'area') return 'area'
  if (type === 'horizontal_bar') return 'horizontal_bar'
  if (type === 'kpi') return 'kpi'
  if (type === 'donut') return 'donut'
  if (type === 'table') return 'table'
  if (type === 'line') return 'line'
  return 'bar'
}

const view = ref<ViewKind>(baseView(props.chart?.type ?? 'bar'))
watch(
  () => props.chart?.type,
  (type) => {
    view.value = baseView(type ?? 'bar')
  },
)

function indexOf(key: string | undefined): number {
  if (!key) return -1
  const clean = key.trim().toLowerCase()
  return props.columns.findIndex((column) => column.trim().toLowerCase() === clean)
}

const labelIndex = computed(() => {
  const index = indexOf(props.chart?.xKey)
  return index >= 0 ? index : 0
})

const labels = computed(() =>
  props.rows.map((row) => {
    const value = row[labelIndex.value]
    return value === null || value === undefined ? '—' : String(value)
  }),
)

const series = computed(() => {
  const keys = props.chart?.yKeys ?? []
  const mapped = keys
    .map((key, i) => {
      const index = indexOf(key)
      return {
        key,
        color: COLORS[i % COLORS.length],
        values: props.rows.map((row) => Number(row[index] ?? 0)),
        ok: index >= 0,
      }
    })
    .filter((entry) => entry.ok)

  if (mapped.length > 0) return mapped

  return props.columns
    .map((key, index) => ({
      key,
      color: COLORS[index % COLORS.length],
      values: props.rows.map((row) => Number(row[index] ?? 0)),
      ok: index !== labelIndex.value && props.rows.every((row) => Number.isFinite(Number(row[index]))),
    }))
    .filter((entry) => entry.ok)
    .slice(0, 3)
})

const W = 720
const PAD = { left: 56, right: 16, top: 18, bottom: 34 }
const plotW = W - PAD.left - PAD.right
const plotH = computed(() => props.height - PAD.top - PAD.bottom)

const max = computed(() => Math.max(1, ...series.value.flatMap((entry) => entry.values.map((value) => (Number.isFinite(value) ? value : 0)))))
const niceMax = computed(() => {
  const raw = max.value
  const magnitude = Math.pow(10, Math.floor(Math.log10(raw)))
  const step = magnitude / 2
  return Math.ceil(raw / step) * step
})

function yScale(value: number): number {
  return PAD.top + plotH.value * (1 - value / niceMax.value)
}

function groupWidth(): number {
  return plotW / Math.max(labels.value.length, 1)
}

function barWidth(): number {
  return Math.max(4, Math.min(26, (groupWidth() * 0.68) / Math.max(series.value.length, 1)))
}

function barX(seriesIndex: number, rowIndex: number): number {
  const width = barWidth()
  const offset = (groupWidth() - width * series.value.length) / 2
  return PAD.left + rowIndex * groupWidth() + offset + seriesIndex * width
}

const ticks = computed(() => [0, 0.5, 1].map((fraction) => Math.round(niceMax.value * fraction)))

function compact(value: number): string {
  const abs = Math.abs(value)
  if (abs >= 1_000_000_000) return `${(value / 1_000_000_000).toFixed(1)}B`
  if (abs >= 1_000_000) return `${(value / 1_000_000).toFixed(1)}M`
  if (abs >= 1_000) return `${(value / 1_000).toFixed(1)}k`
  return String(Math.round(value * 100) / 100)
}

function formatValue(value: number, format = props.chart?.format): string {
  if (!Number.isFinite(value)) return '—'
  if (format === 'currency') return `$${compact(value)}`
  if (format === 'percent') return `${Math.round(value * 100) / 100}%`
  if (format === 'roas') return `${Math.round(value * 100) / 100}x`
  return compact(value)
}

const xStep = computed(() => Math.max(1, Math.ceil(labels.value.length / 8)))
const pointXs = computed(() =>
  labels.value.map((_, index) =>
    labels.value.length === 1 ? PAD.left + plotW / 2 : PAD.left + (index * plotW) / (labels.value.length - 1),
  ),
)

const lines = computed(() =>
  series.value.map((entry) => ({
    ...entry,
    path: entry.values
      .map((value, index) => `${index === 0 ? 'M' : 'L'}${pointXs.value[index]},${yScale(Number.isFinite(value) ? value : 0)}`)
      .join(' '),
  })),
)

const areaPath = computed(() => {
  const entry = series.value[0]
  if (!entry || entry.values.length === 0) return ''
  const top = entry.values
    .map((value, index) => `${index === 0 ? 'M' : 'L'}${pointXs.value[index]},${yScale(Number.isFinite(value) ? value : 0)}`)
    .join(' ')
  return `${top} L${pointXs.value[pointXs.value.length - 1]},${PAD.top + plotH.value} L${pointXs.value[0]},${PAD.top + plotH.value} Z`
})

const donut = computed(() => {
  const values = series.value[0]?.values ?? []
  const total = values.reduce((sum, value) => sum + value, 0)
  const radius = 62
  const circumference = 2 * Math.PI * radius
  let offset = 0
  const segments = values.map((value, index) => {
    const fraction = total > 0 ? value / total : 0
    const length = fraction * circumference
    const segment = {
      color: COLORS[index % COLORS.length],
      dash: `${Math.max(length - 3, 0)} ${circumference}`,
      offset: -offset,
      label: labels.value[index] ?? '',
      value,
      percent: fraction * 100,
    }
    offset += length
    return segment
  })
  return { total, segments, radius, circumference }
})

const hover = ref<{ index: number; series: number } | null>(null)

const tooltip = computed(() => {
  if (!hover.value) return null
  const entry = series.value[hover.value.series]
  if (!entry) return null
  const value = entry.values[hover.value.index] ?? 0
  const x =
    view.value === 'line' || view.value === 'area'
      ? (pointXs.value[hover.value.index] ?? PAD.left)
      : barX(hover.value.series, hover.value.index) + barWidth() / 2
  const y = view.value === 'line' || view.value === 'area' ? yScale(value) : yScale(value)
  return {
    x,
    y: Math.max(28, y - 12),
    label: labels.value[hover.value.index] ?? '',
    value: formatValue(value),
    color: entry.color,
  }
})

function showTip(seriesIndex: number, rowIndex: number): void {
  hover.value = { series: seriesIndex, index: rowIndex }
}

function clearTip(): void {
  hover.value = null
}

const totalLabel = computed(() => formatValue(donut.value.total))
const tableRows = computed(() => props.rows.slice(0, 50))
</script>

<template>
  <div class="assistant-chart">
    <header class="assistant-chart__head">
      <div class="assistant-chart__titles">
        <h3 class="assistant-chart__title">{{ chart.title }}</h3>
        <p class="assistant-chart__meta">{{ rows.length }} rows · {{ chart.yKeys.join(' · ') || 'result' }}</p>
      </div>
      <div class="view-switch" role="group" aria-label="Chart view">
        <button
          v-for="option in VIEWS"
          :key="option.key"
          type="button"
          class="view-switch__button"
          :class="{
            'is-active': view === option.key || (option.key === 'line' && view === 'area'),
          }"
          :aria-pressed="view === option.key || (option.key === 'line' && view === 'area')"
          @click="view = option.key"
        >
          {{ option.label }}
        </button>
      </div>
    </header>

    <p v-if="rows.length === 0" class="assistant-chart__empty">
      No rows for this question. Try a wider date range or another metric.
    </p>

    <div v-else-if="view === 'kpi'" class="kpi-grid">
      <article v-for="(entry, index) in series" :key="entry.key" class="kpi-tile">
        <span class="kpi-tile__label">{{ entry.key }}</span>
        <strong class="kpi-tile__value" :style="{ color: COLORS[index % COLORS.length] }">
          {{ formatValue(entry.values[0] ?? 0) }}
        </strong>
        <span class="kpi-tile__caption">{{ labels[0] }}</span>
      </article>
    </div>

    <div v-else-if="view === 'table'" class="chart-table">
      <table>
        <caption class="al-visually-hidden">{{ chart.title }}</caption>
        <thead>
          <tr>
            <th v-for="column in columns" :key="column" scope="col">{{ column }}</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="(row, rowIndex) in tableRows" :key="rowIndex">
            <td v-for="(cell, cellIndex) in row" :key="cellIndex" :class="{ 'is-num': cellIndex > 0 }">
              {{ cellIndex > 0 ? formatValue(Number(cell ?? 0)) : String(cell ?? '—') }}
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <div v-else-if="view === 'donut'" class="donut-wrap">
      <svg class="donut" viewBox="0 0 200 200" role="img" :aria-label="chart.title">
        <g transform="translate(100, 100) rotate(-90)">
          <circle :r="donut.radius" fill="none" stroke="rgba(255,255,255,0.06)" stroke-width="18" />
          <circle
            v-for="(segment, index) in donut.segments"
            :key="index"
            :r="donut.radius"
            fill="none"
            :stroke="segment.color"
            stroke-width="18"
            stroke-linecap="round"
            :stroke-dasharray="segment.dash"
            :stroke-dashoffset="segment.offset"
          >
            <title>{{ segment.label }}: {{ formatValue(segment.value) }} ({{ segment.percent.toFixed(1) }}%)</title>
          </circle>
        </g>
        <text x="100" y="96" text-anchor="middle" class="donut__total">{{ totalLabel }}</text>
        <text x="100" y="114" text-anchor="middle" class="donut__caption">{{ chart.yKeys[0] }}</text>
      </svg>
      <ul class="donut-legend">
        <li v-for="(segment, index) in donut.segments" :key="index">
          <span class="donut-legend__dot" :style="{ background: segment.color }" />
          <span class="donut-legend__label">{{ segment.label }}</span>
          <span class="donut-legend__value">{{ formatValue(segment.value) }}</span>
          <span class="donut-legend__pct">{{ segment.percent.toFixed(1) }}%</span>
        </li>
      </ul>
    </div>

    <div v-else-if="view === 'horizontal_bar'" class="chart-body">
      <svg :viewBox="`0 0 ${W} ${height}`" role="img" :aria-label="chart.title">
        <g v-for="(label, rowIndex) in labels" :key="label + rowIndex">
          <text x="150" :y="PAD.top + (rowIndex + 0.5) * (plotH / Math.max(labels.length, 1)) + 4" text-anchor="end" class="axis-label">
            {{ label.length > 22 ? label.slice(0, 21) + '…' : label }}
          </text>
          <rect
            :x="164"
            :y="PAD.top + rowIndex * (plotH / Math.max(labels.length, 1)) + (plotH / Math.max(labels.length, 1) - Math.min(18, (plotH / labels.length) * 0.62)) / 2"
            :width="Math.max(2, ((series[0]?.values[rowIndex] ?? 0) / niceMax) * (W - 164 - 78))"
            :height="Math.max(6, Math.min(18, (plotH / labels.length) * 0.62))"
            rx="4"
            :fill="COLORS[0]"
            fill-opacity="0.85"
            @mouseenter="showTip(0, rowIndex)"
            @mouseleave="clearTip"
          />
          <text
            :x="164 + Math.max(2, ((series[0]?.values[rowIndex] ?? 0) / niceMax) * (W - 164 - 78)) + 8"
            :y="PAD.top + (rowIndex + 0.5) * (plotH / Math.max(labels.length, 1)) + 4"
            class="axis-value"
          >
            {{ formatValue(series[0]?.values[rowIndex] ?? 0) }}
          </text>
        </g>
      </svg>
    </div>

    <div v-else class="chart-body">
      <svg
        :viewBox="`0 0 ${W} ${height}`"
        role="img"
        :aria-label="chart.title"
        @mouseleave="clearTip"
      >
        <g class="grid">
          <template v-for="tick in ticks" :key="tick">
            <line :x1="PAD.left" :x2="W - PAD.right" :y1="yScale(tick)" :y2="yScale(tick)" />
            <text :x="PAD.left - 10" :y="yScale(tick) + 4" text-anchor="end" class="axis-label">
              {{ formatValue(tick) }}
            </text>
          </template>
        </g>

        <g class="x-axis">
          <template v-for="(label, index) in labels" :key="label + index">
            <text
              v-if="index % xStep === 0"
              :x="pointXs[index]"
              :y="height - 12"
              text-anchor="middle"
              class="axis-label"
            >
              {{ label.length > 12 ? label.slice(0, 11) + '…' : label }}
            </text>
          </template>
        </g>

        <template v-if="view === 'bar'">
          <g v-for="(entry, seriesIndex) in series" :key="entry.key">
            <rect
              v-for="(value, rowIndex) in entry.values"
              :key="rowIndex"
              :x="barX(seriesIndex, rowIndex)"
              :y="yScale(Number.isFinite(value) ? value : 0)"
              :width="barWidth()"
              :height="Math.max(1, PAD.top + plotH - yScale(Number.isFinite(value) ? value : 0))"
              rx="4"
              :fill="entry.color"
              :fill-opacity="hover && hover.index === rowIndex && hover.series === seriesIndex ? 1 : 0.82"
              @mouseenter="showTip(seriesIndex, rowIndex)"
            />
          </g>
        </template>

        <template v-else>
          <path v-if="view === 'area' && areaPath" :d="areaPath" fill="url(#assistant-area)" />
          <path
            v-for="entry in lines"
            :key="entry.key"
            :d="entry.path"
            fill="none"
            :stroke="entry.color"
            stroke-width="2"
            stroke-linecap="round"
            stroke-linejoin="round"
          />
          <template v-for="(entry, seriesIndex) in series" :key="'bands-' + entry.key">
            <rect
              v-for="(label, rowIndex) in labels"
              :key="label + rowIndex"
              :x="pointXs[rowIndex] - plotW / Math.max(labels.length - 1, 1) / 2"
              :y="PAD.top"
              :width="plotW / Math.max(labels.length - 1, 1)"
              :height="plotH"
              fill="transparent"
              @mouseenter="showTip(seriesIndex, rowIndex)"
            />
          </template>
          <line
            v-if="hover"
            :x1="pointXs[hover.index]"
            :x2="pointXs[hover.index]"
            :y1="PAD.top"
            :y2="PAD.top + plotH"
            stroke="rgba(255,255,255,0.16)"
            stroke-dasharray="3 4"
          />
          <circle
            v-for="(entry, seriesIndex) in series"
            v-show="hover && hover.series === seriesIndex"
            :key="'dot-' + entry.key"
            :cx="pointXs[hover ? hover.index : 0]"
            :cy="yScale(entry.values[hover ? hover.index : 0] ?? 0)"
            r="4"
            :fill="entry.color"
          />
        </template>

        <defs>
          <linearGradient id="assistant-area" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" :stop-color="COLORS[0]" stop-opacity="0.34" />
            <stop offset="100%" :stop-color="COLORS[0]" stop-opacity="0" />
          </linearGradient>
        </defs>

        <g v-if="tooltip" :transform="`translate(${tooltip.x}, ${tooltip.y})`" pointer-events="none">
          <rect x="-70" y="-30" width="140" height="38" rx="8" class="tooltip__box" />
          <text x="0" y="-14" text-anchor="middle" class="tooltip__label">{{ tooltip.label }}</text>
          <text x="0" y="2" text-anchor="middle" class="tooltip__value" :style="{ fill: tooltip.color }">
            {{ tooltip.value }}
          </text>
        </g>
      </svg>
    </div>
  </div>
</template>

<style scoped>
.assistant-chart {
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.assistant-chart__head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
}

.assistant-chart__titles {
  min-width: 0;
}

.assistant-chart__title {
  font-size: 13px;
  font-weight: 600;
  color: var(--al-text);
  letter-spacing: -0.01em;
}

.assistant-chart__meta {
  margin-top: 2px;
  font-size: 10.5px;
  color: var(--al-muted-dim);
  font-variant-numeric: tabular-nums;
}

.view-switch {
  display: inline-flex;
  gap: 3px;
  padding: 3px;
  border-radius: 9px;
  border: 1px solid rgba(194, 224, 255, 0.08);
  background: rgba(17, 22, 29, 0.55);
}

.view-switch__button {
  min-height: 24px;
  padding: 3px 10px;
  border: 1px solid transparent;
  border-radius: 6px;
  background: transparent;
  color: #c7d2e0;
  font-size: 10.5px;
  font-weight: 600;
  cursor: pointer;
  transition: background 180ms ease, border-color 180ms ease, color 180ms ease, box-shadow 180ms ease;
}

.view-switch__button:hover {
  color: #fff;
  border-color: rgba(51, 153, 255, 0.42);
  background: linear-gradient(135deg, rgba(51, 153, 255, 0.16) 0%, rgba(255, 255, 255, 0.06) 100%);
  box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.18), 0 4px 16px rgba(0, 127, 255, 0.16);
}

.view-switch__button.is-active {
  color: #fff;
  border-color: rgba(51, 153, 255, 0.6);
  background: rgba(51, 153, 255, 0.18);
}

.chart-body svg {
  width: 100%;
  height: auto;
  display: block;
  overflow: visible;
}

.grid line {
  stroke: rgba(255, 255, 255, 0.06);
  stroke-dasharray: 4 5;
}

.axis-label {
  fill: var(--al-muted-dim);
  font-size: 10px;
  font-variant-numeric: tabular-nums;
}

.axis-value {
  fill: var(--al-muted);
  font-size: 10px;
  font-variant-numeric: tabular-nums;
}

.tooltip__box {
  fill: rgba(9, 13, 19, 0.94);
  stroke: rgba(194, 224, 255, 0.16);
}

.tooltip__label {
  fill: var(--al-muted);
  font-size: 9.5px;
}

.tooltip__value {
  font-size: 12px;
  font-weight: 700;
  font-variant-numeric: tabular-nums;
}

.assistant-chart__empty {
  padding: 26px 12px;
  text-align: center;
  font-size: 12px;
  color: var(--al-muted-dim);
  border: 1px dashed var(--al-border-solid);
  border-radius: 10px;
}

.kpi-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
  gap: 10px;
}

.kpi-tile {
  display: flex;
  flex-direction: column;
  gap: 3px;
  padding: 14px 16px;
  border-radius: 11px;
  border: 1px solid rgba(194, 224, 255, 0.09);
  background: linear-gradient(155deg, rgba(22, 29, 41, 0.78) 0%, rgba(13, 17, 24, 0.7) 100%);
  box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.06);
}

.kpi-tile__label {
  font-size: 10px;
  font-weight: 700;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  color: var(--al-muted-dim);
}

.kpi-tile__value {
  font-size: 24px;
  font-weight: 650;
  letter-spacing: -0.02em;
  font-variant-numeric: tabular-nums;
}

.kpi-tile__caption {
  font-size: 10.5px;
  color: var(--al-muted-dim);
}

.chart-table {
  max-height: 300px;
  overflow: auto;
  border: 1px solid var(--al-border-solid);
  border-radius: 10px;
}

.chart-table table {
  width: 100%;
  border-collapse: collapse;
  font-size: 11.5px;
}

.chart-table th,
.chart-table td {
  padding: 6px 10px;
  text-align: left;
  border-bottom: 1px solid rgba(255, 255, 255, 0.05);
  white-space: nowrap;
}

.chart-table th {
  position: sticky;
  top: 0;
  background: rgba(13, 17, 24, 0.96);
  color: var(--al-muted-dim);
  font-size: 10px;
  font-weight: 600;
  letter-spacing: 0.04em;
  text-transform: uppercase;
}

.chart-table td.is-num,
.chart-table th:not(:first-child) {
  text-align: right;
  font-variant-numeric: tabular-nums;
}

.donut-wrap {
  display: flex;
  align-items: center;
  gap: 22px;
  flex-wrap: wrap;
  justify-content: center;
  padding: 6px 0;
}

.donut {
  width: 200px;
  height: 200px;
  flex: 0 0 auto;
}

.donut__total {
  fill: var(--al-text);
  font-size: 19px;
  font-weight: 650;
  font-variant-numeric: tabular-nums;
}

.donut__caption {
  fill: var(--al-muted-dim);
  font-size: 9.5px;
  text-transform: uppercase;
  letter-spacing: 0.06em;
}

.donut-legend {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 7px;
  min-width: 200px;
  flex: 1 1 220px;
}

.donut-legend li {
  display: grid;
  grid-template-columns: 10px minmax(0, 1fr) auto auto;
  align-items: center;
  gap: 8px;
  font-size: 11.5px;
  color: var(--al-muted);
}

.donut-legend__dot {
  width: 8px;
  height: 8px;
  border-radius: 2px;
}

.donut-legend__label {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  color: var(--al-text);
}

.donut-legend__value,
.donut-legend__pct {
  font-variant-numeric: tabular-nums;
}

.donut-legend__pct {
  color: var(--al-muted-dim);
  min-width: 44px;
  text-align: right;
}
</style>
