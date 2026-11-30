<script setup lang="ts">
import { computed, onMounted, watch } from 'vue'
import { useRouter } from 'vue-router'
import { DataLine, Money, TrendCharts, Wallet } from '@element-plus/icons-vue'
import PageHeader from '../components/PageHeader.vue'
import FilterBar from '../components/FilterBar.vue'
import KpiCard from '../components/KpiCard.vue'
import ChartCard from '../components/ChartCard.vue'
import BaseChart from '../components/BaseChart.vue'
import DataTable, { type Column } from '../components/DataTable.vue'
import StateBlock from '../components/StateBlock.vue'
import StatusTag from '../components/StatusTag.vue'
import { useDashboardStore } from '../stores/dashboard'
import { useCampaignsStore } from '../stores/campaigns'
import { useLiveStore } from '../stores/live'
import { useReportFilters } from '../composables/useReportFilters'
import { changeBetween } from '../lib/metrics'
import { toErrorState } from '../lib/errors'
import { formatCurrency, formatDate, formatDateShort, formatDateTime, formatNumber, formatRatio, titleCase } from '../lib/format'
import { CHART_COLORS, barOptions, donutOptions, histogramOptions, lineOptions } from '../lib/chartOptions'
import { asRows } from '../lib/rows'

const dashboard = useDashboardStore()
const campaigns = useCampaignsStore()
const live = useLiveStore()
const router = useRouter()
const { filters, preset, showPublisher, applyPreset, setRange, setPublisher } = useReportFilters()

const summary = computed(() => dashboard.summary)
const series = computed(() => summary.value?.series ?? [])
const loading = computed(() => dashboard.loading && !summary.value)
const errorState = computed(() => (dashboard.error ? toErrorState(dashboard.error) : null))
const isEmpty = computed(() => !!summary.value && summary.value.series.length === 0 && !dashboard.error)

async function load(silent = false): Promise<void> {
  await Promise.all([dashboard.load(filters, { silent }), campaigns.loadTop(filters, 5)])
}

onMounted(() => {
  void load()
})

watch(filters, () => void load(), { deep: true })

// The poller reports the initial version right after mount; that first value is
// not a change, so it must not trigger a second full load of the page.
let lastSeenVersion: number | null = null
watch(
  () => live.dataVersion,
  (next) => {
    if (next === null) return
    if (lastSeenVersion === null) {
      lastSeenVersion = next
      return
    }
    if (next !== lastSeenVersion) {
      lastSeenVersion = next
      void load(true)
    }
  },
)

const categories = computed(() => series.value.map((point) => formatDateShort(point.date)))

const spendChange = computed(() => changeBetween(summary.value?.previous?.spend, summary.value?.totals.spend))
const revenueChange = computed(() => changeBetween(summary.value?.previous?.revenue, summary.value?.totals.revenue))
const roasChange = computed(() => changeBetween(summary.value?.previous?.roas, summary.value?.totals.roas))
const conversionsChange = computed(() =>
  changeBetween(summary.value?.previous?.conversions, summary.value?.totals.conversions),
)

const trendOption = computed(() =>
  lineOptions({
    categories: categories.value,
    currency: true,
    series: [
      { name: 'Spend', values: series.value.map((p) => p.spend), color: CHART_COLORS[0] },
      { name: 'Revenue', values: series.value.map((p) => p.revenue), area: true, color: CHART_COLORS[1] },
    ],
  }),
)

const trendSummary = computed(() => {
  if (!summary.value) return 'No data'
  const spend = summary.value.totals.spend
  const revenue = summary.value.totals.revenue
  return `Daily spend and revenue from ${formatDate(filters.from)} to ${formatDate(filters.to)}. Spend ${formatCurrency(spend)}, revenue ${formatCurrency(revenue)}.`
})

const publisherOption = computed(() => {
  const rows = summary.value?.byPublisher ?? []
  return barOptions({
    categories: rows.map((row) => titleCase(row.publisher)),
    currency: true,
    series: [
      { name: 'Spend', values: rows.map((row) => row.spend), color: CHART_COLORS[0] },
      { name: 'Revenue', values: rows.map((row) => row.revenue), color: CHART_COLORS[1] },
    ],
  })
})

