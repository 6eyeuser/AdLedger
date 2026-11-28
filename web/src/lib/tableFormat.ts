import {
  EMPTY,
  formatCurrency,
  formatDate,
  formatDateTime,
  formatNumber,
  formatPercent,
  formatRatio,
} from './format'

/** Default cell rendering: money, ratios and dates get their own format. */
export function formatCell(key: string, value: unknown): string {
  if (value === null || value === undefined || value === '') return EMPTY
  if (typeof value === 'number') {
    switch (key) {
      case 'spend':
      case 'revenue':
      case 'median':
      case 'value':
        return formatCurrency(value)
      case 'cpc':
      case 'cpa':
        return formatCurrency(value, 2)
      case 'ctr':
        return formatPercent(value)
      case 'share':
        return formatPercent(value, 1)
      case 'roas':
        return formatRatio(value)
      case 'score':
        return formatNumber(value, 2)
      default:
        return formatNumber(value)
    }
  }
  if (typeof value === 'boolean') return value ? 'Yes' : 'No'
  switch (key) {
    case 'statDate':
    case 'date':
    case 'dateFrom':
    case 'dateTo':
      return formatDate(String(value))
    case 'lastSyncAt':
    case 'startedAt':
    case 'finishedAt':
    case 'detectedAt':
      return formatDateTime(String(value))
    default:
      return String(value)
  }
}
