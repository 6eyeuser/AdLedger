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

const explanation = computed(() => MODELS.find((m) => m.value === shop.model)?.rule ?? '')

function select(model: AttributionModel): void {
  if (shop.model === model) return
  shop.setModel(model)
  void load()
}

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
    horizontal: (data.value?.channels.length ?? 0) > 4,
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
      <span class="model-pill">{{ MODELS.find((m) => m.value === shop.model)?.label }}</span>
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

  <div class="model-layout">
    <aside class="models" aria-label="Attribution model">
      <p class="models__label">Models</p>
      <button
        v-for="option in MODELS"
        :key="option.value"
        type="button"
        class="model-card glass-card"
        :class="{ 'model-card--active': shop.model === option.value, 'glass-active': shop.model === option.value }"
        :aria-pressed="shop.model === option.value"
        @click="select(option.value)"
      >
        <HeatSurface :label="option.label" :active="shop.model === option.value" colors="Neon" shape="Asterisk" />
        <span class="model-card__head">
          <span class="model-card__name">{{ option.label }}</span>
          <span class="model-card__arrow" aria-hidden="true">→</span>
        </span>
        <span class="model-card__rule">{{ option.rule }}</span>
      </button>
      <p class="models__hint">Credit is recomputed for the selected range only.</p>
    </aside>

    <section class="detail" aria-label="Attribution results">
      <div class="detail__intro">
        <h2 class="detail__title">{{ MODELS.find((m) => m.value === shop.model)?.label }}</h2>
        <p class="detail__rule">{{ explanation }}</p>
        <p v-if="shop.model === 'shapley'" class="detail__note">
          Shapley is order-independent: a channel set earns the same credit whichever order the touches happened in.
        </p>
        <p v-if="data?.fallback" class="detail__fallback">
          Every Shapley share was zero, so this report fell back to linear attribution.
        </p>
      </div>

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
            <p class="summary-card__label">Attributed conversions</p>
            <p class="summary-card__value">{{ formatNumber(data.totalConversions) }}</p>
          </div>
          <div class="al-card summary-card">
            <p class="summary-card__label">Attributed value</p>
            <p class="summary-card__value">{{ formatCurrency(data.totalValue) }}</p>
          </div>
          <div class="al-card summary-card summary-card--muted">
            <p class="summary-card__label">Unattributed conversions</p>
            <p class="summary-card__value">{{ formatNumber(data.unattributed) }}</p>
            <p class="summary-card__hint">No touch in the previous 30 days</p>
          </div>
        </section>

        <ChartCard
          title="Conversions by channel"
          :subtitle="formatDate(filters.from) + ' – ' + formatDate(filters.to)"
        >
          <BaseChart :option="channelBar" :summary="channelBarSummary" :height="300" :empty="data.channels.length === 0" />
        </ChartCard>

        <div class="split">
          <ChartCard title="Channel share" subtitle="Attributed conversions">
            <BaseChart
              :option="channelDonut"
              :summary="channelDonutSummary"
              :height="280"
              :empty="data.channels.length === 0"
            />
          </ChartCard>

          <div class="al-card table-card">
            <header class="table-card__header">
              <h2 class="table-card__title">Channel detail</h2>
              <span class="table-card__meta">{{ data.channels.length }} channels</span>
            </header>
            <DataTable :columns="columns" :rows="rows" caption="Attribution by channel" row-key="channel" />
          </div>
        </div>

        <p class="reconcile">
          Journey conversions are measured separately from ad metrics, so these totals are not reconciled with the
          Overview.
        </p>

        <ChartCard title="Touches per converting journey" subtitle="How many touches a converting visitor had">
          <BaseChart
            :option="touchOption"
            :summary="touchSummary"
            :height="240"
            :empty="data.touchHistogram.length === 0"
          />
        </ChartCard>
      </template>
    </section>
  </div>
</template>

<style scoped>
.model-pill {
  font-size: 11px;
  font-weight: 600;
  color: var(--al-accent);
  background: var(--al-accent-soft);
  border: 1px solid rgba(51, 153, 255, 0.3);
  padding: 4px 10px;
  border-radius: 999px;
}

.model-layout {
  display: grid;
  grid-template-columns: 274px minmax(0, 1fr);
  gap: 12px;
  align-items: stretch;
}

.models {
  display: flex;
  flex-direction: column;
  gap: 7px;
  position: sticky;
  top: calc(var(--al-topbar-height) + 14px);
}

.models__label {
  font-size: 10px;
  font-weight: 700;
  letter-spacing: 0.12em;
  text-transform: uppercase;
  color: #55606e;
  padding: 0 2px 2px;
}

.models__hint {
  font-size: 10.5px;
  line-height: 15px;
  color: var(--al-muted-dim);
  padding: 4px 2px 0;
}

