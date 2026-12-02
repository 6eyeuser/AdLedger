<script setup lang="ts">
import { computed, onMounted, watch } from 'vue'
import { useRouter } from 'vue-router'
import { DataLine, Money, TrendCharts, View, Wallet } from '@element-plus/icons-vue'
import PageHeader from '../components/PageHeader.vue'
import FilterBar from '../components/FilterBar.vue'
import KpiCard from '../components/KpiCard.vue'
import ChartCard from '../components/ChartCard.vue'
import BaseChart from '../components/BaseChart.vue'
import ArcGauge from '../components/ArcGauge.vue'
import DataTable, { type Column } from '../components/DataTable.vue'
import StateBlock from '../components/StateBlock.vue'
import StatusTag from '../components/StatusTag.vue'
import { useDashboardStore } from '../stores/dashboard'
import { useCampaignsStore } from '../stores/campaigns'
import { useLiveStore } from '../stores/live'
import { useReportFilters } from '../composables/useReportFilters'
import { changeBetween } from '../lib/metrics'
import { toErrorState } from '../lib/errors'
import {
  formatCompactCurrency,
  formatCurrency,
  formatDate,
  formatDateShort,
  formatDateTime,
  formatNumber,
  formatPercent,
  formatRatio,
  titleCase,
} from '../lib/format'
import { CHART_COLORS, barOptions, donutOptions, histogramOptions, lineOptions } from '../lib/chartOptions'
import RadarChart from '../components/RadarChart.vue'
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
const clicksChange = computed(() => changeBetween(summary.value?.previous?.clicks, summary.value?.totals.clicks))

