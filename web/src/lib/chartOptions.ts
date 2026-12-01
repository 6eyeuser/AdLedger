import type { EChartsOption } from 'echarts'
import { formatCompactCurrency, formatCurrency } from './format'

/** MUI X vivid categorical palette, tuned for a dark canvas. */
export const CHART_COLORS = ['#4F7DF3', '#FBBF24', '#F87171', '#38BDF8', '#34D399', '#FB923C']
export const CHART_HEIGHT = 320

const AXIS_TEXT = '#6B7785'
const LEGEND_TEXT = '#9DA8B7'

const axisLabel = { color: AXIS_TEXT, fontSize: 11 }
const splitLine = { lineStyle: { type: 'dashed' as const, color: 'rgba(255, 255, 255, 0.06)' } }
const baseGrid = { left: 8, right: 16, top: 42, bottom: 8, containLabel: true }
const baseLegend = {
  top: 0,
  right: 0,
  icon: 'circle',
  itemWidth: 8,
  itemHeight: 8,
  itemGap: 16,
  textStyle: { color: LEGEND_TEXT, fontSize: 12 },
}

const tooltip = {
  backgroundColor: '#161C24',
  borderColor: 'rgba(194, 224, 255, 0.14)',
  borderWidth: 1,
  padding: [8, 11],
  textStyle: { color: '#F3F6F9', fontSize: 12 },
  extraCssText: 'border-radius:10px;box-shadow:0 14px 34px rgba(0,0,0,0.6);',
}

const axisPointer = {
  type: 'line' as const,
  lineStyle: { color: 'rgba(51, 153, 255, 0.45)', type: 'dashed' as const },
  label: { backgroundColor: '#1E2631', color: '#F3F6F9', borderColor: 'transparent' },
}

function withAlpha(hex: string, alpha: number): string {
  const value = hex.replace('#', '')
  const r = parseInt(value.slice(0, 2), 16)
  const g = parseInt(value.slice(2, 4), 16)
  const b = parseInt(value.slice(4, 6), 16)
  return `rgba(${r}, ${g}, ${b}, ${alpha})`
}

function areaGradient(color: string, top = 0.34) {
  return {
    type: 'linear' as const,
    x: 0,
    y: 0,
    x2: 0,
    y2: 1,
    colorStops: [
      { offset: 0, color: withAlpha(color, top) },
      { offset: 1, color: withAlpha(color, 0) },
    ],
  }
}

export interface LineSeriesInput {
  name: string
  values: (number | null)[]
  area?: boolean
  color?: string
}

export function lineOptions(input: {
  categories: string[]
  series: LineSeriesInput[]
  currency?: boolean
  markers?: { category: string; value: number; label: string }[]
  stacked?: boolean
}): EChartsOption {
  const format = input.currency ? (value: number) => formatCompactCurrency(value) : undefined
  return {
    color: CHART_COLORS,
    grid: baseGrid,
    legend: baseLegend,
    tooltip: {
      ...tooltip,
      trigger: 'axis',
      axisPointer,
      valueFormatter: (value) => (input.currency ? formatCurrency(value as number) : String(value)),
    },
    xAxis: {
      type: 'category',
      boundaryGap: false,
      data: input.categories,
      axisLine: { show: false },
      axisTick: { show: false },
      axisLabel,
    },
    yAxis: {
      type: 'value',
      axisLine: { show: false },
      axisTick: { show: false },
      axisLabel: { ...axisLabel, formatter: format },
      splitLine,
    },
    series: input.series.map((s, index) => {
      const color = s.color ?? CHART_COLORS[index % CHART_COLORS.length]
      return {
        name: s.name,
        type: 'line' as const,
        smooth: 0.25,
        smoothMonotone: 'x' as const,
        showSymbol: false,
        symbol: 'circle',
        symbolSize: 6,
        stack: input.stacked ? 'total' : undefined,
        lineStyle: { width: 2, color },
        itemStyle: { color, borderColor: '#11161D', borderWidth: 2 },
        emphasis: { focus: 'series' as const, scale: 1.3 },
        areaStyle: s.area ? { color: areaGradient(color) } : undefined,
        data: s.values,
        markPoint:
          index === 0 && input.markers && input.markers.length > 0
            ? {
                symbol: 'circle',
                symbolSize: 9,
                itemStyle: { color: '#F87171', borderColor: '#0B0E14', borderWidth: 2 },
                label: { show: false },
                data: input.markers.map((m) => ({
                  coord: [m.category, m.value],
                  name: m.label,
                })),
              }
            : undefined,
      }
    }),
  }
}

export function barOptions(input: {
  categories: string[]
  series: { name: string; values: number[]; color?: string }[]
  horizontal?: boolean
  currency?: boolean
  stacked?: boolean
}): EChartsOption {
  const format = input.currency ? (value: number) => formatCompactCurrency(value) : undefined
  const categoryAxis = {
    type: 'category' as const,
    data: input.categories,
    axisLine: { show: false },
    axisTick: { show: false },
    axisLabel,
  }
  const valueAxis = {
    type: 'value' as const,
    axisLine: { show: false },
    axisTick: { show: false },
    axisLabel: { ...axisLabel, formatter: format },
    splitLine,
    min: 0,
  }
  return {
    color: CHART_COLORS,
    grid: { ...baseGrid, left: input.horizontal ? 8 : 8 },
    legend: baseLegend,
    tooltip: {
      ...tooltip,
      trigger: 'axis',
      axisPointer: { type: 'shadow', shadowStyle: { color: 'rgba(51, 153, 255, 0.06)' } },
      valueFormatter: (value) => (input.currency ? formatCurrency(value as number) : String(value)),
    },
    xAxis: input.horizontal ? valueAxis : categoryAxis,
    yAxis: input.horizontal ? { ...categoryAxis, inverse: true } : valueAxis,
    series: input.series.map((s, index) => {
      const color = s.color ?? CHART_COLORS[index % CHART_COLORS.length]
      return {
        name: s.name,
        type: 'bar' as const,
        stack: input.stacked ? 'total' : undefined,
        barMaxWidth: 22,
        itemStyle: {
          color,
          borderRadius: input.stacked ? 0 : [4, 4, 0, 0],
        },
        emphasis: { itemStyle: { color: withAlpha(color, 0.85) } },
        data: s.values,
      }
    }),
  }
}