.model-card {
  position: relative;
  display: flex;
  flex-direction: column;
  gap: 5px;
  text-align: left;
  padding: 11px 12px;
  overflow: hidden;
  border-radius: 10px;
  border: 1px solid rgba(194, 224, 255, 0.10);
  background: linear-gradient(155deg, rgba(22, 29, 41, 0.72) 0%, rgba(13, 17, 24, 0.64) 100%);
  -webkit-backdrop-filter: blur(10px) saturate(135%);
  backdrop-filter: blur(10px) saturate(135%);
  box-shadow:
    inset 0 1px 0 rgba(255, 255, 255, 0.08),
    0 8px 24px rgba(0, 0, 0, 0.35);
  color: var(--al-muted);
  cursor: pointer;
  transition: border-color var(--al-motion), transform var(--al-motion), box-shadow var(--al-motion);
}

.model-card::before {
  content: '';
  position: absolute;
  inset: 0;
  pointer-events: none;
  background: radial-gradient(
    320px circle at var(--mx, 50%) var(--my, 50%),
    rgba(51, 153, 255, 0.11),
    rgba(255, 255, 255, 0.03) 45%,
    transparent 75%
  );
  opacity: 0;
  transition: opacity 180ms ease;
  z-index: 0;
}

.model-card:hover::before {
  opacity: 1;
}

.model-card:hover {
  border-color: rgba(51, 153, 255, 0.38);
  transform: translateY(-1px);
  box-shadow:
    inset 0 1px 0 rgba(255, 255, 255, 0.10),
    0 12px 32px rgba(0, 0, 0, 0.4);
}

.model-card--active {
  background: rgba(51, 153, 255, 0.14) linear-gradient(180deg, rgba(51, 153, 255, 0.1) 0%, rgba(51, 153, 255, 0.03) 100%);
  border-color: var(--al-accent);
  box-shadow:
    inset 0 1px 0 rgba(255, 255, 255, 0.10),
    0 0 0 1px rgba(51, 153, 255, 0.4),
    0 0 22px rgba(51, 153, 255, 0.16);
}

.model-card--active::before {
  opacity: 0;
}

.model-card > * {
  position: relative;
  z-index: 1;
}

.model-card--active {
  background: linear-gradient(180deg, rgba(51, 153, 255, 0.1) 0%, rgba(51, 153, 255, 0.03) 100%);
  border-color: var(--al-accent);
  box-shadow: var(--al-glow);
}

.model-card__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}

.model-card__name {
  font-size: 12.5px;
  font-weight: 600;
  color: var(--al-text);
}

.model-card--active .model-card__name {
  color: var(--al-accent);
}

.model-card__arrow {
  color: #3f4a57;
  font-size: 12px;
}

.model-card--active .model-card__arrow {
  color: var(--al-accent);
}

.model-card__rule {
  font-size: 10.5px;
  line-height: 15px;
  color: var(--al-muted-dim);
}

.detail {
  display: flex;
  flex-direction: column;
  gap: 12px;
  min-width: 0;
}

.detail__intro {
  padding: 2px 2px 0;
}

.detail__title {
  font-size: 15px;
  line-height: 21px;
  font-weight: 650;
  letter-spacing: -0.015em;
  color: var(--al-text);
}

.detail__rule {
  margin-top: 3px;
  font-size: 12px;
  line-height: 18px;
  color: var(--al-muted);
}

.detail__note {
  margin-top: 4px;
  font-size: 11px;
  color: var(--al-muted-dim);
}

.detail__fallback {
  margin-top: 6px;
  font-size: 11.5px;
  color: var(--al-warning);
}

.summary-grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 12px;
}

.summary-card {
  padding: 13px 15px;
  display: flex;
  flex-direction: column;
  gap: 3px;
}

.summary-card__label {
  font-size: 10px;
  font-weight: 600;
  letter-spacing: 0.07em;
  text-transform: uppercase;
  color: var(--al-muted-dim);
}

.summary-card__value {
  font-size: 24px;
  line-height: 30px;
  font-weight: 650;
  font-variant-numeric: tabular-nums;
  letter-spacing: -0.02em;
  color: var(--al-text);
}

.summary-card__hint {
  font-size: 10.5px;
  color: var(--al-muted-dim);
}

.split {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 1.25fr);
  gap: 12px;
  align-items: stretch;
}

.table-card {
  display: flex;
  flex-direction: column;
  gap: 8px;
  min-width: 0;
}

.table-card__header {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 10px;
  padding: 0 4px;
}

.table-card__title {
  font-size: 13px;
  font-weight: 600;
  color: var(--al-text);
}

.table-card__meta {
  font-size: 10.5px;
  color: var(--al-muted-dim);
  font-variant-numeric: tabular-nums;
}

.reconcile {
  font-size: 10.5px;
  line-height: 15px;
  color: var(--al-muted-dim);
  padding: 0 2px;
}

@media (max-width: 1100px) {
  .model-layout {
    grid-template-columns: minmax(0, 1fr);
  }

  .models {
    position: static;
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .models__label,
  .models__hint {
    grid-column: 1 / -1;
  }
}

@media (max-width: 900px) {
  .split {
    grid-template-columns: minmax(0, 1fr);
  }
}

@media (max-width: 767px) {
  .models {
    grid-template-columns: minmax(0, 1fr);
  }

  .summary-grid {
    grid-template-columns: minmax(0, 1fr);
  }
}
</style>
