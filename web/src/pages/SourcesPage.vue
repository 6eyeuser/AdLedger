<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { Refresh } from '@element-plus/icons-vue'
import PageHeader from '../components/PageHeader.vue'
import ChartCard from '../components/ChartCard.vue'
import BaseChart from '../components/BaseChart.vue'
import DataTable, { type Column } from '../components/DataTable.vue'
import StateBlock from '../components/StateBlock.vue'
import StatusTag from '../components/StatusTag.vue'
import { useSourcesStore } from '../stores/sources'
import { useAuthStore } from '../stores/auth'
import { toErrorState } from '../lib/errors'
import { formatDateTime, formatNumber, titleCase } from '../lib/format'
import { DEMO_TODAY, addDays } from '../lib/dates'
import { CHART_COLORS, barOptions } from '../lib/chartOptions'
import { asRows } from '../lib/rows'

const sourcesStore = useSourcesStore()
const auth = useAuthStore()
const selectedBatch = ref<string | null>(null)
let timer: ReturnType<typeof setInterval> | null = null

const errorState = computed(() => (sourcesStore.error ? toErrorState(sourcesStore.error) : null))
const loading = computed(() => sourcesStore.loading && sourcesStore.sources.length === 0)

const batchColumns: Column[] = [
  { key: 'batchId', label: 'Batch' },
  { key: 'publisher', label: 'Publisher' },
  { key: 'status', label: 'Status' },
  { key: 'received', label: 'Received', align: 'right' },
  { key: 'inserted', label: 'Inserted', align: 'right' },
  { key: 'changed', label: 'Changed', align: 'right' },
  { key: 'unchanged', label: 'Unchanged', align: 'right' },
  { key: 'stale', label: 'Stale', align: 'right' },
  { key: 'duplicate', label: 'Duplicate', align: 'right' },
  { key: 'rejected', label: 'Rejected', align: 'right' },
  { key: 'finishedAt', label: 'Finished' },
]

const batchRows = computed(() => asRows(sourcesStore.batches))

const actionChart = computed(() => {
  const recent = [...sourcesStore.batches].slice(0, 20).reverse()
  const categories = recent.map((batch) => `${batch.publisher === 'google' ? 'G' : 'M'}·${batch.batchId.slice(0, 4)}`)
  const series = [
    { name: 'Inserted', key: 'inserted' as const, color: CHART_COLORS[0] },
    { name: 'Changed', key: 'changed' as const, color: CHART_COLORS[1] },
    { name: 'Unchanged', key: 'unchanged' as const, color: CHART_COLORS[3] },
    { name: 'Stale', key: 'stale' as const, color: CHART_COLORS[5] },
    { name: 'Duplicate', key: 'duplicate' as const, color: CHART_COLORS[4] },
    { name: 'Rejected', key: 'rejected' as const, color: CHART_COLORS[2] },
  ]
  return barOptions({
    categories,
    stacked: true,
    series: series.map((entry) => ({
      name: entry.name,
      values: recent.map((batch) => batch[entry.key]),
      color: entry.color,
    })),
  })
})

const actionSummary = computed(() => {
  const recent = sourcesStore.batches.slice(0, 20)
  if (recent.length === 0) return 'No batches yet'
  const inserted = recent.reduce((sum, batch) => sum + batch.inserted, 0)
  const changed = recent.reduce((sum, batch) => sum + batch.changed, 0)
  const rejected = recent.reduce((sum, batch) => sum + batch.rejected, 0)
  return `Rows by action across the last ${recent.length} batches: ${formatNumber(inserted)} inserted, ${formatNumber(changed)} changed, ${formatNumber(rejected)} rejected.`
})

const selected = computed(() => sourcesStore.batches.find((batch) => batch.batchId === selectedBatch.value) ?? null)

function toggleBatch(key: string): void {
  selectedBatch.value = selectedBatch.value === key ? null : key
}

async function sync(sourceId: number): Promise<void> {
  await sourcesStore.sync(sourceId, addDays(DEMO_TODAY, -6), DEMO_TODAY)
}

