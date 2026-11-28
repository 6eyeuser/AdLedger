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
  <PageHeader title="Anomalies" subtitle="Unusual daily campaign spend" />

  <el-alert
    type="info"
    :closable="false"
    show-icon
    title="Demo data — spend anomaly detection connects in M5"
    description="Flags below are computed from the M1 fixtures with the spec's MAD test, not from live ingestion."
  />

  <FilterBar
    :from="filters.from"
    :to="filters.to"
    :preset="preset"
    :show-publisher="false"
    @update:preset="applyPreset"
    @update:range="setRange"
  />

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
        <template #cell-direction="{ value }">
          <el-tag size="small" :type="value === 'above' ? 'danger' : 'warning'" effect="light">
            {{ value === 'above' ? 'Above usual' : 'Below usual' }}
          </el-tag>
        </template>
      </DataTable>
    </div>
  </template>
</template>

<style scoped>
.table-card {
  padding: 8px 12px 12px;
  overflow: hidden;
}
</style>