const publisherSummary = computed(() => {
  const rows = summary.value?.byPublisher ?? []
  if (rows.length === 0) return 'No publisher data'
  return rows
    .map((row) => `${titleCase(row.publisher)}: spend ${formatCurrency(row.spend)}, revenue ${formatCurrency(row.revenue)}`)
    .join('. ')
})

const deviceOption = computed(() => {
  const items = (dashboard.breakdown?.items ?? []).map((item) => ({ label: item.label, value: item.spend }))
  return donutOptions({ items, currency: true })
})

const deviceSummary = computed(() => {
  const items = dashboard.breakdown?.items ?? []
  if (items.length === 0) return 'No device data'
  return `Spend by device. ${items
    .map((item) => `${item.label} ${formatCurrency(item.spend)} (${formatNumber(item.share * 100, 1)}%)`)
    .join(', ')}.`
})

const histogramOption = computed(() => histogramOptions({ bins: dashboard.histogram?.bins ?? [] }))
const histogramSummary = computed(() => {
  const histogram = dashboard.histogram
  if (!histogram || histogram.sampleSize === 0) return 'No campaign-day spend to distribute'
  return `Distribution of daily campaign spend across ${histogram.sampleSize} campaign-days in ${histogram.bins.length} bins.`
})

const topRows = computed(() => asRows(campaigns.topBySpend?.items ?? []))

const campaignColumns: Column[] = [
  { key: 'name', label: 'Campaign' },
  { key: 'publisher', label: 'Publisher' },
  { key: 'spend', label: 'Spend', align: 'right' },
  { key: 'revenue', label: 'Revenue', align: 'right' },
  { key: 'roas', label: 'ROAS', align: 'right' },
  { key: 'conversions', label: 'Conversions', align: 'right' },
]

function openCampaign(key: string): void {
  void router.push(`/campaigns/${key}`)
}

const anomalyCount = computed(() => summary.value?.anomalyCount ?? 0)
</script>

