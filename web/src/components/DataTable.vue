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
              <span class="data-table__indicator" aria-hidden="true">{{
                sortKey === column.key ? (sortDir === 'asc' ? '↑' : '↓') : '↕'
              }}</span>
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
  border-collapse: collapse;
  font-size: 14px;
}

th {
  position: sticky;
  top: 0;
  z-index: 1;
  background: var(--al-page);
  color: var(--al-muted);
  font-size: 12px;
  font-weight: 600;
  letter-spacing: 0.02em;
  padding: 8px 12px;
  border-bottom: 1px solid var(--al-border);
  white-space: nowrap;
}

td {
  height: 48px;
  padding: 8px 12px;
  border-bottom: 1px solid var(--al-border);
  color: var(--al-text);
  vertical-align: middle;
}

tbody tr:last-child td {
  border-bottom: none;
}

tbody tr {
  transition: background-color var(--al-motion);
}

tbody tr.is-clickable {
  cursor: pointer;
}

tbody tr:hover {
  background: var(--al-tint);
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
  cursor: pointer;
}

.data-table__sort.is-right {
  flex-direction: row-reverse;
}

.data-table__indicator {
  color: var(--al-muted);
  font-size: 11px;
}

.data-table__empty {
  height: 64px;
  text-align: center;
  color: var(--al-muted);
}

@media (max-width: 767px) {
  th,
  td {
    padding: 8px;
  }
}
</style>
