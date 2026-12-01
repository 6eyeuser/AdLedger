<script setup lang="ts">
import { computed, onMounted, watch } from 'vue'
import { useRouter } from 'vue-router'
import PageHeader from '../components/PageHeader.vue'
import FilterBar from '../components/FilterBar.vue'
import ChartCard from '../components/ChartCard.vue'
import BaseChart from '../components/BaseChart.vue'
import DataTable, { type Column } from '../components/DataTable.vue'
import StateBlock from '../components/StateBlock.vue'
import { useAnomaliesStore } from '../stores/anomalies'
import { useReportFilters } from '../composables/useReportFilters'
import { toErrorState } from '../lib/errors'
import { formatNumber } from '../lib/format'
import { scatterOptions } from '../lib/chartOptions'
import { asRows } from '../lib/rows'

const anomalies = useAnomaliesStore()
const router = useRouter()
const { filters, preset, applyPreset, setRange } = useReportFilters({ publisher: false })

const columns: Column[] = [
  { key: 'statDate', label: 'Date' },
  { key: 'campaignName', label: 'Campaign' },
  { key: 'spend', label: 'Spend', align: 'right' },
  { key: 'median', label: 'Usual median', align: 'right' },
  { key: 'score', label: 'Score', align: 'right' },
  { key: 'direction', label: 'Direction', align: 'right' },
]

const errorState = computed(() => (anomalies.error ? toErrorState(anomalies.error) : null))
const loading = computed(() => anomalies.loading && anomalies.items.length === 0)
const rows = computed(() => asRows(anomalies.items))

const scatter = computed(() =>
  scatterOptions({
    points: anomalies.items.map((item) => ({
      x: item.statDate,
      y: item.score,
      size: Math.abs(item.spend - item.median),
      label: `${item.campaignName} · ${item.statDate} · spend ${formatNumber(item.spend)} vs usual ${formatNumber(item.median)} · score ${item.score.toFixed(2)}`,
    })),
  }),
)

const scatterSummary = computed(() => {
  const items = anomalies.items
  if (items.length === 0) return 'No anomalies flagged in this range'
  const above = items.filter((item) => item.direction === 'above').length
  return `${items.length} flagged campaign-days, ${above} above usual spend and ${items.length - above} below.`
})

function severity(score: unknown): 'high' | 'medium' | 'low' {
  const value = Math.abs(Number(score) || 0)
  if (value >= 4) return 'high'
  if (value >= 3) return 'medium'
  return 'low'
}

function openCampaign(key: string): void {
  void router.push(`/campaigns/${key}`)
}

function load(): Promise<void> {
  return anomalies.load(filters)
}

onMounted(() => void load())
watch(filters, () => void load(), { deep: true })
</script>

<template>
  <PageHeader title="Anomalies" subtitle="Unusual daily campaign spend">
    <template #actions>
      <span v-if="anomalies.items.length > 0" class="count-pill">{{ anomalies.items.length }} flagged</span>
    </template>
  </PageHeader>

  <section class="control-bar al-card" aria-label="Report controls">
    <FilterBar
      :from="filters.from"
      :to="filters.to"
      :preset="preset"
      :show-publisher="false"
      @update:preset="applyPreset"
      @update:range="setRange"
    />
  </section>

  <StateBlock v-if="loading" variant="loading" />
  <StateBlock
    v-else-if="errorState"
    variant="error"
    :title="errorState.title"
    :message="errorState.message"
    :trace-id="errorState.traceId"
    @retry="load()"
  />
  <StateBlock
    v-else-if="anomalies.items.length === 0"
    variant="empty"
    title="No anomalies in this range"
    message="Spend sat inside the expected band every day."
  />

  <template v-else>
    <ChartCard title="Flagged spend by date" subtitle="Score is (0.6745 × deviation) ÷ MAD">
      <BaseChart :option="scatter" :summary="scatterSummary" :height="280" />
    </ChartCard>

    <div class="al-card table-card">
      <header class="table-card__header">
        <h2 class="table-card__title">Flagged campaign-days</h2>
        <span class="table-card__meta">MAD-based detection</span>
      </header>
      <DataTable
        :columns="columns"
        :rows="rows"
        caption="Flagged campaign spend"
        row-key="campaignId"
        row-clickable
        @row-click="openCampaign"
      >
        <template #cell-campaignName="{ row }">
          <RouterLink :to="`/campaigns/${String(row.campaignId)}`">{{ row.campaignName }}</RouterLink>
        </template>
        <template #cell-score="{ value }">
          <span class="score" :class="`score--${severity(value)}`">{{ Number(value).toFixed(2) }}</span>
        </template>
        <template #cell-direction="{ value }">
          <span class="dir" :class="value === 'above' ? 'dir--above' : 'dir--below'">
            {{ value === 'above' ? 'Above usual' : 'Below usual' }}
          </span>
        </template>
      </DataTable>
    </div>
  </template>
</template>

<style scoped>
.count-pill {
  font-size: 11px;
  font-weight: 600;
  color: var(--al-danger);
  background: var(--al-danger-soft);
  border: 1px solid rgba(248, 113, 113, 0.3);
  padding: 4px 10px;
  border-radius: 999px;
  font-variant-numeric: tabular-nums;
}

.control-bar {
  padding: 10px 14px;
  background: linear-gradient(180deg, #131923 0%, #11161d 100%);
}

.table-card {
  padding: 12px 12px 8px;
  overflow: hidden;
}

.table-card__header {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 10px;
  padding: 0 4px 6px;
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

.score {
  display: inline-flex;
  align-items: center;
  justify-content: flex-end;
  min-width: 44px;
  height: 20px;
  padding: 0 7px;
  border-radius: 999px;
  font-size: 10.5px;
  font-weight: 600;
  font-variant-numeric: tabular-nums;
  border: 1px solid transparent;
}

.score--high {
  color: var(--al-danger);
  background: var(--al-danger-soft);
  border-color: rgba(248, 113, 113, 0.3);
}

.score--medium {
  color: var(--al-warning);
  background: var(--al-warning-soft);
  border-color: rgba(251, 191, 36, 0.3);
}

.score--low {
  color: var(--al-muted);
  background: rgba(157, 168, 183, 0.1);
  border-color: rgba(157, 168, 183, 0.2);
}

.dir {
  display: inline-flex;
  align-items: center;
  height: 20px;
  padding: 0 8px;
  border-radius: 999px;
  font-size: 10.5px;
  font-weight: 600;
  border: 1px solid transparent;
}

.dir--above {
  color: var(--al-danger);
  background: var(--al-danger-soft);
  border-color: rgba(248, 113, 113, 0.24);
}

.dir--below {
  color: var(--al-warning);
  background: var(--al-warning-soft);
  border-color: rgba(251, 191, 36, 0.24);
}
</style>
