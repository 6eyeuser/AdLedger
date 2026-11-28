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
import {
  formatCurrency,
  formatNumber,
  formatPercent,
  formatRatio,
  titleCase,
} from '../lib/format'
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
  const spec = ok.value?.spec
  const metric = spec?.metrics[0]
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
  if (spec.dimension === 'device' && ['spend', 'revenue', 'conversions', 'clicks', 'impressions'].includes(spec.metrics[0] ?? '')) {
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
      <el-tag v-if="parserMode === 'llm'" size="small" type="primary" effect="light" round>AI</el-tag>
      <el-tag v-else size="small" effect="plain" round>Rules parser</el-tag>
    </template>
  </PageHeader>

  <el-alert
    type="info"
    :closable="false"
    show-icon
    title="Demo data — the assistant connects in M7"
    description="Questions below are answered by the M1 mock rules parser over the fixture set."
  />

  <StateBlock
    v-if="!auth.can.assistant"
    variant="permission"
    title="Assistant is for Admin and Analyst"
    message="Your role can read reports but cannot run assistant queries."
  />

  <template v-else>
    <div class="al-card ask-card">
      <label class="al-body ask-card__label" for="assistant-question">Your question</label>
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
      <p v-if="result.status === 'ok'" class="interpretation al-body">
        {{ result.interpretation }}
      </p>

      <StateBlock
        v-else
        :variant="result.status === 'clarify' ? 'empty' : 'permission'"
        :title="result.status === 'clarify' ? 'Needs one more detail' : 'Not supported'"
        :message="result.message"
      />

      <template v-if="result.status === 'ok'">
        <ChartCard title="Result" :subtitle="titleCase(result.spec.dimension) + ' · ' + result.spec.metrics.join(', ')">
          <BaseChart :option="chart" :summary="chartSummary" :height="280" :empty="result.rows.length === 0" />
        </ChartCard>

        <div class="al-card table-card">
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

    <div v-else class="al-card result-card">
      <StateBlock
        variant="empty"
        title="Ask a question to begin"
        message="Reports are limited to this tenant, 1 to 5 metrics, campaign, publisher, date or device, and 50 rows."
      />
    </div>
  </template>
</template>

<style scoped>
.ask-card {
  padding: 16px 20px;
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.ask-card__label {
  font-weight: 500;
}

.ask-card__row {
  display: flex;
  gap: 8px;
}

.chips {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.chip {
  padding: 6px 12px;
  border: 1px solid var(--al-border);
  border-radius: 999px;
  background: var(--al-surface);
  color: var(--al-muted);
  font-size: 13px;
  cursor: pointer;
  transition: border-color var(--al-motion), color var(--al-motion), background-color var(--al-motion);
}

.chip:hover {
  border-color: var(--al-primary);
  color: var(--al-primary);
  background: var(--al-tint);
}

.interpretation {
  color: var(--al-text);
  font-weight: 500;
}

.result-card {
  padding: 8px 20px;
}

.table-card {
  padding: 8px 12px 12px;
  overflow: hidden;
}

@media (max-width: 767px) {
  .ask-card__row {
    flex-direction: column;
  }
}
</style>
