<script setup lang="ts">
import { computed } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'

import { newsQueries } from '@/entities/news-item'
import { fileContentUrl } from '@/shared/api'
import { formatDate } from '@/shared/lib/date'
import { isRichTextBlank, richTextExcerpt } from '@/shared/lib/rich-text'
import { absoluteUrl, type SeoData, useSeo } from '@/shared/lib/seo'
import { BrandButton } from '@/shared/ui/brand-button'
import { RichTextContent } from '@/shared/ui/rich-text-content'

const props = defineProps<{
  /** News item id from the `/news/:newsItemId` route param. */
  newsItemId: string
}>()

const { t } = useI18n()
const route = useRoute()
const { data: newsItem, isLoading } = useQuery(() => newsQueries.detail(props.newsItemId))
const notFound = computed(() => !isLoading.value && newsItem.value === null)

const posterUrl = computed(() => fileContentUrl(newsItem.value?.thumbnailId))
const hasDescription = computed(() => !isRichTextBlank(newsItem.value?.description))

const seo = computed<SeoData | undefined>(() => {
  if (notFound.value) return { title: t('pages.newsDetail.notFoundTitle'), noindex: true }
  const current = newsItem.value
  if (!current) return undefined
  const description = richTextExcerpt(current.description) || current.subtitle
  const jsonLd: Record<string, unknown> = {
    '@context': 'https://schema.org',
    '@type': 'NewsArticle',
    headline: current.title,
    url: absoluteUrl(route.path),
    author: { '@type': 'Organization', name: t('seo.siteName') },
    publisher: {
      '@type': 'Organization',
      name: t('seo.siteName'),
      logo: { '@type': 'ImageObject', url: absoluteUrl('/apple-touch-icon.png') },
    },
  }
  if (description) jsonLd.description = description
  if (posterUrl.value) jsonLd.image = absoluteUrl(posterUrl.value)
  jsonLd.datePublished = current.createdAt
  if (current.updatedAt) jsonLd.dateModified = current.updatedAt
  return {
    title: current.title,
    description: description || undefined,
    image: posterUrl.value || undefined,
    type: 'article',
    jsonLd,
  }
})

useSeo(seo)
</script>

<template>
  <div>
    <section class="detail-back">
      <div class="ca-container--narrow">
        <BrandButton variant="back" :to="{ name: 'news' }" data-testid="news-detail-back">
          {{ $t('pages.newsDetail.back') }}
        </BrandButton>
      </div>
    </section>

    <p v-if="isLoading" class="detail-state ca-container--narrow">{{ $t('common.loading') }}</p>

    <p
      v-else-if="!newsItem"
      class="detail-state ca-container--narrow"
      data-testid="news-detail-not-found"
    >
      {{ $t('pages.newsDetail.notFound') }}
    </p>

    <template v-else>
      <article class="detail ca-container--narrow" data-testid="news-detail-article">
        <time class="detail__date" data-testid="news-detail-date">{{
          formatDate(newsItem.createdAt)
        }}</time>
        <h1 class="detail__title" data-testid="news-detail-title">{{ newsItem.title }}</h1>
        <p v-if="newsItem.subtitle" class="detail__subtitle" data-testid="news-detail-subtitle">
          {{ newsItem.subtitle }}
        </p>

        <img
          v-if="posterUrl"
          :src="posterUrl"
          :alt="newsItem.title"
          class="detail__poster"
          data-testid="news-detail-poster"
        />

        <RichTextContent
          v-if="hasDescription"
          :content="newsItem.description"
          class="detail__body"
          data-testid="news-detail-body"
        />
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

.detail__date {
  font-variant-numeric: tabular-nums;
  font-size: 13px;
  color: var(--ca-text-faint-2);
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
</style>
