<script setup lang="ts">
import { computed } from 'vue'
import type { RouteLocationRaw } from 'vue-router'

import { BrandButton } from '@/shared/ui/brand-button'
import { ColorTag } from '@/shared/ui/color-tag'
import { fileContentUrl } from '@/shared/api'

interface FeaturedTag {
  readonly id: string
  readonly name: string
  readonly color: string
}

interface FeaturedMetaItem {
  readonly label: string
  readonly value: string
}

const props = defineProps<{
  /** Short highlight pill shown above the title. */
  badge: string
  /** Main heading; also the poster image's alt text. */
  title: string
  /** Line under the title, such as a slogan; hidden when empty. */
  subtitle: string
  /** Stored file id of the poster; an empty id leaves the poster area blank. */
  thumbnailId: string
  /** Route opened by the call-to-action button. */
  to: RouteLocationRaw
  /** Text of the call-to-action button. */
  ctaLabel: string
  /** Colored category tags; the row is hidden when the list is empty. */
  tags: readonly FeaturedTag[]
  /** Label/value pairs such as date or place; `label` must be unique because it is the list key. */
  meta: readonly FeaturedMetaItem[]
}>()

const posterUrl = computed(() => fileContentUrl(props.thumbnailId))
</script>

<template>
  <div class="featured" data-testid="featured-card">
    <div class="featured__grid">
      <div class="featured__media">
        <img v-if="posterUrl" :src="posterUrl" alt="" class="featured__glow" />
        <div class="featured__poster">
          <img
            v-if="posterUrl"
            :src="posterUrl"
            :alt="title"
            class="featured__poster-img"
            data-testid="featured-card-poster"
          />
        </div>
      </div>

      <div class="featured__body">
        <span class="featured__badge">{{ badge }}</span>

        <h2 class="featured__title" data-testid="featured-card-title">{{ title }}</h2>
        <div v-if="subtitle" class="featured__slogan">{{ subtitle }}</div>

        <div v-if="tags.length" class="featured__cats">
          <ColorTag v-for="tag in tags" :key="tag.id" :value="tag.name" :color="tag.color" />
        </div>

        <div v-if="meta.length" class="featured__meta">
          <div v-for="item in meta" :key="item.label" class="featured__meta-item">
            <span class="featured__meta-label">{{ item.label }}</span>
            <span class="featured__meta-value">{{ item.value }}</span>
          </div>
        </div>

        <BrandButton
          :to="to"
          variant="light"
          class="featured__cta"
          data-testid="featured-card-cta"
          >{{ ctaLabel }}</BrandButton
        >
      </div>
    </div>
  </div>
</template>

<style scoped>
.featured {
  position: relative;
}

.featured__grid {
  display: grid;
  grid-template-columns: minmax(0, 1.15fr) minmax(0, 1fr);
  align-items: center;
  gap: 48px;
}

.featured__body {
  padding-block: 8px;
}

.featured__badge {
  display: inline-flex;
  align-items: center;
  gap: 10px;
  margin-bottom: 16px;
  font-size: 14px;
  font-weight: 650;
  color: var(--ca-primary-ink);
}

.featured__badge::before {
  content: '';
  width: 22px;
  height: 4px;
  border-radius: var(--ca-radius-pill);
  background: var(--ca-primary);
}

.featured__title {
  font-family: var(--ca-font-display);
  font-weight: 800;
  font-size: clamp(26px, 3.4vw, 40px);
  line-height: 1.08;
  letter-spacing: -0.025em;
  color: var(--ca-text-bright);
}

.featured__slogan {
  margin-top: 12px;
  font-size: 18px;
  line-height: 1.55;
  color: var(--ca-text-muted);
}

.featured__cats {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  margin-top: 18px;
}

.featured__meta {
  display: flex;
  gap: 32px;
  margin-top: 24px;
  flex-wrap: wrap;
}

.featured__meta-item {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.featured__meta-label {
  font-size: 13px;
  color: var(--ca-text-dim);
}

.featured__meta-value {
  font-weight: 600;
  color: var(--ca-text-bright);
}

.featured__cta {
  margin-top: 28px;
}

.featured__media {
  position: relative;
}

.featured__glow {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  object-fit: cover;
  border-radius: var(--ca-radius-lg);
  transform: translateY(6%) scale(0.94);
  filter: blur(36px) saturate(1.4);
  opacity: 0.45;
  pointer-events: none;
}

.featured__poster {
  position: relative;
  aspect-ratio: 16 / 10;
  overflow: hidden;
  border-radius: var(--ca-radius-lg);
  background: var(--ca-bg-deep);
}

.featured__poster-img {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
}

@media (max-width: 1024px) {
  .featured__grid {
    grid-template-columns: 1fr;
    gap: 24px;
  }
}
</style>
