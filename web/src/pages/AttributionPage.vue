<script setup lang="ts">
import { computed, onMounted, watch } from 'vue'
import PageHeader from '../components/PageHeader.vue'
import FilterBar from '../components/FilterBar.vue'
import ChartCard from '../components/ChartCard.vue'
import BaseChart from '../components/BaseChart.vue'
import DataTable, { type Column } from '../components/DataTable.vue'
import StateBlock from '../components/StateBlock.vue'
import { useAttributionStore } from '../stores/attribution'
import { useReportFilters } from '../composables/useReportFilters'
import { toErrorState } from '../lib/errors'
import { formatCurrency, formatDate, formatNumber, formatPercent, titleCase } from '../lib/format'
import { barOptions, donutOptions } from '../lib/chartOptions'
import { asRows } from '../lib/rows'
import type { AttributionModel } from '../api/types'

const shop = useAttributionStore()
const { filters, preset, applyPreset, setRange } = useReportFilters({ publisher: false })

const MODELS: { value: AttributionModel; label: string; rule: string }[] = [
  { value: 'first', label: 'First touch', rule: 'All credit goes to the first touch in the journey.' },
  { value: 'last', label: 'Last touch', rule: 'All credit goes to the last touch before conversion.' },
  { value: 'linear', label: 'Linear', rule: 'Every touch in the journey gets equal credit.' },
  {
    value: 'time-decay',
    label: 'Time decay',
    rule: 'Credit halves every 7 days before conversion, then is normalised across touches.',
  },
  {
    value: 'shapley',
    label: 'Shapley',
    rule: 'Exact Shapley value over channel sets: credit reflects each channel’s marginal contribution.',
  },
]

const model = computed({
  get: () => shop.model,
  set: (next: AttributionModel) => {
    shop.setModel(next)
    void load()
  },
})

const explanation = computed(() => MODELS.find((m) => m.value === shop.model)?.rule ?? '')

function load(): Promise<void> {
  return shop.load(filters)
}

onMounted(() => void load())
watch(filters, () => void load(), { deep: true })

const errorState = computed(() => (shop.error ? toErrorState(shop.error) : null))
const data = computed(() => shop.data)
const loading = computed(() => shop.loading && !data.value)

const channelBar = computed(() =>
  barOptions({
    categories: (data.value?.channels ?? []).map((c) => titleCase(c.channel.replace(/_/g, ' '))),
    series: [{ name: 'Conversions', values: (data.value?.channels ?? []).map((c) => c.conversions) }],
  }),
)

const channelBarSummary = computed(() => {
  const channels = data.value?.channels ?? []
  if (channels.length === 0) return 'No attributed channels'
  return `Conversions by channel. ${channels
    .map((c) => `${titleCase(c.channel.replace(/_/g, ' '))} ${formatNumber(c.conversions, 0)}`)
    .join(', ')}.`
})

const channelDonut = computed(() =>
  donutOptions({
    items: (data.value?.channels ?? []).map((c) => ({ label: titleCase(c.channel.replace(/_/g, ' ')), value: c.conversions })),
  }),
)

const channelDonutSummary = computed(() => {
  const channels = data.value?.channels ?? []
  if (channels.length === 0) return 'No channel shares'
  return `Share of attributed conversions. ${channels
    .map((c) => `${titleCase(c.channel.replace(/_/g, ' '))} ${formatPercent(c.share, 1)}`)
    .join(', ')}.`
})

const touchOption = computed(() =>
  barOptions({
    categories: (data.value?.touchHistogram ?? []).map((bucket) => bucket.label),
    series: [{ name: 'Journeys', values: (data.value?.touchHistogram ?? []).map((bucket) => bucket.count) }],
  }),
)
const touchSummary = computed(() => {
  const buckets = data.value?.touchHistogram ?? []
  if (buckets.length === 0) return 'No journey data'
  return `Touches per converting journey. ${buckets.map((b) => `${b.label} touch${b.label === '1' ? '' : 'es'}: ${formatNumber(b.count)}`).join(', ')}.`
})

const columns: Column[] = [
  { key: 'channel', label: 'Channel' },
  { key: 'conversions', label: 'Conversions', align: 'right' },
  { key: 'value', label: 'Value', align: 'right' },
  { key: 'share', label: 'Share', align: 'right' },
]

