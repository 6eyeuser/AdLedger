<script setup lang="ts">
import { computed, ref } from 'vue'
import PageHeader from '../components/PageHeader.vue'
import ChartCard from '../components/ChartCard.vue'
import BaseChart from '../components/BaseChart.vue'
import DataTable, { type Column } from '../components/DataTable.vue'
import StateBlock from '../components/StateBlock.vue'
import { useAssistantStore } from '../stores/assistant'
import { useAuthStore } from '../stores/auth'
import { toErrorState } from '../lib/errors'
import { formatCurrency, formatNumber, formatPercent, formatRatio, titleCase } from '../lib/format'
import { CHART_COLORS, barOptions, donutOptions, lineOptions } from '../lib/chartOptions'
import type { AssistantMetric, AssistantOk } from '../api/types'

const assistant = useAssistantStore()
const auth = useAuthStore()
const question = ref('')
const parserMode = import.meta.env.VITE_PARSER ?? 'rules'

const examples = [
  'Top 5 campaigns by spend in the last 30 days',
  'Daily revenue for the last 14 days',
  'Spend by publisher this month',
  'Which device drove the most conversions?',
]

const result = computed(() => assistant.result)
const ok = computed(() => (result.value?.status === 'ok' ? (result.value as AssistantOk) : null))
const errorState = computed(() => (assistant.error ? toErrorState(assistant.error) : null))

function formatMetric(metric: AssistantMetric | undefined, value: number): string {
  switch (metric) {
    case 'spend':
    case 'revenue':
    case 'cpc':
    case 'cpa':
      return formatCurrency(value)
    case 'ctr':
      return formatPercent(value)
    case 'roas':
      return formatRatio(value)
    default:
      return formatNumber(value)
  }
}

const tableColumns = computed<Column[]>(() => {
  const labels = ok.value?.columns ?? ['Dimension', 'Value']
  return [
    { key: 'label', label: labels[0] ?? 'Dimension' },
    { key: 'value', label: labels[1] ?? 'Value', align: 'right' },
  ]
})

const tableRows = computed(() => {
  const metric = ok.value?.spec?.metrics[0]
  return (ok.value?.rows ?? []).map((row, index) => ({
    id: index,
    label: String(row[0] ?? ''),
    value: formatMetric(metric, Number(row[1] ?? 0)),
  }))
})

const chartKind = computed(() => {
  const spec = ok.value?.spec
  if (!spec) return 'bar'
  if (spec.dimension === 'date') return 'line'
  if (
    spec.dimension === 'device' &&
    ['spend', 'revenue', 'conversions', 'clicks', 'impressions'].includes(spec.metrics[0] ?? '')
  ) {
    return 'donut'
  }
  return 'bar'
})

const chart = computed(() => {
  const spec = ok.value?.spec
  const rows = ok.value?.rows ?? []
  const labels = rows.map((row) => String(row[0] ?? ''))
  const values = rows.map((row) => Number(row[1] ?? 0))
  const metric = spec?.metrics[0] ?? 'spend'
  const currency = ['spend', 'revenue', 'cpc', 'cpa'].includes(metric)
  if (chartKind.value === 'line') {
    return lineOptions({
      categories: labels,
      currency,
      series: [{ name: metric, values, color: CHART_COLORS[0], area: true }],
    })
  }
  if (chartKind.value === 'donut') {
    return donutOptions({ items: labels.map((label, index) => ({ label, value: values[index] ?? 0 })), currency })
  }
  return barOptions({
    categories: labels,
    horizontal: labels.length > 6,
    currency,
    series: [{ name: metric, values, color: CHART_COLORS[0] }],
  })
})

const chartSummary = computed(() => {
  const spec = ok.value?.spec
  const rows = ok.value?.rows ?? []
  if (!spec) return 'No result'
  const metric = spec.metrics[0] ?? 'spend'
  const parts = rows.slice(0, 5).map((row) => `${row[0]}: ${formatMetric(metric, Number(row[1] ?? 0))}`)
  return `${spec.dimension} by ${metric}, ${rows.length} rows. ${parts.join(', ')}.`
})

const metaBadges = computed(() => {
  const spec = ok.value?.spec
  if (!spec) return []
  return [
    `Intent · ${titleCase(spec.dimension)}`,
    `Metric · ${spec.metrics.join(', ')}`,
    `${ok.value?.rows.length ?? 0} rows`,
  ]
})

async function ask(text?: string): Promise<void> {
  const value = (text ?? question.value).trim()
  if (!value) return
  question.value = value
  await assistant.ask(value)
}

function useExample(example: string): void {
  void ask(example)
}
</script>

