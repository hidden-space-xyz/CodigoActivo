<script setup lang="ts">
defineProps<{
  /** Years rendered as toggle pills, in display order. */
  years: readonly string[]
  /** Year whose pill is marked pressed; a value not in `years` leaves none selected. */
  selected: string
}>()

const emit = defineEmits<{
  /** Fired with the clicked year, even if it is already selected; the parent updates `selected`. */
  select: [year: string]
}>()
</script>

<template>
  <div
    class="year-filter"
    role="group"
    :aria-label="$t('table.filterByYear')"
    data-testid="year-filter"
  >
    <button
      v-for="year in years"
      :key="year"
      type="button"
      class="year-filter__pill"
      data-testid="year-filter-pill"
      :class="{ 'year-filter__pill--active': year === selected }"
      :aria-pressed="year === selected"
      :title="$t('table.filterByYearValue', { year })"
      @click="emit('select', year)"
    >
      {{ year }}
    </button>
  </div>
</template>

<style scoped>
.year-filter {
  display: flex;
  gap: 10px;
  flex-wrap: wrap;
}

.year-filter__pill {
  font-variant-numeric: tabular-nums;
  font-size: 13px;
  font-weight: 600;
  color: var(--ca-text-muted);
  background: transparent;
  border: 1px solid var(--ca-border-strong-2);
  padding: 8px 16px;
  border-radius: var(--ca-radius-pill);
  cursor: pointer;
  transition:
    color 0.15s ease,
    background 0.15s ease,
    border-color 0.15s ease;
}

.year-filter__pill:hover:not(.year-filter__pill--active) {
  color: var(--ca-text-bright);
  border-color: var(--ca-text-muted);
}

.year-filter__pill--active {
  color: var(--ca-bg);
  background: var(--ca-text);
  border-color: var(--ca-text);
}

.year-filter__pill--active:hover {
  background: var(--ca-text-bright);
  border-color: var(--ca-text-bright);
}

@media (pointer: coarse) {
  .year-filter__pill {
    min-height: var(--ca-tap);
    padding: 8px 18px;
  }
}
</style>
