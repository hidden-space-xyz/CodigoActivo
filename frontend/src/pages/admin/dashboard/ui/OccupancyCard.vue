<script setup lang="ts">
import { computed, ref } from 'vue'

import { formatDateTime } from '@/shared/lib/date'
import { formatNumber } from '@/shared/lib/number'
import { AppIcon } from '@/shared/ui/app-icon'
import { ChartCard } from '@/shared/ui/chart'

import { seatPercent as percent } from '../lib/seats'
import type { Occupancy } from '../model/types'
import SeatMeter from './SeatMeter.vue'

const props = defineProps<{
  /**
   * Filled versus desired places, overall and per event with expandable activities. Each role
   * counts up to its desired number, so no item goes above 100%; items without a desired count show
   * no percentage.
   */
  occupancy: Occupancy
}>()

const events = computed(() => props.occupancy.events)
const overall = computed(() => percent(props.occupancy.confirmed, props.occupancy.desired))

const expanded = ref<Record<string, boolean>>({})
function toggle(id: string): void {
  expanded.value[id] = !expanded.value[id]
}
</script>

<template>
  <ChartCard
    data-testid="occupancy-card"
    :title="$t('pages.admin.dashboard.occupancy.title')"
    :subtitle="$t('pages.admin.dashboard.occupancy.subtitle')"
  >
    <i18n-t
      v-if="overall !== null"
      keypath="pages.admin.dashboard.occupancy.summary"
      tag="p"
      class="occupancy__overall"
      scope="global"
    >
      <template #overall
        ><strong>{{ overall }}%</strong></template
      >
      <template #confirmed>{{ formatNumber(occupancy.confirmed) }}</template>
      <template #desired>{{ formatNumber(occupancy.desired) }}</template>
    </i18n-t>

    <div v-if="events.length === 0" class="occupancy__empty">
      {{ $t('pages.admin.dashboard.occupancy.empty') }}
    </div>

    <ul v-else class="occupancy__list">
      <li v-for="event in events" :key="event.id" class="occupancy__event">
        <button
          type="button"
          class="occupancy__row"
          data-testid="occupancy-card-event"
          @click="toggle(event.id)"
        >
          <span class="occupancy__chevron">
            <AppIcon :name="expanded[event.id] ? 'chevron-down' : 'chevron-right'" />
          </span>
          <span class="occupancy__name" :title="event.title">{{ event.title }}</span>
          <SeatMeter :percent="percent(event.confirmed, event.desired)" />
          <span class="occupancy__pct">{{ percent(event.confirmed, event.desired) ?? '—' }}%</span>
        </button>

        <ul v-if="expanded[event.id]" class="occupancy__activities">
          <li
            v-for="activity in event.activities"
            :key="activity.id"
            class="occupancy__activity"
            data-testid="occupancy-card-activity"
          >
            <span class="occupancy__activity-info">
              <span class="occupancy__activity-name" :title="activity.title">{{
                activity.title
              }}</span>
              <span class="occupancy__activity-date">{{ formatDateTime(activity.startsAt) }}</span>
            </span>
            <SeatMeter small :percent="percent(activity.confirmed, activity.desired)" />
            <span class="occupancy__activity-pct">
              {{ percent(activity.confirmed, activity.desired) ?? '—' }}%
              <span class="occupancy__activity-plazas"
                >({{ formatNumber(activity.confirmed) }}/{{ formatNumber(activity.desired) }})</span
              >
            </span>
          </li>
        </ul>
      </li>
    </ul>
  </ChartCard>
</template>

<style scoped>
.occupancy__overall {
  font-size: 13px;
  color: var(--ca-text-muted);
  margin-bottom: 12px;
}

.occupancy__overall strong {
  color: var(--ca-text-bright);
  font-family: var(--ca-font-display);
}

.occupancy__empty {
  display: flex;
  align-items: center;
  justify-content: center;
  min-height: 120px;
  color: var(--ca-text-dim);
  font-size: 13.5px;
}

.occupancy__list {
  list-style: none;
  max-height: 340px;
  overflow-y: auto;
}

.occupancy__event {
  border-top: 1px solid var(--ca-border-soft);
}

.occupancy__event:first-child {
  border-top: none;
}

.occupancy__row {
  display: grid;
  grid-template-columns: 16px minmax(0, 1fr) 90px 46px;
  align-items: center;
  gap: 10px;
  width: 100%;
  padding: 10px 2px;
  background: transparent;
  border: none;
  cursor: pointer;
  text-align: left;
}

.occupancy__row:hover {
  background: var(--ca-surface-2);
}

.occupancy__chevron {
  display: inline-flex;
  align-items: center;
  font-size: 11px;
  color: var(--ca-text-dim);
}

.occupancy__name {
  font-size: 14px;
  color: var(--ca-text);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.occupancy__pct {
  font-variant-numeric: tabular-nums;
  font-size: 13px;
  font-weight: 600;
  color: var(--ca-text-bright);
  text-align: right;
}

.occupancy__activities {
  list-style: none;
  padding: 4px 0 10px 26px;
}

.occupancy__activity {
  display: grid;
  grid-template-columns: minmax(0, 1fr) 70px 96px;
  align-items: center;
  gap: 10px;
  padding: 5px 0;
}

.occupancy__activity-info {
  display: flex;
  flex-direction: column;
  min-width: 0;
}

.occupancy__activity-name {
  font-size: 13px;
  color: var(--ca-text-muted);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.occupancy__activity-date {
  font-size: 11.5px;
  color: var(--ca-text-dim);
}

.occupancy__activity-pct {
  font-variant-numeric: tabular-nums;
  font-size: 12.5px;
  color: var(--ca-text);
  text-align: right;
}

.occupancy__activity-plazas {
  color: var(--ca-text-dim);
}

@media (max-width: 640px) {
  .occupancy__name {
    white-space: normal;
    overflow: visible;
  }

  .occupancy__activity-name {
    white-space: normal;
    overflow: visible;
  }
}
</style>