<template>
  <PageHeader title="Assistant" subtitle="Plain-English questions over your own tenant">
    <template #actions>
      <span class="mode-pill" :class="{ 'mode-pill--ai': parserMode === 'llm' }">
        {{ parserMode === 'llm' ? 'AI parser' : 'Rules parser' }}
      </span>
    </template>
  </PageHeader>

  <StateBlock
    v-if="!auth.can.assistant"
    variant="permission"
    title="Assistant is for Admin and Analyst"
    message="Your role can read reports but cannot run assistant queries."
  />

  <template v-else>
    <div class="al-card ask-card">
      <label class="ask-card__label" for="assistant-question">Your question</label>
      <div class="ask-card__row">
        <el-input
          id="assistant-question"
          v-model="question"
          size="large"
          placeholder="e.g. Top 5 campaigns by spend in the last 30 days"
          @keyup.enter="ask()"
        />
        <el-button type="primary" size="large" :loading="assistant.loading" @click="ask()">Ask</el-button>
      </div>
      <div class="chips">
        <button
          v-for="example in examples"
          :key="example"
          type="button"
          class="chip"
          @click="useExample(example)"
        >
          {{ example }}
        </button>
      </div>
    </div>

    <StateBlock
      v-if="errorState"
      variant="error"
      :title="errorState.title"
      :message="errorState.message"
      :trace-id="errorState.traceId"
      @retry="ask()"
    />

    <div v-else-if="assistant.loading" class="al-card result-card">
      <StateBlock variant="loading" />
    </div>

    <template v-else-if="result">
      <div v-if="result.status === 'ok'" class="answer-head">
        <p class="answer-head__text">{{ result.interpretation }}</p>
        <div class="answer-head__badges">
          <span v-for="badge in metaBadges" :key="badge" class="meta-badge">{{ badge }}</span>
        </div>
      </div>

      <StateBlock
        v-else
        :variant="result.status === 'clarify' ? 'empty' : 'permission'"
        :title="result.status === 'clarify' ? 'Needs one more detail' : 'Not supported'"
        :message="result.message"
      />

      <template v-if="result.status === 'ok'">
        <ChartCard
          title="Result"
          :subtitle="titleCase(result.spec.dimension) + ' · ' + result.spec.metrics.join(', ')"
        >
          <BaseChart :option="chart" :summary="chartSummary" :height="280" :empty="result.rows.length === 0" />
        </ChartCard>

        <div class="al-card table-card">
          <header class="table-card__header">
            <h2 class="table-card__title">Rows</h2>
            <span class="table-card__meta">{{ result.rows.length }} returned</span>
          </header>
          <DataTable
            :columns="tableColumns"
            :rows="tableRows"
            caption="Assistant result"
            row-key="id"
            empty-text="No rows for this request"
          />
        </div>
      </template>
    </template>

    <div v-else class="al-card result-card result-card--idle">
      <StateBlock
        variant="empty"
        title="Ask a question to begin"
        message="Reports are limited to this tenant, 1 to 5 metrics, campaign, publisher, date or device, and 50 rows."
      />
    </div>
  </template>
</template>

<style scoped>
.mode-pill {
  font-size: 11px;
  font-weight: 600;
  color: var(--al-muted);
  border: 1px solid var(--al-border-strong);
  background: var(--al-surface-raised);
  padding: 4px 10px;
  border-radius: 999px;
}

.mode-pill--ai {
  color: var(--al-accent);
  background: var(--al-accent-soft);
  border-color: rgba(51, 153, 255, 0.3);
}

.ask-card {
  padding: 14px 16px;
  display: flex;
  flex-direction: column;
  gap: 10px;
  background: linear-gradient(155deg, rgba(22, 29, 41, 0.78) 0%, rgba(13, 17, 24, 0.70) 100%);
  -webkit-backdrop-filter: blur(10px) saturate(135%);
  backdrop-filter: blur(10px) saturate(135%);
  border: 1px solid rgba(194, 224, 255, 0.10);
  box-shadow:
    inset 0 1px 0 rgba(255, 255, 255, 0.08),
    0 8px 24px rgba(0, 0, 0, 0.35);
  border-radius: var(--al-radius-card);
  transition: border-color var(--al-motion), transform var(--al-motion), box-shadow var(--al-motion);
}

.ask-card::before {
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
}

.ask-card:hover::before {
  opacity: 1;
}

.ask-card:hover {
  border-color: rgba(51, 153, 255, 0.38);
  transform: translateY(-1px);
  box-shadow:
    inset 0 1px 0 rgba(255, 255, 255, 0.10),
    0 12px 32px rgba(0, 0, 0, 0.4);
}

.ask-card > * {
  position: relative;
  z-index: 1;
}

.ask-card__label {
  font-size: 10px;
  font-weight: 700;
  letter-spacing: 0.1em;
  text-transform: uppercase;
  color: var(--al-muted-dim);
}

.ask-card__row {
  display: flex;
  gap: 8px;
}

.ask-card__row :deep(.el-input__wrapper) {
  min-height: 40px;
}

.chips {
  display: flex;
  flex-wrap: wrap;
  gap: 7px;
}

.chip {
  padding: 5px 11px;
  border: 1px solid var(--al-border-solid);
  border-radius: 999px;
  background: var(--al-surface);
  color: var(--al-muted);
  font-size: 11.5px;
  cursor: pointer;
  transition: border-color var(--al-motion), color var(--al-motion), background-color var(--al-motion),
    box-shadow var(--al-motion);
}

.chip:hover {
  border-color: var(--al-accent);
  color: var(--al-accent);
  background: var(--al-accent-soft);
  box-shadow: 0 0 0 1px rgba(51, 153, 255, 0.2);
}

.answer-head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
  padding: 0 2px;
}

.answer-head__text {
  font-size: 13px;
  line-height: 19px;
  color: var(--al-text);
  font-weight: 500;
  max-width: 70ch;
}

.answer-head__badges {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
}

.meta-badge {
  font-size: 10px;
  font-weight: 600;
  letter-spacing: 0.02em;
  color: var(--al-muted-dim);
  border: 1px solid var(--al-border-solid);
  background: var(--al-surface);
  padding: 2px 8px;
  border-radius: 999px;
  font-variant-numeric: tabular-nums;
}

.result-card {
  padding: 10px 16px;
}

.result-card--idle {
  padding: 6px 16px;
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
  font-variant-numeric: tabular-nums;
}

@media (max-width: 767px) {
  .ask-card__row {
    flex-direction: column;
  }
}
</style>