export function donutOptions(input: {
  items: { label: string; value: number }[]
  currency?: boolean
}): EChartsOption {
  const sorted = [...input.items].sort((a, b) => b.value - a.value)
  const top = sorted.slice(0, 5)
  const rest = sorted.slice(5)
  const data = rest.length
    ? [...top, { label: 'Other', value: rest.reduce((sum, i) => sum + i.value, 0) }]
    : top
  return {
    color: CHART_COLORS,
    legend: { ...baseLegend, top: 'auto', bottom: 0, right: 'auto', left: 'center' },
    tooltip: {
      ...tooltip,
      trigger: 'item',
      valueFormatter: (value) => (input.currency ? formatCurrency(value as number) : String(value)),
    },
    series: [
      {
        type: 'pie' as const,
        radius: ['52%', '70%'],
        center: ['50%', '46%'],
        avoidLabelOverlap: true,
        padAngle: 1.5,
        itemStyle: { borderColor: '#11161D', borderWidth: 2, borderRadius: 4 },
        label: {
          formatter: '{b}\n{d}%',
          color: LEGEND_TEXT,
          fontSize: 10,
          lineHeight: 13,
          alignTo: 'edge' as const,
          edgeDistance: 3,
        },
        labelLine: { length: 4, length2: 6, lineStyle: { color: 'rgba(255,255,255,0.16)' } },
        labelLayout: { hideOverlap: true },
        emphasis: { scaleSize: 6, label: { color: '#F3F6F9' } },
        data: data.map((item) => ({ name: item.label, value: item.value })),
      },
    ],
  }
}

export function histogramOptions(input: {
  bins: { from: number; to: number; count: number }[]
  currency?: boolean
}): EChartsOption {
  return {
    color: [CHART_COLORS[0]],
    grid: { ...baseGrid, bottom: 18 },
    tooltip: {
      ...tooltip,
      trigger: 'axis',
      axisPointer: { type: 'shadow', shadowStyle: { color: 'rgba(51, 153, 255, 0.06)' } },
      formatter: (params) => {
        const rows = params as { name?: string; value?: number }[]
        const first = rows[0]
        return `${first?.name ?? ''}<br/>${first?.value ?? 0} campaign-days`
      },
    },
    xAxis: {
      type: 'category',
      data: input.bins.map((bin) => `${formatCompactCurrency(bin.from)}–${formatCompactCurrency(bin.to)}`),
      axisLine: { show: false },
      axisTick: { show: false },
      axisLabel: { ...axisLabel, interval: 0, rotate: input.bins.length > 6 ? 35 : 0 },
    },
    yAxis: {
      type: 'value',
      name: 'Campaign-days',
      nameTextStyle: { color: AXIS_TEXT, fontSize: 11 },
      axisLine: { show: false },
      axisTick: { show: false },
      axisLabel,
      splitLine,
      minInterval: 1,
    },
    series: [
      {
        type: 'bar' as const,
        barCategoryGap: '24%',
        itemStyle: {
          color: areaGradient(CHART_COLORS[0], 0.95),
          borderRadius: [4, 4, 0, 0],
        },
        data: input.bins.map((bin) => bin.count),
      },
    ],
  }
}

export function scatterOptions(input: {
  points: { x: string; y: number; size: number; label: string }[]
}): EChartsOption {
  return {
    color: [CHART_COLORS[2]],
    grid: { ...baseGrid, bottom: 16 },
    tooltip: {
      ...tooltip,
      trigger: 'item',
      formatter: (params) => {
        const value = (params as { data?: { name?: string; value?: [string, number, number] } }).data
        return value?.name ?? ''
      },
    },
    xAxis: {
      type: 'category',
      data: [...new Set(input.points.map((p) => p.x))].sort(),
      axisLine: { show: false },
      axisTick: { show: false },
      axisLabel,
      name: 'Flag date',
      nameLocation: 'middle',
      nameGap: 28,
      nameTextStyle: { color: AXIS_TEXT, fontSize: 11 },
    },
    yAxis: {
      type: 'value',
      name: 'Score',
      nameTextStyle: { color: AXIS_TEXT, fontSize: 11 },
      axisLine: { show: false },
      axisTick: { show: false },
      axisLabel,
      splitLine,
    },
    series: [
      {
        type: 'scatter' as const,
        symbolSize: (value: unknown) => {
          const v = value as [string, number, number]
          return Math.max(10, Math.min(40, v[2] / 120))
        },
        itemStyle: { color: CHART_COLORS[2], opacity: 0.8, borderColor: 'rgba(248,113,113,0.4)' },
        emphasis: { itemStyle: { opacity: 1 } },
        data: input.points.map((p) => ({ name: p.label, value: [p.x, p.y, p.size] })),
      },
    ],
  }
}