const rows = computed(() =>
  asRows((data.value?.channels ?? []).map((c) => ({ ...c, channel: titleCase(c.channel.replace(/_/g, ' ')) }))),
)
</script>

<template>
  <PageHeader title="Attribution" subtitle="Journey credit by model">
    <template #actions>
      <el-select v-model="model" size="default" style="width: 180px" aria-label="Attribution model">
        <el-option v-for="option in MODELS" :key="option.value" :label="option.label" :value="option.value" />
      </el-select>
    </template>
  </PageHeader>

  <el-alert
    type="info"
    :closable="false"
    show-icon
    title="Demo data — the attribution service connects in M5"
    description="Numbers on this page come from the M1 fixture set, not from journey events in SQL Server."
  />

  <FilterBar
    :from="filters.from"
    :to="filters.to"
    :preset="preset"
    :show-publisher="false"
    @update:preset="applyPreset"
    @update:range="setRange"
  />

  <p class="explanation al-body">
    <strong>{{ MODELS.find((m) => m.value === shop.model)?.label }}</strong> — {{ explanation }}
  </p>
  <p v-if="shop.model === 'shapley'" class="al-caption">
    Shapley is order-independent: a channel set earns the same credit whichever order the touches happened in.
  </p>
  <p v-if="data?.fallback" class="fallback">Every Shapley share was zero, so this report fell back to linear attribution.</p>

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
    v-else-if="!data"
    variant="empty"
    title="No attribution yet"
    message="Import journey events to see channel credit."
  />

  <template v-else>
    <section class="summary-grid" aria-label="Attribution summary">
      <div class="al-card summary-card">
        <p class="al-caption">Attributed conversions</p>
        <p class="summary-card__value">{{ formatNumber(data.totalConversions) }}</p>
      </div>
      <div class="al-card summary-card">
        <p class="al-caption">Attributed value</p>
        <p class="summary-card__value">{{ formatCurrency(data.totalValue) }}</p>
      </div>
      <div class="al-card summary-card">
        <p class="al-caption">Unattributed conversions</p>
        <p class="summary-card__value">{{ formatNumber(data.unattributed) }}</p>
        <p class="al-caption">Conversions with no touch in the previous 30 days</p>
      </div>
    </section>

    <p class="al-caption reconcile">
      Journey conversions are measured separately from ad metrics, so these totals are not reconciled with the
      Overview.
    </p>

    <section class="chart-grid">
      <ChartCard title="Conversions by channel" :subtitle="formatDate(filters.from) + ' – ' + formatDate(filters.to)">
        <BaseChart :option="channelBar" :summary="channelBarSummary" :height="300" :empty="data.channels.length === 0" />
      </ChartCard>
      <ChartCard title="Channel share" subtitle="Attributed conversions">
        <BaseChart :option="channelDonut" :summary="channelDonutSummary" :height="300" :empty="data.channels.length === 0" />
      </ChartCard>
    </section>

    <div class="al-card table-card">
      <h2 class="al-section-title">Channel detail</h2>
      <DataTable :columns="columns" :rows="rows" caption="Attribution by channel" row-key="channel" />
    </div>

    <ChartCard title="Touches per converting journey" subtitle="How many touches a converting visitor had">
      <BaseChart
        :option="touchOption"
        :summary="touchSummary"
        :height="260"
        :empty="data.touchHistogram.length === 0"
      />
    </ChartCard>
  </template>
</template>

<style scoped>
.explanation {
  color: var(--al-text);
}

.fallback {
  color: var(--al-warning);
  font-size: 13px;
}

.summary-grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 16px;
}

.summary-card {
  padding: 16px 20px;
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.summary-card__value {
  font-size: 28px;
  line-height: 36px;
  font-weight: 600;
  font-variant-numeric: tabular-nums;
}

.chart-grid {
  display: grid;
  grid-template-columns: minmax(0, 3fr) minmax(0, 2fr);
  gap: 16px;
}

.table-card {
  padding: 16px 20px;
  overflow: hidden;
}

.reconcile {
  margin-top: -8px;
}

@media (max-width: 1023px) {
  .chart-grid {
    grid-template-columns: minmax(0, 1fr);
  }
}

@media (max-width: 767px) {
  .summary-grid {
    grid-template-columns: minmax(0, 1fr);
    gap: 12px;
  }
}
</style>
