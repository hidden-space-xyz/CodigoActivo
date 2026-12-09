<script setup lang="ts">
import { computed, ref } from 'vue'

import { ResourceCard, resourcePages } from '@/entities/resource'
import { usePagedList } from '@/shared/lib/paging'
import { ActionButton } from '@/shared/ui/action-button'
import { PageHeading } from '@/shared/ui/page-heading'
import { SearchInput } from '@/shared/ui/search-input'

const search = ref('')

const {
  items: resources,
  hasMore,
  loadMore,
  isFetchingMore,
  isLoading,
} = usePagedList(() => resourcePages(search.value))

const isEmpty = computed(() => !isLoading.value && resources.value.length === 0)
</script>

<template>
  <div>
    <section class="resources-head">
      <div class="ca-container">
        <PageHeading
          :title="$t('pages.resources.title')"
          :description="$t('pages.resources.intro')"
        />
      </div>
    </section>

    <section class="resources-grid-section">
      <div class="ca-container">
        <div class="resources-filters">
          <SearchInput
            v-model="search"
            class="resources-filters__search"
            :label="$t('common.searchByTitleOrSubtitle')"
            data-testid="resources-search"
          />
        </div>

        <p v-if="isLoading" class="resources-loading" data-testid="resources-loading">
          {{ $t('common.loading') }}
        </p>
        <p v-else-if="isEmpty" class="resources-loading" data-testid="resources-empty">
          {{ search ? $t('pages.resources.noResults') : $t('pages.resources.empty') }}
        </p>
        <div v-else class="resources-grid">
          <ResourceCard v-for="resource in resources" :key="resource.id" :resource="resource" />
        </div>
        <div v-if="hasMore" class="resources-more">
          <ActionButton
            :label="$t('common.loadMore')"
            plain
            :loading="isFetchingMore"
            @click="loadMore"
          />
        </div>
      </div>
    </section>
  </div>
</template>

<style scoped>
.resources-head {
  padding: 48px var(--ca-gutter) 20px;
}

.resources-grid-section {
  padding: 30px var(--ca-gutter) 80px;
}

.resources-filters {
  margin-bottom: 26px;
  display: flex;
}

.resources-filters__search {
  flex: 0 1 340px;
  min-width: 0;
}

.resources-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(300px, 100%), 1fr));
  gap: 18px;
}

.resources-loading {
  color: var(--ca-text-dim);
  font-variant-numeric: tabular-nums;
}

.resources-more {
  margin-top: 28px;
  display: flex;
  justify-content: center;
}

@media (max-width: 640px) {
  .resources-filters__search {
    flex-basis: 100%;
  }
}
</style>
