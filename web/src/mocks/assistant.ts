import type { AssistantChartSpec, AssistantMetric, AssistantResponse, AssistantSpec } from '../api/types'
import { DEVICE_LABELS, dataset } from './dataset'
import { byPublisher, campaignRows, rowsFor, round2, seriesFor, sumMetrics, toTotals } from './aggregate'
import { addDays } from '../lib/dates'
import { formatDate, titleCase } from '../lib/format'

const METRIC_WORDS: { pattern: RegExp; metric: AssistantMetric }[] = [
  { pattern: /\broas\b|\breturn on ad spend\b/, metric: 'roas' },
  { pattern: /\bcpa\b|\bcost per acquisition\b/, metric: 'cpa' },
  { pattern: /\bctr\b|\bclick[- ]through\b/, metric: 'ctr' },
  { pattern: /\bcpc\b|\bcost per click\b/, metric: 'cpc' },
  { pattern: /\brevenue\b|\bsales\b/, metric: 'revenue' },
  { pattern: /\bspend\b|\bcost\b/, metric: 'spend' },
  { pattern: /\bconversions?\b/, metric: 'conversions' },
  { pattern: /\bclicks?\b/, metric: 'clicks' },
  { pattern: /\bimpressions?\b/, metric: 'impressions' },
]

const DIMENSION_LABEL: Record<AssistantSpec['dimension'], string> = {
  campaign: 'Campaign',
  publisher: 'Publisher',
  date: 'Date',
  device: 'Device',
}

function metricFrom(question: string): AssistantMetric {
  for (const { pattern, metric } of METRIC_WORDS) if (pattern.test(question)) return metric
  return 'spend'
}

function dateRangeFrom(question: string): { from: string; to: string } {
  const today = dataset.demoToday
  const explicit = question.match(/(\d{4}-\d{2}-\d{2})\s*(?:to|and|–|-)\s*(\d{4}-\d{2}-\d{2})/)
  if (explicit?.[1] && explicit[2]) return { from: explicit[1], to: explicit[2] }

  const days = question.match(/last\s+(\d{1,3})\s+days?/)
  if (days?.[1]) {
    const count = Math.min(366, Math.max(1, Number(days[1])))
    return { from: addDays(today, -(count - 1)), to: today }
  }
  if (/this month/.test(question)) return { from: `${today.slice(0, 7)}-01`, to: today }
  if (/last month/.test(question)) {
    const lastMonthEnd = addDays(`${today.slice(0, 7)}-01`, -1)
    return { from: `${lastMonthEnd.slice(0, 7)}-01`, to: lastMonthEnd }
  }
  return { from: addDays(today, -29), to: today }
}

function dimensionFrom(question: string): AssistantSpec['dimension'] {
  if (/\b(over time|daily|each day|by date|trend)\b/.test(question)) return 'date'
  if (/\bpublisher\b|\bgoogle vs meta\b|\bplatform\b/.test(question)) return 'publisher'
  if (/\bdevice\b|\bmobile\b|\bdesktop\b|\btablet\b/.test(question)) return 'device'
  return 'campaign'
}

function valueOf(metrics: object, metric: AssistantMetric): number {
  const value = (metrics as Record<string, unknown>)[metric]
  return typeof value === 'number' ? value : 0
}

export function assistantRows(spec: AssistantSpec): (string | number)[][] {
  const filters = {
    from: spec.dateRange.from,
    to: spec.dateRange.to,
    publisher: (spec.publisher ?? '') as '' | 'google' | 'meta',
  }
  const metric = spec.metrics[0] ?? 'spend'
  let rows: { label: string; value: number }[]

  if (spec.dimension === 'campaign') {
    rows = campaignRows(filters).map((row) => ({ label: row.name, value: valueOf(row, metric) }))
  } else if (spec.dimension === 'publisher') {
    rows = byPublisher(filters).map((row) => ({
      label: titleCase(row.publisher),
      value: valueOf(row, metric),
    }))
  } else if (spec.dimension === 'device') {
    rows = [1, 2, 3].map((device) => ({
      label: DEVICE_LABELS[device] ?? String(device),
      value: valueOf(
        toTotals(sumMetrics(rowsFor(filters).filter((row) => row.device === device))),
        metric,
      ),
    }))
  } else {
    rows = seriesFor(filters).map((point) => ({ label: point.date, value: valueOf(point, metric) }))
  }

  if (spec.dimension === 'date') {
    rows.sort((a, b) => a.label.localeCompare(b.label))
  } else {
    const direction = spec.sort.dir === 'asc' ? 1 : -1
    rows.sort((a, b) => (a.value - b.value) * direction)
  }

  return rows.slice(0, spec.limit).map((row) => [row.label, round2(row.value)])
}