function loadAll(): Promise<void> {
  return sourcesStore.load()
}

function startPolling(): void {
  timer = setInterval(() => {
    if (document.hidden) return
    if (sourcesStore.activeBatches > 0) void sourcesStore.loadBatches()
  }, 5_000)
}

onMounted(() => {
  void loadAll()
  startPolling()
})

onBeforeUnmount(() => {
  if (timer) clearInterval(timer)
})
</script>

<template>
  <PageHeader title="Data sources" :subtitle="`Google and Meta accounts · demo today ${DEMO_TODAY}`">
    <template #actions>
      <span v-if="sourcesStore.activeBatches > 0" class="active-pill">{{ sourcesStore.activeBatches }} active</span>
    </template>
  </PageHeader>

  <el-alert
    v-if="sourcesStore.notice"
    type="success"
    :closable="false"
    show-icon
    :title="sourcesStore.notice"
  />

  <StateBlock v-if="loading" variant="loading" />
  <StateBlock
    v-else-if="errorState"
    variant="error"
    :title="errorState.title"
    :message="errorState.message"
    :trace-id="errorState.traceId"
    @retry="loadAll()"
  />

  <template v-else>
    <section class="source-grid" aria-label="Connected sources">
      <article v-for="source in sourcesStore.sources" :key="source.sourceId" class="al-card source-card">
        <header class="source-card__header">
          <div class="source-card__id">
            <span class="source-card__glyph" :class="`source-card__glyph--${source.publisher}`" aria-hidden="true">{{
              source.publisher === 'google' ? 'G' : 'M'
            }}</span>
            <div>
              <h2 class="source-card__title">{{ titleCase(source.publisher) }}</h2>
              <p class="source-card__account">Account {{ source.externalAccountId }}</p>
            </div>
          </div>
          <StatusTag :status="source.lastSyncStatus" />
        </header>
        <p class="source-card__sync">Last sync {{ formatDateTime(source.lastSyncAt) }}</p>
        <div class="source-card__actions">
          <el-button
            v-if="auth.can.sync"
            size="small"
            type="primary"
            :icon="Refresh"
            :loading="sourcesStore.syncing === source.sourceId"
            @click="sync(source.sourceId)"
          >
            Sync last 7 days
          </el-button>
          <span v-else class="source-card__hint">An Admin can start a sync.</span>
        </div>
      </article>
      <div v-if="sourcesStore.sources.length === 0" class="al-card source-card">
        <p class="al-body">No sources connected.</p>
      </div>
    </section>

    <ChartCard title="Rows by action" subtitle="Last 20 batches">
      <BaseChart
        :option="actionChart"
        :summary="actionSummary"
        :height="280"
        :empty="sourcesStore.batches.length === 0"
        empty-message="No batch history yet."
      />
    </ChartCard>

    <div class="al-card table-card">
      <header class="table-card__header">
        <h2 class="table-card__title">Batch history</h2>
        <span class="table-card__meta">Refreshes every 5 s while a batch is active</span>
      </header>
      <DataTable
        :columns="batchColumns"
        :rows="batchRows"
        caption="Ingestion batch history"
        row-key="batchId"
        row-clickable
        empty-text="No batches yet"
        @row-click="toggleBatch"
      >
        <template #cell-batchId="{ value }">
          <code class="batch-id">{{ String(value).slice(0, 8) }}</code>
        </template>
        <template #cell-publisher="{ value }">{{ titleCase(String(value)) }}</template>
        <template #cell-status="{ value }"><StatusTag :status="String(value)" /></template>
      </DataTable>

      <div v-if="selected" class="batch-detail">
        <div class="batch-detail__header">
          <h3 class="batch-detail__title">Batch {{ selected.batchId }}</h3>
          <el-button size="small" text @click="selectedBatch = null">Close</el-button>
        </div>
        <p class="batch-detail__meta">
          {{ titleCase(selected.publisher) }} · {{ selected.dateFrom }} → {{ selected.dateTo }} · started
          {{ formatDateTime(selected.startedAt) }} · finished {{ formatDateTime(selected.finishedAt) }}
        </p>
        <p class="batch-detail__meta">
          Received {{ formatNumber(selected.received) }} · inserted {{ formatNumber(selected.inserted) }} · changed
          {{ formatNumber(selected.changed) }} · unchanged {{ formatNumber(selected.unchanged) }} · stale
          {{ formatNumber(selected.stale) }} · duplicate {{ formatNumber(selected.duplicate) }} · rejected
          {{ formatNumber(selected.rejected) }}
        </p>
        <p v-if="selected.error" class="batch-detail__error">{{ selected.error }}</p>
        <p v-else class="batch-detail__meta">No error recorded for this batch.</p>
      </div>

      <div class="table-card__footer">
        <el-pagination
          layout="prev, pager, next"
          :total="sourcesStore.total"
          :page-size="sourcesStore.pageSize"
          :current-page="sourcesStore.page"
          background
          @current-change="
            (next: number) => {
              sourcesStore.setPage(next)
              sourcesStore.loadBatches()
            }
          "
        />
      </div>
    </div>
  </template>
