<script setup lang="ts">
import { computed, onMounted, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { DataLine, Money, TrendCharts, Wallet } from '@element-plus/icons-vue'
import PageHeader from '../components/PageHeader.vue'
import FilterBar from '../components/FilterBar.vue'
import KpiCard from '../components/KpiCard.vue'
import ChartCard from '../components/ChartCard.vue'
import BaseChart from '../components/BaseChart.vue'
import DataTable, { type Column } from '../components/DataTable.vue'
import StateBlock from '../components/StateBlock.vue'
import { useCampaignsStore } from '../stores/campaigns'
import { useReportFilters } from '../composables/useReportFilters'
import { changeBetween } from '../lib/metrics'
import { ApiError, toErrorState } from '../lib/errors'
import { formatCurrency, formatDate, formatDateShort, formatNumber, formatRatio } from '../lib/format'
import { CHART_COLORS, donutOptions, lineOptions } from '../lib/chartOptions'
import { asRows } from '../lib/rows'

const route = useRoute()
const router = useRouter()
const campaigns = useCampaignsStore()
const { filters, preset, applyPreset, setRange } = useReportFilters({ publisher: false })

const campaignId = computed(() => Number(route.params.id))
const detail = computed(() => campaigns.detail)
const loading = computed(() => campaigns.detailLoading && !detail.value)

const errorState = computed(() => {
  if (!campaigns.detailError) return null
  if (campaigns.detailError instanceof ApiError && campaigns.detailError.status === 404) {
    return { title: 'Campaign not found', message: 'It does not exist or belongs to another tenant.', traceId: null, canRetry: false }
  }
  return toErrorState(campaigns.detailError)
})

function load(): Promise<void> {
  return campaigns.loadDetail(campaignId.value, filters)
}

onMounted(() => void load())
watch(filters, () => void load(), { deep: true })
watch(campaignId, () => void load())

const adsColumns: Column[] = [
  { key: 'name', label: 'Ad' },
  { key: 'impressions', label: 'Impressions', align: 'right' },
  { key: 'clicks', label: 'Clicks', align: 'right' },
  { key: 'spend', label: 'Spend', align: 'right' },
  { key: 'conversions', label: 'Conversions', align: 'right' },
  { key: 'cpa', label: 'CPA', align: 'right' },
  { key: 'roas', label: 'ROAS', align: 'right' },
]

const series = computed(() => detail.value?.series ?? [])
const categories = computed(() => series.value.map((point) => formatDateShort(point.date)))
const spendChange = computed(() => changeBetween(detail.value?.previous?.spend, detail.value?.totals.spend))
const revenueChange = computed(() => changeBetween(detail.value?.previous?.revenue, detail.value?.totals.revenue))
const roasChange = computed(() => changeBetween(detail.value?.previous?.roas, detail.value?.totals.roas))
const conversionsChange = computed(() => changeBetween(detail.value?.previous?.conversions, detail.value?.totals.conversions))

const markers = computed(() => {
  const byDate = new Map(series.value.map((point) => [point.date, point.spend]))
  return (detail.value?.anomalies ?? [])
    .filter((marker) => byDate.has(marker.date))
    .map((marker) => ({
      category: formatDateShort(marker.date),
      value: byDate.get(marker.date) ?? 0,
      label: `${formatDate(marker.date)} · spend anomaly, score ${marker.score.toFixed(2)}`,
    }))
})

const trendOption = computed(() =>
  lineOptions({
    categories: categories.value,
    currency: true,
    series: [
      { name: 'Spend', values: series.value.map((p) => p.spend), area: true, color: CHART_COLORS[0] },
      { name: 'Revenue', values: series.value.map((p) => p.revenue), area: true, color: CHART_COLORS[1] },
    ],
    markers: markers.value,
  }),
)

const trendSummary = computed(() => {
  if (!detail.value) return 'No data'
  const anomalyText = detail.value.anomalies.length
    ? ` ${detail.value.anomalies.length} anomalies are marked on the chart.`
    : ' No anomalies were flagged in this range.'
  return `Daily spend and revenue for ${detail.value.campaign.name}, ${formatDate(filters.from)} to ${formatDate(filters.to)}. Spend ${formatCurrency(detail.value.totals.spend)}, revenue ${formatCurrency(detail.value.totals.revenue)}.${anomalyText}`
})

const adDonut = computed(() =>
  donutOptions({
    items: (detail.value?.ads ?? []).map((ad) => ({ label: ad.name.replace(/^.*—\s*/, ''), value: ad.spend })),
    currency: true,
  }),
)

const adDonutSummary = computed(() => {
  const ads = detail.value?.ads ?? []
  if (ads.length === 0) return 'No ads in this range'
  const total = ads.reduce((sum, ad) => sum + ad.spend, 0)
  return `Spend share by ad. ${ads
    .map((ad) => `${ad.name} ${formatCurrency(ad.spend)} (${total ? formatNumber((ad.spend / total) * 100, 1) : '0'}%)`)
    .join(', ')}.`
})

function back(): void {
  void router.push('/campaigns')
}
</script>

<template>
  <el-breadcrumb separator="/" class="crumb">
    <el-breadcrumb-item :to="{ path: '/campaigns' }">Campaigns</el-breadcrumb-item>
    <el-breadcrumb-item>{{ detail?.campaign.name ?? 'Campaign' }}</el-breadcrumb-item>
  </el-breadcrumb>

  <PageHeader
    :title="detail?.campaign.name ?? 'Campaign detail'"
    :subtitle="detail ? `${detail.campaign.publisher === 'google' ? 'Google' : 'Meta'} · campaign ${detail.campaign.campaignId}` : undefined"
  >
    <template #actions>
      <el-button @click="back">All campaigns</el-button>
    </template>
  </PageHeader>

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
    :variant="errorState.canRetry ? 'error' : 'not-found'"
    :title="errorState.title"
    :message="errorState.message"
    :trace-id="errorState.traceId"
    @retry="load()"
  />

  <template v-else-if="detail">
    <section class="kpi-grid" aria-label="Campaign key figures">
      <KpiCard
        caption="Spend"
        :value="formatCurrency(detail.totals.spend)"
        metric="spend"
        :change="spendChange"
        :sparkline="series.map((p) => p.spend)"
        :accent="CHART_COLORS[0]"
      >
        <template #icon><Wallet /></template>
      </KpiCard>
      <KpiCard
        caption="Revenue"
        :value="formatCurrency(detail.totals.revenue)"
        metric="revenue"
        :change="revenueChange"
        :sparkline="series.map((p) => p.revenue)"
        :accent="CHART_COLORS[1]"
      >
        <template #icon><Money /></template>
      </KpiCard>
      <KpiCard
        caption="ROAS"
        :value="formatRatio(detail.totals.roas)"
        metric="roas"
        :change="roasChange"
        :sparkline="series.map((p) => (p.spend > 0 ? p.revenue / p.spend : 0))"
        :accent="CHART_COLORS[2]"
      >
        <template #icon><TrendCharts /></template>
      </KpiCard>
      <KpiCard
        caption="Conversions"
        :value="formatNumber(detail.totals.conversions)"
        metric="conversions"
        :change="conversionsChange"
        :sparkline="series.map((p) => p.conversions)"
        :accent="CHART_COLORS[4]"
      >
        <template #icon><DataLine /></template>
      </KpiCard>
    </section>

    <ChartCard title="Daily trend" subtitle="Anomaly markers show flagged spend days">
      <BaseChart
        :option="trendOption"
        :summary="trendSummary"
        :height="320"
        :empty="series.length === 0"
        empty-message="No daily rows for this campaign in the selected range."
      />
    </ChartCard>

    <section class="detail-grid">
      <ChartCard title="Spend by ad" subtitle="Share of campaign spend">
        <BaseChart :option="adDonut" :summary="adDonutSummary" :height="280" :empty="(detail.ads.length ?? 0) === 0" />
      </ChartCard>
      <div class="al-card table-wrap">
        <header class="table-wrap__header">
          <h2 class="table-wrap__title">Ads</h2>
          <span class="table-wrap__meta">{{ detail.ads.length }} ads</span>
        </header>
        <DataTable
          :columns="adsColumns"
          :rows="asRows(detail.ads)"
          caption="Ads in this campaign"
          row-key="adId"
          empty-text="No ads in this range"
        />
      </div>
    </section>
  </template>
</template>

<style scoped>
.crumb {
  font-size: 12px;
}

.kpi-grid {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 12px;
}

.detail-grid {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 1.9fr);
  gap: 12px;
  align-items: stretch;
}

.table-wrap {
  padding: 12px 12px 8px;
  overflow: hidden;
  min-width: 0;
}

.table-wrap__header {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 10px;
  padding: 0 4px 6px;
}

.table-wrap__title {
  font-size: 13px;
  font-weight: 600;
  color: var(--al-text);
}

.table-wrap__meta {
  font-size: 10.5px;
  color: var(--al-muted-dim);
}

@media (max-width: 1023px) {
  .kpi-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .detail-grid {
    grid-template-columns: minmax(0, 1fr);
  }
}

@media (max-width: 767px) {
  .kpi-grid {
    grid-template-columns: minmax(0, 1fr);
    gap: 10px;
  }
}
</style>