export function answerQuestion(rawQuestion: string): AssistantResponse {
  const question = rawQuestion.trim().toLowerCase()

  if (!question) return { status: 'clarify', message: 'Ask a question about your campaign performance.' }

  if (/\b(bluepeak|other tenant|another tenant|all tenants|competitor)\b/.test(question)) {
    return {
      status: 'unsupported',
      message: 'I can only report on your own tenant. Data from other agencies is never available to me.',
    }
  }

  if (/\b(delete|drop|update|insert|truncate|password|token|sql)\b/.test(question)) {
    return { status: 'unsupported', message: 'I build read-only report requests. I cannot change data or run SQL.' }
  }

  const wantsRanking = /\b(best|worst|top|bottom|highest|lowest)\b/.test(question)
  const hasMetricWord = METRIC_WORDS.some(({ pattern }) => pattern.test(question))
  if (/\b(best|worst|doing well|good)\b/.test(question) && !hasMetricWord) {
    return {
      status: 'clarify',
      message: 'Which metric should "best" use — spend, revenue, ROAS, conversions or CPA?',
    }
  }

  const metric = metricFrom(question)
  const dimension = dimensionFrom(question)
  const dateRange = dateRangeFrom(question)
  const notes: string[] = []
  if (wantsRanking && !hasMetricWord) notes.push('no metric was given, so I used spend')

  const limitMatch = question.match(/top\s+(\d{1,2})|\b(\d{1,2})\s+(?:campaigns|ads|publishers)\b/)
  const requestedLimit = Number(limitMatch?.[1] ?? limitMatch?.[2] ?? 0)
  const limit =
    dimension === 'date'
      ? requestedLimit > 0
        ? Math.min(50, requestedLimit)
        : 50
      : Math.min(50, Math.max(1, requestedLimit || 5))

  const spec: AssistantSpec = {
    metrics: [metric],
    dimension,
    dateRange,
    publisher: /meta only|only meta/.test(question)
      ? 'meta'
      : /google only|only google/.test(question)
        ? 'google'
        : null,
    sort: { metric, dir: /\b(asc|lowest|bottom|worst)\b/.test(question) ? 'asc' : 'desc' },
    limit,
  }

  const rows = assistantRows(spec)
  const columns = [DIMENSION_LABEL[dimension], metric]

  const ranking = wantsRanking ? `Top ${limit} ` : ''
  const dimensionPhrase =
    dimension === 'campaign'
      ? 'campaigns'
      : dimension === 'publisher'
        ? 'publishers'
        : dimension === 'device'
          ? 'devices'
          : 'days'
  const subject = dimension === 'date' ? `daily ${metric}` : `${dimensionPhrase} by ${metric}`
  const interpretation = `${ranking}${subject}, ${formatDate(spec.dateRange.from)} – ${formatDate(spec.dateRange.to)}.${notes.length ? ` (${notes.join('; ')}.)` : ''}`

  const format: AssistantChartSpec['format'] = ['spend', 'revenue', 'cpc', 'cpa'].includes(metric)
    ? 'currency'
    : metric === 'ctr'
      ? 'percent'
      : metric === 'roas'
        ? 'roas'
        : 'number'

  const chart: AssistantChartSpec = {
    type: dimension === 'date' ? 'area' : dimension === 'device' ? 'donut' : 'bar',
    title: `${titleCase(metric)} by ${titleCase(dimension)}`,
    xKey: columns[0] ?? 'Dimension',
    yKeys: columns[1] ? [columns[1]] : [],
    format,
  }

  const top = rows[0]
  const summary = top
    ? `${String(top[0])} leads ${metric} with ${String(top[1])} across ${rows.length} rows.`
    : 'No rows matched that question.'

  return {
    status: 'ok',
    interpretation,
    summary,
    spec,
    columns,
    rows,
    chart,
    sql: null,
    provider: 'local-fallback',
    rowCount: rows.length,
    latencyMs: 340,
  }
}
