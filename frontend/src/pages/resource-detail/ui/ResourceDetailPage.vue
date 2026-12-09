<script setup lang="ts">
import { computed, watchEffect } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { useI18n } from 'vue-i18n'

import { resourceQueries } from '@/entities/resource'
import { fileContentUrl } from '@/shared/api'
import { isRichTextBlank, normalizeLink, richTextExcerpt } from '@/shared/lib/rich-text'
import { type SeoData, useSeo } from '@/shared/lib/seo'
import { BrandButton } from '@/shared/ui/brand-button'
import { RichTextContent } from '@/shared/ui/rich-text-content'

const props = defineProps<{
  /** Id from the `/resources/:resourceId` route param; link resources redirect to their URL. */
  resourceId: string
}>()

const { t } = useI18n()

const { data: resource, isLoading } = useQuery(() => resourceQueries.detail(props.resourceId))
const notFound = computed(() => !isLoading.value && resource.value === null)

const redirectUrl = computed(() => normalizeLink(resource.value?.url ?? '', false))
const posterUrl = computed(() => fileContentUrl(resource.value?.thumbnailId))
const hasDescription = computed(() => !isRichTextBlank(resource.value?.description))

const seo = computed<SeoData | undefined>(() => {
  if (notFound.value) return { title: t('pages.resourceDetail.seoNotFound'), noindex: true }
  const current = resource.value
  if (!current) return undefined
  if (redirectUrl.value) return { title: current.title, noindex: true }
  const description = richTextExcerpt(current.description) || current.subtitle
  return {
    title: current.title,
    description: description || undefined,
    image: posterUrl.value || undefined,
    type: 'article',
  }
})

useSeo(seo)

watchEffect(() => {
  if (redirectUrl.value) window.location.replace(redirectUrl.value)
})
</script>

<template>
  <div>
    <section class="detail-back">
      <div class="ca-container--narrow">
        <BrandButton variant="back" :to="{ name: 'resources' }" data-testid="resource-detail-back">
          {{ $t('pages.resourceDetail.back') }}
        </BrandButton>
      </div>
    </section>

    <p v-if="isLoading" class="detail-state ca-container--narrow">{{ $t('common.loading') }}</p>

    <p
      v-else-if="!resource"
      class="detail-state ca-container--narrow"
      data-testid="resource-detail-not-found"
    >
      {{ $t('pages.resourceDetail.notFound') }}
    </p>

    <p v-else-if="redirectUrl" class="detail-state ca-container--narrow">
      {{ $t('pages.resourceDetail.redirecting') }}
    </p>

    <template v-else>
      <article class="detail ca-container--narrow" data-testid="resource-detail-article">
        <h1 class="detail__title" data-testid="resource-detail-title">{{ resource.title }}</h1>
        <p v-if="resource.subtitle" class="detail__subtitle" data-testid="resource-detail-subtitle">
          {{ resource.subtitle }}
        </p>

        <img
          v-if="posterUrl"
          :src="posterUrl"
          :alt="resource.title"
          class="detail__poster"
          data-testid="resource-detail-poster"
        />

        <RichTextContent
          v-if="hasDescription"
          :content="resource.description"
          class="detail__body"
          data-testid="resource-detail-body"
        />
        <p v-else class="detail__body detail__body--muted">
          {{ $t('pages.resourceDetail.noDescription') }}
        </p>
      </article>
    </template>
  </div>
</template>

<style scoped>
.detail-back {
  padding: 36px var(--ca-gutter) 0;
}

.detail-state {
  padding: 40px var(--ca-gutter);
  color: var(--ca-text-dim);
  font-variant-numeric: tabular-nums;
}

.detail {
  padding: 24px var(--ca-gutter) 80px;
}

.detail__title {
  font-family: var(--ca-font-display);
  font-weight: 700;
  font-size: clamp(26px, 5.6vw, 42px);
  line-height: 1.08;
  letter-spacing: -0.03em;
  color: var(--ca-text-bright);
  margin-top: 10px;
}

.detail__subtitle {
  font-family: var(--ca-font-display);
  font-size: 21px;
  margin-top: 10px;
  color: var(--ca-text-muted);
}

.detail__poster {
  width: 100%;
  height: auto;
  border-radius: var(--ca-radius-lg);
  border: 1px solid var(--ca-border);
  margin: 28px 0;
  display: block;
}

.detail__body {
  margin-top: 20px;
  font-size: 16.5px;
  line-height: 1.7;
  color: var(--ca-text-muted);
  white-space: pre-line;
}

.detail__body--muted {
  color: var(--ca-text-dim);
  font-style: italic;
}
</style>
