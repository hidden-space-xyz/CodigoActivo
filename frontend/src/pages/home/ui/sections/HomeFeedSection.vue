<script setup lang="ts">
import type { RouteLocationRaw } from 'vue-router'

import { BrandButton } from '@/shared/ui/brand-button'

defineProps<{
  /** Heading of the home section. */
  title: string
  /** Text of the link that opens the whole list this section previews. */
  viewAllLabel: string
  /** Route of the whole list this section previews. */
  viewAllTo: RouteLocationRaw
  /** Shows the loading text in place of the featured item and the grid. */
  loading: boolean
  /** Shortens the top padding, as the section right below the hero needs. */
  compact?: boolean
}>()
</script>

<template>
  <section class="home-section" :class="{ 'home-section--compact': compact }">
    <div class="ca-container">
      <div class="home-section__head">
        <h2 class="home-section__title">{{ title }}</h2>
        <BrandButton
          variant="link"
          class="home-section__view-all"
          :to="viewAllTo"
          data-testid="home-section-view-all"
        >
          {{ viewAllLabel }}
        </BrandButton>
      </div>

      <p v-if="loading" class="home-section__loading">{{ $t('common.loading') }}</p>
      <template v-else>
        <slot name="featured" />
        <div v-if="$slots.default" class="home-section__grid">
          <slot />
        </div>
      </template>
    </div>
  </section>
</template>

<style scoped>
.home-section {
  padding: 56px var(--ca-gutter) 24px;
}

.home-section--compact {
  padding-top: 24px;
}

.home-section__head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 8px 24px;
  margin-bottom: 28px;
  padding-bottom: 16px;
  border-bottom: 1px solid var(--ca-border);
  flex-wrap: wrap;
}

.home-section__title {
  font-family: var(--ca-font-display);
  font-size: clamp(30px, 4vw, 42px);
  font-weight: 800;
  line-height: 1.05;
  color: var(--ca-text-bright);
  letter-spacing: -0.03em;
}

.base-button--link.home-section__view-all {
  color: var(--ca-primary-ink);
  font-weight: 600;
  text-decoration: underline;
  text-decoration-thickness: 1.5px;
  text-underline-offset: 4px;
}

.base-button--link.home-section__view-all:hover {
  color: var(--ca-text-bright);
}

.home-section__grid {
  display: grid;
  grid-template-columns: repeat(3, 1fr);
  gap: 40px 28px;
  margin-top: 40px;
}

.home-section__loading {
  color: var(--ca-text-dim);
}

@media (max-width: 1024px) {
  .home-section__grid {
    grid-template-columns: repeat(2, 1fr);
  }
}

@media (max-width: 640px) {
  .home-section__grid {
    grid-template-columns: 1fr;
  }
}
</style>
