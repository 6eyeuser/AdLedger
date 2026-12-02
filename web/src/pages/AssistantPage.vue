<script setup lang="ts">
import { computed, ref } from 'vue'
import PageHeader from '../components/PageHeader.vue'
import StateBlock from '../components/StateBlock.vue'
import AssistantChart from '../components/AssistantChart.vue'
import { useAssistantStore } from '../stores/assistant'
import { useAuthStore } from '../stores/auth'
import { toErrorState } from '../lib/errors'
import type { AssistantChartSpec, AssistantOk } from '../api/types'

const assistant = useAssistantStore()
const auth = useAuthStore()
const question = ref('')
const showSql = ref(false)
const parserMode = import.meta.env.VITE_PARSER ?? 'rules'

const examples = [
  'Top 5 campaigns by spend in the last 30 days',
  'Daily revenue for the last 14 days',
  'Spend by publisher this month',
  'Which device drove the most conversions?',
  'Compare spend vs revenue by publisher over the last 30 days',
  'Top 5 campaigns by ROAS',
  'Daily conversion trend',
]

const result = computed(() => assistant.result)
const ok = computed(() => (result.value?.status === 'ok' ? (result.value as AssistantOk) : null))
const errorState = computed(() => (assistant.error ? toErrorState(assistant.error) : null))

const chart = computed<AssistantChartSpec>(() => {
  const current = ok.value
  if (current?.chart) return current.chart
  const spec = current?.spec
  const columns = current?.columns ?? ['Dimension', 'Value']
  return {
    type: spec?.dimension === 'date' ? 'area' : 'bar',
    title: 'Result',
    xKey: columns[0] ?? 'Dimension',
    yKeys: columns[1] ? [columns[1]] : [],
    format: 'number',
  }
})

const provider = computed(() => ok.value?.provider ?? 'local-fallback')
const rowCount = computed(() => ok.value?.rowCount ?? ok.value?.rows.length ?? 0)
const latency = computed(() => ok.value?.latencyMs ?? 0)

function formatValue(value: unknown, format = chart.value.format, columnIndex = 1): string {
  if (value === null || value === undefined || value === '') return '—'
  if (columnIndex === 0) return String(value)
  const number = Number(value)
  if (!Number.isFinite(number)) return String(value)
  switch (format) {
    case 'currency':
      return number >= 1000
        ? `$${(number / 1000).toFixed(number >= 10000 ? 0 : 1)}k`
        : `$${number.toFixed(2)}`
    case 'percent':
      return `${Math.round(number * 100) / 100}%`
    case 'roas':
      return `${Math.round(number * 100) / 100}x`
    default:
      return number.toLocaleString('en-US', { maximumFractionDigits: 2 })
  }
}

async function ask(text?: string): Promise<void> {
  if (assistant.loading) return
  const value = (text ?? question.value).trim()
  if (!value) return
  question.value = value
  showSql.value = false
  await assistant.ask(value)
}

function useExample(example: string): void {
  void ask(example)
}