const trendOption = computed(() =>
  lineOptions({
    categories: categories.value,
    currency: true,
    series: [
      { name: 'Spend', values: series.value.map((p) => p.spend), area: true, color: CHART_COLORS[0] },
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

const publisherRows = computed(() => summary.value?.byPublisher ?? [])
const publisherTotal = computed(() => publisherRows.value.reduce((sum, row) => sum + row.spend, 0))

const gaugeItems = computed(() =>
  publisherRows.value.map((row, index) => ({
    label: titleCase(row.publisher),
    value: row.spend,
    color: CHART_COLORS[index % CHART_COLORS.length],
  })),
)

const gaugeLegend = computed(() =>
  publisherRows.value.map((row, index) => ({
    label: titleCase(row.publisher),
    color: CHART_COLORS[index % CHART_COLORS.length],
    spend: formatCurrency(row.spend),
    share: publisherTotal.value > 0 ? formatPercent(row.spend / publisherTotal.value, 1) : '—',
  })),
)

const publisherOption = computed(() =>
  barOptions({
    categories: publisherRows.value.map((row) => titleCase(row.publisher)),
    currency: true,
    series: [
      { name: 'Spend', values: publisherRows.value.map((row) => row.spend), color: CHART_COLORS[0] },
      { name: 'Revenue', values: publisherRows.value.map((row) => row.revenue), color: CHART_COLORS[1] },
    ],
  }),
)

const publisherSummary = computed(() => {
  const rows = publisherRows.value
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

// ── Publisher performance radar (client-side normalized metrics) ──────────
// Compare each publisher across 6 normalized dimensions computed purely
// from the already-fetched byPublisher summary — no extra API call.
const METRIC_KEYS = ['spend', 'revenue', 'clicks', 'conversions'] as const
type MetricKey = (typeof METRIC_KEYS)[number]

const maxOf = (key: MetricKey): number => {
  const rows = publisherRows.value
  if (rows.length === 0) return 1
  return Math.max(1, ...rows.map((r) => r[key]))
}

const radarSeries = computed<Array<{ label: string; data: number[]; color?: string }>>(() => {
  const rows = publisherRows.value
  if (rows.length === 0) return []
  const metrics: string[] = ['Spend', 'Revenue', 'Clicks', 'Conversions']
  return rows.map((row, index) => ({
    label: titleCase(row.publisher),
    data: metrics.map((_, mi) => {
      const key = METRIC_KEYS[mi] as MetricKey
      const max = maxOf(key)
      return max > 0 ? Math.round((row[key] / max) * 100) : 0
    }),
    color: CHART_COLORS[index % CHART_COLORS.length],
  }))
})

const radarMetrics = computed<string[]>(() => {
  if (publisherRows.value.length === 0) return ['Spend', 'Revenue', 'Clicks', 'Conversions']
  return ['Spend', 'Revenue', 'Clicks', 'Conversions']
})

const radarMax = computed(() => 100)
const radarEmpty = computed(() => publisherRows.value.length === 0)
</script>

<template>
  <PageHeader title="Overview" subtitle="Performance for the selected range">
    <template #actions>
      <span class="range-chip">
        {{ formatDate(filters.from) }} <span aria-hidden="true">→</span> {{ formatDate(filters.to) }}
      </span>
    </template>
  </PageHeader>

  <section class="control-bar al-card" aria-label="Report controls">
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
        :accent="CHART_COLORS[0]"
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
        :accent="CHART_COLORS[1]"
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
        :accent="CHART_COLORS[2]"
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
        :accent="CHART_COLORS[4]"
      >
        <template #icon><DataLine /></template>
      </KpiCard>
      <KpiCard
        caption="Clicks"
        :value="formatNumber(summary?.totals.clicks)"
        metric="clicks"
        :change="clicksChange"
        :sparkline="series.map((p) => p.clicks)"
        hint="Outbound clicks"
        :accent="CHART_COLORS[3]"
      >
        <template #icon><View /></template>
      </KpiCard>
    </section>

    <section class="hero-grid">
      <ChartCard title="Spend and revenue" subtitle="Daily totals across the selected range" class="hero-grid__main">
        <BaseChart :option="trendOption" :summary="trendSummary" :height="326" />
      </ChartCard>

      <div class="hero-rail">
        <ChartCard title="Publisher share" subtitle="Spend distribution">
          <ArcGauge
            v-if="gaugeItems.length > 0"
            :items="gaugeItems"
            :center-label="formatCompactCurrency(publisherTotal)"
            center-caption="Total spend"
          />
          <StateBlock v-else variant="empty" message="No publisher data for this range." />
          <ul v-if="gaugeLegend.length > 0" class="legend">
            <li v-for="item in gaugeLegend" :key="item.label" class="legend__row">
              <span class="legend__dot" :style="{ background: item.color }" aria-hidden="true" />
              <span class="legend__label">{{ item.label }}</span>
              <span class="legend__value">{{ item.spend }}</span>
              <span class="legend__share">{{ item.share }}</span>
            </li>
          </ul>
        </ChartCard>

        <ChartCard title="Publisher performance" subtitle="Spend vs revenue">
          <BaseChart
            :option="publisherOption"
            :summary="publisherSummary"
            :height="188"
            :empty="publisherRows.length === 0"
          />
        </ChartCard>
      </div>
    </section>

    <section class="secondary-grid">
      <ChartCard title="Spend by device" subtitle="Share of spend">
        <BaseChart
          :option="deviceOption"
          :summary="deviceSummary"
          :height="270"
          :empty="(dashboard.breakdown?.items.length ?? 0) === 0"
        />
      </ChartCard>
      <ChartCard title="Daily campaign spend" subtitle="10 equal-width bins">
        <BaseChart
          :option="histogramOption"
          :summary="histogramSummary"
          :height="270"
          :empty="(dashboard.histogram?.sampleSize ?? 0) === 0"
        />
      </ChartCard>
      <ChartCard title="Publisher scorecard" subtitle="Normalized performance across metrics" class="radar-card">
        <RadarChart
          v-if="!radarEmpty"
          :height="260"
          :series="radarSeries"
          :radar="{ max: radarMax, metrics: radarMetrics }"
        />
        <StateBlock v-else variant="empty" message="No publisher data for this range." />
        <p v-if="!radarEmpty" class="radar-summary">
          Each publisher is scored 0–100 against the strongest publisher in this range across spend, revenue, clicks and conversions.
        </p>
      </ChartCard>
      <div class="al-card panel panel--meta">
        <h2 class="panel__title">Freshness</h2>
        <ul class="freshness">
          <li v-for="item in summary?.freshness ?? []" :key="item.publisher" class="freshness__item">
            <div class="freshness__row">
              <span class="freshness__name">{{ titleCase(item.publisher) }}</span>
              <StatusTag :status="item.status" />
            </div>
            <p class="freshness__time">Last sync {{ formatDateTime(item.lastSyncAt) }}</p>
          </li>
          <li v-if="(summary?.freshness ?? []).length === 0" class="freshness__time">No sources connected</li>
        </ul>

        <div class="anomaly-box">
          <p class="anomaly-box__label">Anomalies</p>
          <p class="anomaly-box__value">
            {{ anomalyCount }}
            <span>flagged campaign-days</span>
          </p>
          <RouterLink to="/anomalies" class="anomaly-box__link">Review anomalies →</RouterLink>
        </div>
      </div>
    </section>

    <section class="al-card panel">
      <header class="panel__header">
        <h2 class="panel__title">Top campaigns by spend</h2>
        <RouterLink to="/campaigns" class="panel__link">All campaigns →</RouterLink>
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
          <span class="publisher-chip" :class="`publisher-chip--${String(value)}`">{{ titleCase(String(value)) }}</span>
        </template>
      </DataTable>
    </section>
  </template>
</template>

<style scoped>
.range-chip {
  font-family: var(--al-mono);
  font-size: 11px;
  color: var(--al-muted-dim);
  padding: 4px 10px;
  border-radius: 999px;
  border: 1px solid var(--al-border-solid);
  background: var(--al-surface);
  font-variant-numeric: tabular-nums;
}

.control-bar {
  padding: 10px 14px;
  display: flex;
  align-items: center;
  gap: 12px;
  flex-wrap: wrap;
}

.kpi-grid {
  display: grid;
  grid-template-columns: repeat(5, minmax(0, 1fr));
  gap: 12px;
}

.hero-grid {
  display: grid;
  grid-template-columns: minmax(0, 1.85fr) minmax(0, 1fr);
  gap: 12px;
  align-items: stretch;
}

/* Both hero columns stretch to the same height; the charts absorb the
   extra space instead of leaving empty space inside the cards. */
.hero-grid__main > :deep(.base-chart),
.hero-rail :deep(.base-chart) {
  flex: 1;
  min-height: 0;
}

.hero-grid__main > :deep(.base-chart__canvas),
.hero-rail :deep(.base-chart__canvas) {
  flex: 1;
  min-height: 160px;
}

.hero-rail {
  display: grid;
  grid-template-rows: 1fr 1fr;
  gap: 12px;
}

.hero-rail :deep(.chart-card) {
  height: 100%;
}

.legend {
  list-style: none;
  margin: 2px 0 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.legend__row {
  display: grid;
  grid-template-columns: 8px minmax(0, 1fr) auto auto;
  align-items: center;
  gap: 8px;
  font-size: 11.5px;
}

.legend__dot {
  width: 7px;
  height: 7px;
  border-radius: 50%;
}

.legend__label {
  color: var(--al-muted);
}

.legend__value {
  color: var(--al-text);
  font-variant-numeric: tabular-nums;
  font-weight: 500;
}

.legend__share {
  min-width: 44px;
  text-align: right;
  color: var(--al-muted-dim);
  font-variant-numeric: tabular-nums;
}

.secondary-grid {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 1.35fr) minmax(0, 0.9fr);
  gap: 12px;
  align-items: stretch;
}

.panel {
  padding: 14px 16px;
  display: flex;
  flex-direction: column;
      gap: 10px;
  min-width: 0;
}

.radar-card {
  padding: 12px 14px 10px;
}

.radar-card .glass-card {
  border-radius: var(--al-radius-card);
}

.radar-summary {
  font-size: 10.5px;
  line-height: 15px;
  color: var(--al-muted-dim);
  padding: 0 2px;
  margin-top: 4px;
}

.panel--meta {
  gap: 14px;
}

.panel__header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
}

.panel__title {
  font-size: 13px;
  line-height: 18px;
  font-weight: 600;
  letter-spacing: -0.01em;
  color: var(--al-text);
}

.panel__link {
  font-size: 11.5px;
  color: var(--al-accent);
}

.freshness {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.freshness__row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}

.freshness__name {
  font-size: 12.5px;
  font-weight: 500;
  color: var(--al-text);
}

.freshness__time {
  font-size: 10.5px;
  color: var(--al-muted-dim);
}

.anomaly-box {
  margin-top: auto;
  padding: 10px 12px;
  border-radius: 9px;
  border: 1px solid rgba(248, 113, 113, 0.22);
  background: var(--al-danger-soft);
}

.anomaly-box__label {
  font-size: 10px;
  font-weight: 700;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  color: var(--al-danger);
}

.anomaly-box__value {
  margin-top: 2px;
  font-size: 22px;
  line-height: 28px;
  font-weight: 650;
  font-variant-numeric: tabular-nums;
  color: var(--al-text);
}

.anomaly-box__value span {
  font-size: 10.5px;
  font-weight: 400;
  color: var(--al-muted-dim);
  letter-spacing: 0;
}

.anomaly-box__link {
  display: inline-block;
  margin-top: 4px;
  font-size: 11px;
  color: var(--al-danger);
}

.publisher-chip {
  display: inline-flex;
  align-items: center;
  height: 20px;
  padding: 0 8px;
  border-radius: 999px;
  font-size: 10.5px;
  font-weight: 600;
  border: 1px solid var(--al-border-strong);
  color: var(--al-muted);
  background: rgba(157, 168, 183, 0.08);
}

.publisher-chip--google {
  color: var(--al-accent);
  background: var(--al-accent-soft);
  border-color: rgba(51, 153, 255, 0.3);
}

.publisher-chip--meta {
  color: var(--al-warning);
  background: var(--al-warning-soft);
  border-color: rgba(251, 191, 36, 0.3);
}

@media (max-width: 1280px) {
  .kpi-grid {
    grid-template-columns: repeat(3, minmax(0, 1fr));
  }

  .secondary-grid {
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
  }

  .panel--meta {
    grid-column: span 2;
  }
}

@media (max-width: 1023px) {
  .hero-grid {
    grid-template-columns: minmax(0, 1fr);
  }

  .hero-rail {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}

@media (max-width: 767px) {
  .kpi-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 10px;
  }

  .secondary-grid,
  .hero-rail {
    grid-template-columns: minmax(0, 1fr);
  }

  .panel--meta {
    grid-column: auto;
  }
}
</style>