<template>
  <PageHeader title="Overview" subtitle="Performance for the selected range" />
  <FilterBar
    :from="filters.from"
    :to="filters.to"
    :preset="preset"
    :publisher="filters.publisher"
    :show-publisher="showPublisher"
    @update:preset="applyPreset"
    @update:range="setRange"
    @update:publisher="setPublisher"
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
    v-else-if="isEmpty"
    variant="empty"
    title="No data in this range"
    message="Try a wider date range or clear the publisher filter."
  />

  <template v-else>
    <section class="kpi-grid" aria-label="Key figures">
      <KpiCard
        caption="Spend"
        :value="formatCurrency(summary?.totals.spend)"
        metric="spend"
        :change="spendChange"
        :sparkline="series.map((p) => p.spend)"
        hint="Total media cost"
      >
        <template #icon><Wallet /></template>
      </KpiCard>
      <KpiCard
        caption="Revenue"
        :value="formatCurrency(summary?.totals.revenue)"
        metric="revenue"
        :change="revenueChange"
        :sparkline="series.map((p) => p.revenue)"
        hint="Attributed publisher revenue"
      >
        <template #icon><Money /></template>
      </KpiCard>
      <KpiCard
        caption="ROAS"
        :value="formatRatio(summary?.totals.roas)"
        metric="roas"
        :change="roasChange"
        :sparkline="series.map((p) => (p.spend > 0 ? p.revenue / p.spend : 0))"
        hint="Revenue ÷ spend"
      >
        <template #icon><TrendCharts /></template>
      </KpiCard>
      <KpiCard
        caption="Conversions"
        :value="formatNumber(summary?.totals.conversions)"
        metric="conversions"
        :change="conversionsChange"
        :sparkline="series.map((p) => p.conversions)"
        hint="Publisher-reported"
      >
        <template #icon><DataLine /></template>
      </KpiCard>
    </section>

    <section class="overview-grid">
      <ChartCard title="Spend and revenue" subtitle="Daily totals" class="overview-grid__trend">
        <BaseChart :option="trendOption" :summary="trendSummary" :height="320" />
      </ChartCard>
      <ChartCard title="By publisher" subtitle="Spend and revenue">
        <BaseChart :option="publisherOption" :summary="publisherSummary" :height="320" />
      </ChartCard>
    </section>

    <section class="overview-grid">
      <ChartCard title="Spend by device" subtitle="Share of spend">
        <BaseChart
          :option="deviceOption"
          :summary="deviceSummary"
          :height="280"
          :empty="(dashboard.breakdown?.items.length ?? 0) === 0"
        />
      </ChartCard>
      <ChartCard title="Daily campaign spend" subtitle="10 equal-width bins" class="overview-grid__trend">
        <BaseChart
          :option="histogramOption"
          :summary="histogramSummary"
          :height="280"
          :empty="(dashboard.histogram?.sampleSize ?? 0) === 0"
        />
      </ChartCard>
    </section>

    <section class="overview-grid overview-grid--meta">
      <div class="al-card panel">
        <header class="panel__header">
          <h2 class="al-section-title">Top campaigns by spend</h2>
          <RouterLink to="/campaigns" class="al-caption">All campaigns</RouterLink>
        </header>
        <DataTable
          :columns="campaignColumns"
          :rows="topRows"
          caption="Top five campaigns by spend"
          row-key="campaignId"
          row-clickable
          empty-text="No campaigns in this range"
          @row-click="openCampaign"
        >
          <template #cell-name="{ row }">
            <RouterLink :to="`/campaigns/${String(row.campaignId)}`">{{ row.name }}</RouterLink>
          </template>
          <template #cell-publisher="{ value }">
            <el-tag size="small" effect="plain" :type="value === 'google' ? 'primary' : 'warning'">
              {{ titleCase(String(value)) }}
            </el-tag>
          </template>
        </DataTable>
      </div>

      <div class="stack">
        <div class="al-card panel panel--compact">
          <h2 class="al-section-title">Freshness</h2>
          <ul class="freshness">
            <li v-for="item in summary?.freshness ?? []" :key="item.publisher">
              <div class="freshness__row">
                <span class="freshness__name">{{ titleCase(item.publisher) }}</span>
                <StatusTag :status="item.status" />
              </div>
              <p class="al-caption">Last sync {{ formatDateTime(item.lastSyncAt) }}</p>
            </li>
            <li v-if="(summary?.freshness ?? []).length === 0" class="al-caption">No sources connected</li>
          </ul>
        </div>

        <div class="al-card panel panel--compact">
          <h2 class="al-section-title">Anomalies</h2>
          <p class="anomaly-line">
            <span class="anomaly-count">{{ anomalyCount }}</span>
            <span class="al-body al-muted">flagged campaign-days in this range</span>
          </p>
          <RouterLink to="/anomalies" class="al-caption">Review anomalies</RouterLink>
        </div>
      </div>
    </section>
  </template>
</template>

<style scoped>
.kpi-grid {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 16px;
}

.overview-grid {
  display: grid;
  grid-template-columns: minmax(0, 2fr) minmax(0, 1fr);
  gap: 16px;
}

.overview-grid--meta {
  grid-template-columns: minmax(0, 2fr) minmax(0, 1fr);
  align-items: start;
}

.panel {
  padding: 16px 20px;
  display: flex;
  flex-direction: column;
  gap: 12px;
  min-width: 0;
}

.panel--compact {
  gap: 8px;
}

.panel__header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
}

.stack {
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.freshness {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.freshness__row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}

.freshness__name {
  font-weight: 500;
}

.anomaly-line {
  display: flex;
  align-items: baseline;
  gap: 8px;
}

.anomaly-count {
  font-size: 28px;
  line-height: 36px;
  font-weight: 600;
  font-variant-numeric: tabular-nums;
}

@media (max-width: 1023px) {
  .kpi-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .overview-grid,
  .overview-grid--meta {
    grid-template-columns: minmax(0, 1fr);
  }
}

@media (max-width: 767px) {
  .kpi-grid {
    grid-template-columns: minmax(0, 1fr);
    gap: 12px;
  }

  .overview-grid {
    gap: 12px;
  }
}
</style>
