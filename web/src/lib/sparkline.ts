/** Tiny inline SVG sparkline; no chart instance for a 28 px strip. */
export function sparklinePoints(values: (number | null)[], width = 96, height = 28, padding = 2): string {
  const numbers = values.filter((v): v is number => typeof v === 'number' && Number.isFinite(v))
  if (numbers.length < 2) return ''
  const min = Math.min(...numbers)
  const max = Math.max(...numbers)
  const span = max - min || 1
  const step = (width - padding * 2) / (numbers.length - 1)
  return numbers
    .map((value, index) => {
      const x = padding + index * step
      const y = max === min ? height / 2 : padding + (height - padding * 2) * (1 - (value - min) / span)
      return `${x.toFixed(2)},${y.toFixed(2)}`
    })
    .join(' ')
}