function exportCsv(): void {
  const current = ok.value
  if (!current) return
  const escape = (cell: unknown): string => {
    const text = cell === null || cell === undefined ? '' : String(cell)
    return /[",\n]/.test(text) ? `"${text.replace(/"/g, '""')}"` : text
  }
  const lines = [current.columns.map(escape).join(',')]
  for (const row of current.rows) {
    lines.push(row.map(escape).join(','))
  }
  const blob = new Blob([lines.join('\n')], { type: 'text/csv;charset=utf-8' })
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = `assistant-${new Date().toISOString().slice(0, 10)}.csv`
  link.click()
  URL.revokeObjectURL(url)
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
    <div class="al-card ask-card" v-specular>
      <label class="ask-card__label" for="assistant-question">Your question</label>
      <div class="ask-card__row">
        <el-input
          id="assistant-question"
          v-model="question"
          size="large"
          placeholder="e.g. Compare spend vs revenue by publisher over the last 30 days"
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

    <div v-else-if="assistant.loading" class="al-card answer-card answer-card--loading" aria-busy="true">
      <div class="skeleton skeleton--title" />
      <div class="skeleton skeleton--badges" />
      <div class="skeleton skeleton--chart" />
      <span class="loading-note">Asking Groq, validating the query and reading your tenant…</span>
    </div>

    <template v-else-if="result">
      <StateBlock
        v-if="result.status !== 'ok'"
        :variant="result.status === 'clarify' ? 'empty' : 'permission'"
        :title="result.status === 'clarify' ? 'Needs one more detail' : 'Not supported'"
        :message="result.message"
      />

      <article v-else class="al-card answer-card" v-specular>
        <header class="answer-head">
          <div class="answer-head__copy">
            <p class="answer-head__summary">{{ ok?.summary || ok?.interpretation }}</p>
            <p v-if="ok?.summary" class="answer-head__interp">{{ ok?.interpretation }}</p>
          </div>
          <div class="answer-head__badges">
            <span class="meta-badge" :class="{ 'meta-badge--groq': provider === 'groq' }">
              {{ provider === 'groq' ? 'Groq AI' : 'Local' }}
            </span>
            <span class="meta-badge">{{ rowCount }} rows</span>
            <span class="meta-badge">{{ latency }} ms</span>
            <button
              v-if="ok?.sql"
              type="button"
              class="sql-toggle"
              :aria-expanded="showSql"
              @click="showSql = !showSql"
            >
              {{ showSql ? 'Hide SQL' : 'View SQL' }}
            </button>
          </div>
        </header>

        <pre v-if="showSql && ok?.sql" class="sql-block"><code>{{ ok.sql }}</code></pre>

        <AssistantChart :chart="chart" :columns="ok?.columns ?? []" :rows="ok?.rows ?? []" :height="290" />

        <section class="answer-table">
          <header class="answer-table__head">
            <h2 class="answer-table__title">Result rows</h2>
            <div class="answer-table__actions">
              <span class="answer-table__meta">{{ rowCount }} returned · capped at 50</span>
              <button type="button" class="answer-table__export" @click="exportCsv">Export CSV</button>
            </div>
          </header>
          <div class="answer-table__scroll">
            <table v-if="(ok?.rows.length ?? 0) > 0">
              <caption class="al-visually-hidden">Assistant result rows</caption>
              <thead>
                <tr>
                  <th v-for="(column, index) in ok?.columns ?? []" :key="column" scope="col" :class="{ 'is-num': index > 0 }">
                    {{ column }}
                  </th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="(row, rowIndex) in ok?.rows ?? []" :key="rowIndex">
                  <td
                    v-for="(cell, cellIndex) in row"
                    :key="cellIndex"
                    :class="{ 'is-num': cellIndex > 0 }"
                  >
                    {{ formatValue(cell, chart.format, cellIndex) }}
                  </td>
                </tr>
              </tbody>
            </table>
            <p v-else class="answer-table__empty">No rows came back for this question.</p>
          </div>
        </section>
      </article>
    </template>

    <div v-else class="al-card result-card result-card--idle">
      <StateBlock
        variant="empty"
        title="Ask a question to begin"
        message="Reports are limited to this tenant. Every SQL query is read-only, capped at 50 rows and scoped by row-level security."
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
  position: relative;
  padding: 14px 16px;
  display: flex;
  flex-direction: column;
  gap: 10px;
  background: linear-gradient(155deg, rgba(22, 29, 41, 0.78) 0%, rgba(13, 17, 24, 0.7) 100%);
  -webkit-backdrop-filter: blur(10px) saturate(135%);
  backdrop-filter: blur(10px) saturate(135%);
  border: 1px solid rgba(194, 224, 255, 0.1);
  box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.08), 0 8px 24px rgba(0, 0, 0, 0.35);
  border-radius: var(--al-radius-card);
  transition: border-color var(--al-motion), box-shadow var(--al-motion);
}

.ask-card::before {
  content: '';
  position: absolute;
  inset: 0;
  pointer-events: none;
  border-radius: inherit;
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
  box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.1), 0 12px 32px rgba(0, 0, 0, 0.4);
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

.answer-card {
  position: relative;
  display: flex;
  flex-direction: column;
  gap: 14px;
  padding: 16px 18px;
  background: linear-gradient(155deg, rgba(22, 29, 41, 0.78) 0%, rgba(13, 17, 24, 0.7) 100%);
  border: 1px solid rgba(194, 224, 255, 0.1);
  box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.08), 0 10px 28px rgba(0, 0, 0, 0.36);
}

.answer-head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
}

.answer-head__copy {
  min-width: 0;
  max-width: 74ch;
}

.answer-head__summary {
  font-size: 13.5px;
  line-height: 20px;
  color: var(--al-text);
  font-weight: 550;
}

.answer-head__interp {
  margin-top: 4px;
  font-size: 11.5px;
  line-height: 17px;
  color: var(--al-muted-dim);
}

.answer-head__badges {
  display: flex;
  align-items: center;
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
  padding: 3px 8px;
  border-radius: 999px;
  font-variant-numeric: tabular-nums;
}

.meta-badge--groq {
  color: var(--al-accent);
  border-color: rgba(51, 153, 255, 0.32);
  background: var(--al-accent-soft);
}

.sql-toggle {
  font-size: 10px;
  font-weight: 600;
  color: var(--al-muted);
  border: 1px solid var(--al-border-solid);
  background: var(--al-surface);
  padding: 3px 9px;
  border-radius: 999px;
  cursor: pointer;
  transition: color var(--al-motion), border-color var(--al-motion), background-color var(--al-motion);
}

.sql-toggle:hover {
  color: var(--al-accent);
  border-color: var(--al-accent);
  background: var(--al-accent-soft);
}

.sql-block {
  margin: 0;
  padding: 12px 14px;
  border-radius: 9px;
  border: 1px solid rgba(194, 224, 255, 0.1);
  background: rgba(7, 10, 15, 0.82);
  color: #b7c6d8;
  font-family: 'JetBrains Mono', 'SFMono-Regular', ui-monospace, monospace;
  font-size: 11px;
  line-height: 17px;
  overflow-x: auto;
  white-space: pre;
}

.answer-table {
  border-top: 1px solid rgba(255, 255, 255, 0.06);
  padding-top: 12px;
}

.answer-table__head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 10px;
  flex-wrap: wrap;
  padding-bottom: 8px;
}

.answer-table__title {
  font-size: 12.5px;
  font-weight: 600;
  color: var(--al-text);
}

.answer-table__actions {
  display: flex;
  align-items: center;
  gap: 10px;
}

.answer-table__meta {
  font-size: 10.5px;
  color: var(--al-muted-dim);
  font-variant-numeric: tabular-nums;
}

.answer-table__export {
  font-size: 10.5px;
  font-weight: 600;
  color: var(--al-muted);
  border: 1px solid var(--al-border-solid);
  background: var(--al-surface);
  padding: 4px 10px;
  border-radius: 7px;
  cursor: pointer;
  transition: color var(--al-motion), border-color var(--al-motion), background-color var(--al-motion);
}

.answer-table__export:hover {
  color: var(--al-accent);
  border-color: var(--al-accent);
  background: var(--al-accent-soft);
}

.answer-table__scroll {
  max-height: 340px;
  overflow: auto;
  border: 1px solid var(--al-border-solid);
  border-radius: 10px;
}

.answer-table__scroll table {
  width: 100%;
  border-collapse: collapse;
  font-size: 11.5px;
}

.answer-table__scroll th,
.answer-table__scroll td {
  padding: 7px 11px;
  text-align: left;
  border-bottom: 1px solid rgba(255, 255, 255, 0.05);
  white-space: nowrap;
}

.answer-table__scroll th {
  position: sticky;
  top: 0;
  z-index: 1;
  background: rgba(13, 17, 24, 0.97);
  color: var(--al-muted-dim);
  font-size: 10px;
  font-weight: 600;
  letter-spacing: 0.05em;
  text-transform: uppercase;
}

.answer-table__scroll td {
  color: var(--al-muted);
}

.answer-table__scroll td:first-child {
  color: var(--al-text);
}

.answer-table__scroll .is-num {
  text-align: right;
  font-variant-numeric: tabular-nums;
}

.answer-table__empty {
  padding: 22px;
  text-align: center;
  font-size: 12px;
  color: var(--al-muted-dim);
}

.answer-card--loading {
  gap: 12px;
  padding: 18px;
}

.skeleton {
  border-radius: 8px;
  background: linear-gradient(
    100deg,
    rgba(255, 255, 255, 0.04) 20%,
    rgba(255, 255, 255, 0.09) 40%,
    rgba(255, 255, 255, 0.04) 60%
  );
  background-size: 220% 100%;
  animation: shimmer 1.25s ease-in-out infinite;
}

.skeleton--title {
  height: 18px;
  width: min(560px, 78%);
}

.skeleton--badges {
  height: 12px;
  width: 180px;
}

.skeleton--chart {
  height: 230px;
}

.loading-note {
  font-size: 11px;
  color: var(--al-muted-dim);
}

@keyframes shimmer {
  from {
    background-position: 140% 0;
  }
  to {
    background-position: -40% 0;
  }
}

.result-card {
  padding: 10px 16px;
}

.result-card--idle {
  padding: 6px 16px;
}

@media (max-width: 767px) {
  .ask-card__row {
    flex-direction: column;
  }
}

@media (prefers-reduced-motion: reduce) {
  .skeleton {
    animation: none;
  }
}
</style>
