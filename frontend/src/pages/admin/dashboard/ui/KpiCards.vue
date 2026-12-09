<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'

import { formatNumber, formatSignedPercent } from '@/shared/lib/number'
import { AppIcon } from '@/shared/ui/app-icon'

import type { DashboardKpi } from '../model/types'

const { t } = useI18n()

const props = defineProps<{
  /**
   * KPIs from the analytics response, matched to the fixed tiles by `key`; missing keys render as
   * zero. The trend badge compares `inRange` with `previousRange` and is hidden when that is zero.
   */
  kpis: readonly DashboardKpi[]
}>()

interface TileMeta {
  key: string
  label: string
  icon: string
}

const TREND_ICONS: Record<string, string> = {
  up: 'arrow-up-right',
  down: 'arrow-down-right',
  flat: 'minus',
}

const TILES: readonly TileMeta[] = [
  {
    key: 'users',
    label: t('pages.admin.dashboard.kpi.users'),
    icon: 'users',
  },
  {
    key: 'members',
    label: t('pages.admin.dashboard.kpi.members'),
    icon: 'id-card',
  },
  {
    key: 'inscriptions',
    label: t('pages.admin.dashboard.kpi.inscriptions'),
    icon: 'check-square',
  },
  {
    key: 'events',
    label: t('pages.admin.dashboard.kpi.events'),
    icon: 'calendar',
  },
  {
    key: 'activities',
    label: t('pages.admin.dashboard.kpi.activities'),
    icon: 'clock',
  },
  {
    key: 'resources',
    label: t('pages.admin.dashboard.kpi.resources'),
    icon: 'book',
  },
  {
    key: 'news',
    label: t('pages.admin.dashboard.kpi.news'),
    icon: 'megaphone',
  },
  {
    key: 'partners',
    label: t('pages.admin.dashboard.kpi.partners'),
    icon: 'building',
  },
]

const tiles = computed(() => {
  const byKey = new Map(props.kpis.map((kpi) => [kpi.key, kpi]))
  return TILES.map((meta) => {
    const kpi = byKey.get(meta.key)
    const total = kpi?.total ?? 0
    const inRange = kpi?.inRange ?? 0
    const previous = kpi?.previousRange ?? 0
    const trend = inRange === previous ? 'flat' : inRange > previous ? 'up' : 'down'
    const percent = previous > 0 ? ((inRange - previous) / previous) * 100 : null
    return {
      ...meta,
      total,
      inRange,
      trend,
      trendIcon: TREND_ICONS[trend] ?? 'minus',
      percent,
    }
  })
})
</script>

<template>
  <div class="kpi-grid">
    <article v-for="tile in tiles" :key="tile.key" class="kpi-card" data-testid="kpi-card">
      <div class="kpi-card__top">
        <span class="kpi-card__icon"><AppIcon :name="tile.icon" /></span>
        <span
          v-if="tile.percent !== null"
          class="kpi-card__delta"
          :class="`kpi-card__delta--${tile.trend}`"
        >
          <AppIcon :name="tile.trendIcon" />
          {{ formatSignedPercent(tile.percent) }}
        </span>
      </div>
      <div class="kpi-card__value">{{ formatNumber(tile.total) }}</div>
      <div class="kpi-card__label" data-testid="kpi-card-label">{{ tile.label }}</div>
      <div class="kpi-card__foot" data-testid="kpi-card-period">
        {{
          tile.inRange > 0
            ? $t('pages.admin.dashboard.kpi.inRange', { n: formatNumber(tile.inRange) })
            : $t('pages.admin.dashboard.kpi.noNew')
        }}
      </div>
    </article>
  </div>
</template>

<style scoped>
.kpi-grid {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 1px;
  overflow: hidden;
  border: 1px solid var(--ca-border);
  border-radius: var(--ca-radius-lg);
  background: var(--ca-border);
}

@media (max-width: 1024px) {
  .kpi-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}

@media (max-width: 420px) {
  .kpi-grid {
    grid-template-columns: minmax(0, 1fr);
  }
}

.kpi-card {
  background: var(--ca-surface);
  padding: 20px 22px;
}

.kpi-card__top {
  display: flex;
  align-items: center;
  justify-content: space-between;
}

.kpi-card__icon {
  display: inline-flex;
  align-items: center;
  color: var(--ca-text-dim);
  font-size: 18px;
}

.kpi-card__delta {
  display: inline-flex;
  align-items: center;
  gap: 3px;
  font-size: 12px;
  font-weight: 600;
  font-variant-numeric: tabular-nums;
  padding: 2px 8px;
  border-radius: var(--ca-radius-pill);
}

.kpi-card__delta--up {
  color: var(--ca-success-ink);
  background: var(--ca-success-soft);
}

.kpi-card__delta--down {
  color: var(--ca-danger-ink);
  background: var(--ca-danger-soft);
}

.kpi-card__delta--flat {
  color: var(--ca-action-yellow);
  background: var(--ca-warning-soft);
}

.kpi-card__value {
  margin-top: 14px;
  font-family: var(--ca-font-display);
  font-weight: 750;
  font-size: 32px;
  line-height: 1;
  font-variant-numeric: tabular-nums;
  letter-spacing: -0.02em;
  color: var(--ca-text-bright);
}

.kpi-card__label {
  margin-top: 6px;
  font-size: 14px;
  font-weight: 600;
  color: var(--ca-text);
}

.kpi-card__foot {
  margin-top: 10px;
  font-size: 12px;
  color: var(--ca-text-dim);
}
</style>
