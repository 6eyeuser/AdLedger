<script setup lang="ts">
import { computed } from 'vue'
import { RANGE_PRESETS, type RangePreset } from '../lib/dates'
import HeatSurface from './HeatSurface.vue'

const props = withDefaults(
  defineProps<{
    from: string
    to: string
    preset: RangePreset
    publisher?: '' | 'google' | 'meta'
    showPublisher?: boolean
  }>(),
  { publisher: '', showPublisher: true },
)

const emit = defineEmits<{
  'update:preset': [value: RangePreset]
  'update:range': [from: string, to: string]
  'update:publisher': [value: '' | 'google' | 'meta']
}>()

const dateValue = computed<[string, string]>(() => [props.from, props.to])

function onPreset(value: string | number | boolean | undefined): void {
  emit('update:preset', String(value) as RangePreset)
}

function onRange(value: [string, string] | null): void {
  if (value && value[0] && value[1]) emit('update:range', value[0], value[1])
}

function onPublisher(value: string): void {
  emit('update:publisher', value as '' | 'google' | 'meta')
}
</script>

<template>
  <div class="filter-bar" role="group" aria-label="Report filters">
    <HeatSurface class="filter-bar__heat" colors="Neon" shape="Asterisk">
      <el-radio-group :model-value="preset" size="small" class="filter-bar__range" @change="onPreset">
        <el-radio-button
          v-for="option in RANGE_PRESETS"
          :key="option.value"
          :label="option.value"
          :value="option.value"
        >
          {{ option.label }}
        </el-radio-button>
      </el-radio-group>
    </HeatSurface>

    <el-date-picker
      v-if="preset === 'custom'"
      :model-value="dateValue"
      type="daterange"
      size="small"
      value-format="YYYY-MM-DD"
      start-placeholder="From"
      end-placeholder="To"
      range-separator="→"
      :clearable="false"
      aria-label="Custom date range"
      @update:model-value="onRange"
    />

    <el-select
      v-if="showPublisher"
      :model-value="publisher"
      size="small"
      class="filter-bar__publisher"
      aria-label="Publisher filter"
      @update:model-value="onPublisher"
    >
      <el-option label="All publishers" value="" />
      <el-option label="Google" value="google" />
      <el-option label="Meta" value="meta" />
    </el-select>

    <span class="filter-bar__range-note">{{ from }} → {{ to }}</span>
  </div>
</template>

<style scoped>
.filter-bar {
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
}

.filter-bar__heat {
  position: relative;
  border-radius: var(--al-radius-control);
}

.filter-bar__range :deep(.el-radio-button__inner) {
  padding: 5px 13px;
  font-size: 12px;
}

.filter-bar__publisher {
  width: 160px;
}

.filter-bar__publisher :deep(.el-select__wrapper) {
  min-height: 28px;
  font-size: 12px;
}

.filter-bar__range-note {
  margin-left: auto;
  font-family: var(--al-mono);
  font-size: 11px;
  color: var(--al-muted-dim);
  font-variant-numeric: tabular-nums;
}

@media (max-width: 767px) {
  .filter-bar {
    gap: 8px;
  }

  .filter-bar__publisher {
    width: 100%;
  }

  .filter-bar__range-note {
    display: none;
  }
}
</style>