</template>

<style scoped>
.active-pill {
  font-size: 11px;
  font-weight: 600;
  color: var(--al-accent);
  background: var(--al-accent-soft);
  border: 1px solid rgba(51, 153, 255, 0.3);
  padding: 4px 10px;
  border-radius: 999px;
}

.source-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 12px;
}

.source-card {
  padding: 14px 16px;
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.source-card__header {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
}

.source-card__id {
  display: flex;
  align-items: center;
  gap: 10px;
}

.source-card__glyph {
  display: grid;
  place-items: center;
  width: 32px;
  height: 32px;
  border-radius: 9px;
  font-size: 13px;
  font-weight: 700;
  border: 1px solid transparent;
}

.source-card__glyph--google {
  color: var(--al-accent);
  background: var(--al-accent-soft);
  border-color: rgba(51, 153, 255, 0.28);
}

.source-card__glyph--meta {
  color: var(--al-warning);
  background: var(--al-warning-soft);
  border-color: rgba(251, 191, 36, 0.28);
}

.source-card__title {
  font-size: 13.5px;
  font-weight: 600;
  color: var(--al-text);
}

.source-card__account {
  font-size: 11px;
  color: var(--al-muted-dim);
  font-family: var(--al-mono);
}

.source-card__sync {
  font-size: 11px;
  color: var(--al-muted-dim);
}

.source-card__actions {
  display: flex;
  justify-content: flex-end;
}

.source-card__hint {
  font-size: 11px;
  color: var(--al-muted-dim);
}

.table-card {
  padding: 12px 12px 8px;
  overflow: hidden;
}

.table-card__header {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 12px;
  padding: 0 4px 6px;
  flex-wrap: wrap;
}

.table-card__title {
  font-size: 13px;
  font-weight: 600;
  color: var(--al-text);
}

.table-card__meta {
  font-size: 10.5px;
  color: var(--al-muted-dim);
}

.table-card__footer {
  display: flex;
  justify-content: flex-end;
  padding: 8px 4px 2px;
}

.batch-id {
  font-family: var(--al-mono);
  font-size: 11.5px;
  color: var(--al-accent);
}

.batch-detail {
  margin: 10px 4px 0;
  padding: 12px 14px;
  border: 1px solid var(--al-border-strong);
  border-radius: 9px;
  background: var(--al-surface-raised);
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.batch-detail__header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}

.batch-detail__title {
  font-size: 12.5px;
  font-weight: 600;
  color: var(--al-text);
}

.batch-detail__meta {
  font-size: 11px;
  line-height: 17px;
  color: var(--al-muted-dim);
}

.batch-detail__error {
  color: var(--al-danger);
  font-size: 11.5px;
  font-family: var(--al-mono);
  word-break: break-word;
}

@media (max-width: 1023px) {
  .source-grid {
    grid-template-columns: minmax(0, 1fr);
  }
}
</style>
