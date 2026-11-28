/** DataTable works on open records; pages pass their typed rows through this. */
export function asRows<T extends object>(rows: readonly T[]): Record<string, unknown>[] {
  return rows as unknown as Record<string, unknown>[]
}
