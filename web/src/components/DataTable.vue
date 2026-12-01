<script setup lang="ts">
import { formatCell } from '../lib/tableFormat'

export interface Column {
  key: string
  label: string
  align?: 'left' | 'right'
  sortable?: boolean
  width?: string
}

const props = withDefaults(
  defineProps<{
    columns: Column[]
    rows: Record<string, unknown>[]
    caption: string
    rowKey: string
    sortKey?: string
    sortDir?: 'asc' | 'desc'
    rowClickable?: boolean
    emptyText?: string
  }>(),
  { sortKey: '', sortDir: 'desc', rowClickable: false, emptyText: 'No rows for this range' },
)

const emit = defineEmits<{ sort: [key: string]; rowClick: [key: string] }>()

function ariaSort(key: string): 'ascending' | 'descending' | 'none' {
  if (props.sortKey !== key) return 'none'
  return props.sortDir === 'asc' ? 'ascending' : 'descending'
}

function onRow(row: Record<string, unknown>): void {
  if (!props.rowClickable) return
  emit('rowClick', String(row[props.rowKey]))
}

function onRowKey(event: KeyboardEvent, row: Record<string, unknown>): void {
  if (!props.rowClickable) return
  if (event.key === 'Enter' || event.key === ' ') {
    event.preventDefault()
    onRow(row)
  }
}

function valueOf(row: Record<string, unknown>, key: string): unknown {
  return row[key]
}
</script>

<template>
  <div class="data-table">
    <table>
      <caption class="al-visually-hidden">{{ caption }}</caption>
      <thead>
        <tr>
          <th
            v-for="column in columns"
            :key="column.key"
            scope="col"
            :style="column.width ? { width: column.width } : undefined"
            :class="column.align === 'right' ? 'is-right' : 'is-left'"
            :aria-sort="column.sortable ? ariaSort(column.key) : undefined"
          >
            <button
              v-if="column.sortable"
              type="button"
              class="data-table__sort"
              :class="column.align === 'right' ? 'is-right' : 'is-left'"
              @click="emit('sort', column.key)"
            >
              <span>{{ column.label }}</span>
              <span
                class="data-table__indicator"
                :class="{ 'data-table__indicator--on': sortKey === column.key }"
                aria-hidden="true"
                >{{ sortKey === column.key ? (sortDir === 'asc' ? '↑' : '↓') : '↕' }}</span
              >
            </button>
            <span v-else>{{ column.label }}</span>
          </th>
        </tr>
      </thead>
      <tbody>
        <tr
          v-for="(row, index) in rows"
          :key="`${String(row[rowKey])}-${index}`"
          :class="{ 'is-clickable': rowClickable }"
          :tabindex="rowClickable ? 0 : undefined"
          @click="onRow(row)"
          @keydown="onRowKey($event, row)"
        >
          <td
            v-for="column in columns"
            :key="column.key"
            :class="column.align === 'right' ? 'is-right al-num' : 'is-left'"
          >
            <slot :name="`cell-${column.key}`" :row="row" :value="valueOf(row, column.key)">
              {{ formatCell(column.key, valueOf(row, column.key)) }}
            </slot>
          </td>
        </tr>
        <tr v-if="rows.length === 0">
          <td :colspan="columns.length" class="data-table__empty">{{ emptyText }}</td>
        </tr>
      </tbody>
    </table>
  </div>
</template>

<style scoped>
.data-table {
  width: 100%;
  overflow-x: auto;
}

table {
  width: 100%;
  border-collapse: separate;
  border-spacing: 0;
  font-size: 13px;
}

th {
  position: sticky;
  top: 0;
  z-index: 1;
  background: var(--al-surface-raised);
  color: var(--al-muted-dim);
  font-size: 10.5px;
  font-weight: 700;
  letter-spacing: 0.07em;
  text-transform: uppercase;
  padding: 9px 12px;
  border-bottom: 1px solid var(--al-border-solid);
  white-space: nowrap;
}

td {
  height: 43px;
  padding: 8px 12px;
  border-bottom: 1px solid var(--al-border-hairline);
  color: var(--al-text);
  vertical-align: middle;
  font-variant-numeric: tabular-nums;
}

tbody tr:last-child td {
  border-bottom: none;
}

tbody tr {
  transition: background-color 120ms ease;
}

tbody tr:hover {
  background: var(--al-surface-hover);
}

tbody tr.is-clickable {
  cursor: pointer;
}

tbody tr.is-clickable:focus-visible {
  outline: 1px solid var(--al-accent);
  outline-offset: -1px;
}

th.is-left,
td.is-left {
  text-align: left;
}

th.is-right,
td.is-right {
  text-align: right;
}

.data-table__sort {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 0;
  border: none;
  background: none;
  color: inherit;
  font: inherit;
  letter-spacing: inherit;
  text-transform: inherit;
  cursor: pointer;
}

.data-table__sort:hover {
  color: var(--al-text);
}

.data-table__sort.is-right {
  flex-direction: row-reverse;
}

.data-table__indicator {
  color: #3f4a57;
  font-size: 10px;
}

.data-table__indicator--on {
  color: var(--al-accent);
}

.data-table__empty {
  height: 64px;
  text-align: center;
  color: var(--al-muted-dim);
  font-size: 13px;
}

@media (max-width: 767px) {
  th,
  td {
    padding: 8px;
  }
}
</style>
