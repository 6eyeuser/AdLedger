<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { Download, Search } from '@element-plus/icons-vue'
import PageHeader from '../components/PageHeader.vue'
import FilterBar from '../components/FilterBar.vue'
import ChartCard from '../components/ChartCard.vue'
import BaseChart from '../components/BaseChart.vue'
import DataTable, { type Column } from '../components/DataTable.vue'
import StateBlock from '../components/StateBlock.vue'
import { useCampaignsStore } from '../stores/campaigns'
import { useAuthStore } from '../stores/auth'
import { useReportFilters } from '../composables/useReportFilters'
import { useDebouncedValue } from '../composables/useDebouncedValue'
import { toErrorState } from '../lib/errors'
import { formatCurrency, titleCase } from '../lib/format'
import { barOptions, CHART_COLORS } from '../lib/chartOptions'
import { asRows } from '../lib/rows'

const campaigns = useCampaignsStore()
const auth = useAuthStore()
const router = useRouter()
const { filters, preset, showPublisher, applyPreset, setRange, setPublisher } = useReportFilters()

const search = ref('')
const debouncedSearch = useDebouncedValue(search, 300)
const sortKey = ref('spend')
const sortDir = ref<'asc' | 'desc'>('desc')
const page = ref(1)
const pageSize = 20

const columns: Column[] = [
  { key: 'name', label: 'Campaign', sortable: true },
  { key: 'publisher', label: 'Publisher' },
  { key: 'impressions', label: 'Impressions', align: 'right', sortable: true },
  { key: 'clicks', label: 'Clicks', align: 'right', sortable: true },
  { key: 'ctr', label: 'CTR', align: 'right', sortable: true },
  { key: 'spend', label: 'Spend', align: 'right', sortable: true },
  { key: 'conversions', label: 'Conversions', align: 'right', sortable: true },
  { key: 'cpa', label: 'CPA', align: 'right', sortable: true },
  { key: 'roas', label: 'ROAS', align: 'right', sortable: true },
]

const quote = { get: () => ({ ...filters, search: debouncedSearch.value, sort: sortKey.value, dir: sortDir.value, page: page.value, pageSize }) }

function load(): Promise<void> {
  return campaigns.load(quote.get())
}

onMounted(() => {
  void load()
  void campaigns.loadTop(filters, 10)
})

watch([filters, debouncedSearch], () => {
  page.value = 1
  void load()
  void campaigns.loadTop(filters, 10)
}, { deep: true })

watch(page, () => void load())

function onSort(key: string): void {
  if (sortKey.value === key) sortDir.value = sortDir.value === 'asc' ? 'desc' : 'asc'
  else {
    sortKey.value = key
    sortDir.value = key === 'name' ? 'asc' : 'desc'
  }
  page.value = 1
  void load()
}

function openCampaign(key: string): void {
  void router.push(`/campaigns/${key}`)
}

const errorState = computed(() => (campaigns.error ? toErrorState(campaigns.error) : null))
const items = computed(() => campaigns.list?.items ?? [])
const firstLoad = computed(() => campaigns.loading && !campaigns.list)
const empty = computed(() => !!campaigns.list && campaigns.list.items.length === 0 && !campaigns.error)

const topOption = computed(() => {
  const rows = campaigns.topBySpend?.items ?? []
  return barOptions({
    categories: rows.map((row) => row.name),
    horizontal: true,
    currency: true,
    series: [{ name: 'Spend', values: rows.map((row) => row.spend), color: CHART_COLORS[0] }],
  })
})

const topSummary = computed(() => {
  const rows = campaigns.topBySpend?.items ?? []
  if (rows.length === 0) return 'No campaigns to rank'
  return `Top ${rows.length} campaigns by spend. ${rows
    .map((row) => `${row.name} ${formatCurrency(row.spend)}`)
    .join(', ')}.`
})

async function download(): Promise<void> {
  await campaigns.exportCsv({ ...filters, search: search.value, sort: sortKey.value, dir: sortDir.value })
}
</script>

<template>
  <PageHeader title="Campaigns" subtitle="Every campaign in the selected range">
    <template #actions>
      <el-button
        v-if="auth.can.exportCsv"
        :icon="Download"
        :loading="campaigns.exporting"
        @click="download"
      >
        Export CSV
      </el-button>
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

  <div class="search-row">
    <el-input
      v-model="search"
      placeholder="Search campaigns"
      clearable
      aria-label="Search campaigns"
      class="search-row__input"
    >
      <template #prefix>
        <el-icon><Search /></el-icon>
      </template>
    </el-input>
    <span class="search-row__count">{{ campaigns.list?.total ?? 0 }} campaigns</span>
  </div>

  <StateBlock v-if="firstLoad" variant="loading" />
  <StateBlock
    v-else-if="errorState"
    variant="error"
    :title="errorState.title"
    :message="errorState.message"
    :trace-id="errorState.traceId"
    @retry="load()"
  />
  <StateBlock
    v-else-if="empty"
    variant="empty"
    title="No campaigns match"
    message="Clear the search or widen the date range."
  />

  <template v-else>
    <ChartCard title="Top 10 campaigns by spend" subtitle="Selected range">
      <BaseChart
        :option="topOption"
        :summary="topSummary"
        :height="300"
        :empty="(campaigns.topBySpend?.items.length ?? 0) === 0"
      />
    </ChartCard>

    <div class="al-card table-card">
      <header class="table-card__header">
        <h2 class="table-card__title">Campaign table</h2>
        <span class="table-card__meta">Page {{ page }} · {{ pageSize }} per page</span>
      </header>
      <DataTable
        :columns="columns"
        :rows="asRows(items)"
        caption="Campaign performance"
        row-key="campaignId"
        row-clickable
        :sort-key="sortKey"
        :sort-dir="sortDir"
        @sort="onSort"
        @row-click="openCampaign"
      >
        <template #cell-name="{ row }">
          <RouterLink :to="`/campaigns/${String(row.campaignId)}`">{{ row.name }}</RouterLink>
        </template>
        <template #cell-publisher="{ value }">
          <span class="publisher-chip" :class="`publisher-chip--${String(value)}`">{{ titleCase(String(value)) }}</span>
        </template>
      </DataTable>

      <div class="table-card__footer">
        <el-pagination
          layout="prev, pager, next"
          :total="campaigns.list?.total ?? 0"
          :page-size="pageSize"
          :current-page="page"
          background
          @current-change="page = $event"
        />
      </div>
    </div>
  </template>
</template>

<style scoped>
.control-bar {
  padding: 10px 14px;
  background: linear-gradient(180deg, #131923 0%, #11161d 100%);
}

.search-row {
  display: flex;
  align-items: center;
  gap: 12px;
}

.search-row__input {
  max-width: 320px;
}

.search-row__count {
  font-size: 11px;
  color: var(--al-muted-dim);
  padding: 3px 9px;
  border-radius: 999px;
  border: 1px solid var(--al-border-solid);
  background: var(--al-surface);
  font-variant-numeric: tabular-nums;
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
  font-variant-numeric: tabular-nums;
}

.table-card__footer {
  display: flex;
  justify-content: flex-end;
  padding: 8px 4px 2px;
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

@media (max-width: 767px) {
  .search-row {
    flex-direction: column;
    align-items: flex-start;
  }

  .search-row__input {
    max-width: none;
    width: 100%;
  }
}
</style>
