import type { EChartsOption } from 'echarts'
import { formatCompactCurrency, formatCurrency } from './format'

export const CHART_COLORS = ['#4F46E5', '#0D9488', '#EA580C', '#DB2777', '#64748B']
export const CHART_HEIGHT = 320

const axisLabel = { color: '#475569', fontSize: 11 }
const splitLine = { lineStyle: { type: 'dashed' as const, color: '#E6E9F2' } }
const baseGrid = { left: 8, right: 16, top: 40, bottom: 8, containLabel: true }
const baseLegend = {
  top: 0,
  right: 0,
  icon: 'roundRect',
  itemWidth: 10,
  itemHeight: 10,
  textStyle: { color: '#475569', fontSize: 12 },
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
}): EChartsOption {
  const format = input.currency ? (value: number) => formatCompactCurrency(value) : undefined
  return {
    color: CHART_COLORS,
    grid: baseGrid,
    legend: baseLegend,
    tooltip: {
      trigger: 'axis',
      backgroundColor: '#FFFFFF',
      borderColor: '#E6E9F2',
      textStyle: { color: '#0F172A', fontSize: 12 },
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
    series: input.series.map((s, index) => ({
      name: s.name,
      type: 'line' as const,
      smooth: 0.25,
      smoothMonotone: 'x' as const,
      showSymbol: false,
      lineStyle: { width: 2, color: s.color ?? CHART_COLORS[index % CHART_COLORS.length] },
      itemStyle: { color: s.color ?? CHART_COLORS[index % CHART_COLORS.length] },
      areaStyle: s.area
        ? { opacity: 0.12, color: s.color ?? CHART_COLORS[index % CHART_COLORS.length] }
        : undefined,
      data: s.values,
      markPoint:
        index === 0 && input.markers && input.markers.length > 0
          ? {
              symbol: 'circle',
              symbolSize: 9,
              itemStyle: { color: '#B42318', borderColor: '#FFFFFF', borderWidth: 2 },
              label: { show: false },
              data: input.markers.map((m) => ({
                coord: [m.category, m.value],
                name: m.label,
              })),
            }
          : undefined,
    })),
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
      trigger: 'axis',
      axisPointer: { type: 'shadow' },
      backgroundColor: '#FFFFFF',
      borderColor: '#E6E9F2',
      textStyle: { color: '#0F172A', fontSize: 12 },
      valueFormatter: (value) => (input.currency ? formatCurrency(value as number) : String(value)),
    },
    xAxis: input.horizontal ? valueAxis : categoryAxis,
    yAxis: input.horizontal ? { ...categoryAxis, inverse: true } : valueAxis,
    series: input.series.map((s, index) => ({
      name: s.name,
      type: 'bar' as const,
      stack: input.stacked ? 'total' : undefined,
      barMaxWidth: 22,
      itemStyle: {
        color: s.color ?? CHART_COLORS[index % CHART_COLORS.length],
        borderRadius: input.stacked ? 0 : [4, 4, 0, 0],
      },
      data: s.values,
    })),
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
      trigger: 'item',
      backgroundColor: '#FFFFFF',
      borderColor: '#E6E9F2',
      textStyle: { color: '#0F172A', fontSize: 12 },
      valueFormatter: (value) => (input.currency ? formatCurrency(value as number) : String(value)),
    },
    series: [
      {
        type: 'pie' as const,
        radius: ['50%', '64%'],
        center: ['50%', '46%'],
        avoidLabelOverlap: true,
        itemStyle: { borderColor: '#FFFFFF', borderWidth: 2 },
        label: {
          formatter: '{b}\n{d}%',
          color: '#475569',
          fontSize: 10,
          lineHeight: 13,
          alignTo: 'edge' as const,
          edgeDistance: 3,
        },
        labelLine: { length: 4, length2: 6 },
        labelLayout: { hideOverlap: true },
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
      trigger: 'axis',
      axisPointer: { type: 'shadow' },
      backgroundColor: '#FFFFFF',
      borderColor: '#E6E9F2',
      textStyle: { color: '#0F172A', fontSize: 12 },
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
      nameTextStyle: { color: '#475569', fontSize: 11 },
      axisLine: { show: false },
      axisTick: { show: false },
      axisLabel,
      splitLine,
      minInterval: 1,
    },
    series: [
      {
        type: 'bar' as const,
        barCategoryGap: '2%',
        itemStyle: { color: CHART_COLORS[0], borderRadius: [3, 3, 0, 0] },
        data: input.bins.map((bin) => bin.count),
      },
    ],
  }
}

export function scatterOptions(input: {
  points: { x: string; y: number; size: number; label: string }[]
}): EChartsOption {
  return {
    color: [CHART_COLORS[3]],
    grid: { ...baseGrid, bottom: 16 },
    tooltip: {
      trigger: 'item',
      backgroundColor: '#FFFFFF',
      borderColor: '#E6E9F2',
      textStyle: { color: '#0F172A', fontSize: 12 },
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
      nameTextStyle: { color: '#475569', fontSize: 11 },
    },
    yAxis: {
      type: 'value',
      name: 'Score',
      nameTextStyle: { color: '#475569', fontSize: 11 },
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
        itemStyle: { color: CHART_COLORS[3], opacity: 0.75 },
        data: input.points.map((p) => ({ name: p.label, value: [p.x, p.y, p.size] })),
      },
    ],
  }
}
