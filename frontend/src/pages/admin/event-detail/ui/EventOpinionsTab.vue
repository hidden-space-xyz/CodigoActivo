<script setup lang="ts">
import { RATING_MAX_SCORE } from '@/shared/config'
import { DataState } from '@/shared/ui/data-state'

import { ratingAnswers } from '../lib/rating-answers'
import { useEventRatings } from '../model/use-event-ratings'

const props = defineProps<{
  /** Event whose ratings and written feedback are listed, without their authors. */
  eventId: string
  /** Whether this tab is selected; ratings are only fetched while it is. */
  active: boolean
}>()

const table = useEventRatings(
  () => props.eventId,
  () => props.active,
)
</script>

<template>
  <div>
    <DataState
      :loading="table.loading.value && table.items.value.length === 0"
      :error="table.isError.value"
      :empty="table.total.value === 0 && !table.loading.value"
      :empty-text="$t('pages.admin.eventDetail.opinions.empty')"
      data-testid="event-opinions-state"
    >
      <p class="count" data-testid="event-opinions-count">
        {{ $t('pages.admin.eventDetail.opinions.count', table.total.value) }}
      </p>

      <ul class="opinions">
        <li
          v-for="rating in table.items.value"
          :key="rating.id"
          class="opinion"
          data-testid="event-opinion"
        >
          <div class="opinion__head">
            <span class="opinion__author">{{ $t('pages.admin.eventDetail.opinions.author') }}</span>
            <template v-if="rating.score !== null">
              <el-rate
                :model-value="rating.score"
                disabled
                :max="RATING_MAX_SCORE"
                class="opinion__stars"
              />
              <span class="opinion__score">{{ rating.score }}/{{ RATING_MAX_SCORE }}</span>
            </template>
            <span v-else class="opinion__score">{{
              $t('pages.admin.eventDetail.opinions.noScore')
            }}</span>
          </div>

          <dl v-if="ratingAnswers(rating).length > 0" class="opinion__answers">
            <template v-for="answer in ratingAnswers(rating)" :key="answer.labelKey">
              <dt data-testid="event-opinion-question">{{ $t(answer.labelKey) }}</dt>
              <dd data-testid="event-opinion-answer">{{ answer.value }}</dd>
            </template>
          </dl>
          <p v-else class="opinion__no-answers">
            {{ $t('pages.admin.eventDetail.opinions.noAnswers') }}
          </p>
        </li>
      </ul>

      <el-pagination
        v-if="table.showPagination.value"
        v-bind="table.paginationProps.value"
        class="paginator"
        @update:current-page="table.onCurrentPageChange"
        @update:page-size="table.onPageSizeChange"
      />
    </DataState>
  </div>
</template>

<style scoped>
.count {
  color: var(--ca-text-muted);
  font-size: 13px;
  margin-bottom: 12px;
}

.opinions {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.opinion {
  background: var(--ca-surface);
  border: 1px solid var(--ca-border-soft);
  border-radius: var(--ca-radius-md);
  padding: 16px 18px;
}

.opinion__head {
  display: flex;
  align-items: center;
  gap: 12px;
  flex-wrap: wrap;
}

.opinion__author {
  font-weight: 600;
  font-size: 13px;
  color: var(--ca-text-muted);
}

.opinion__score {
  font-size: 13px;
  font-weight: 600;
  color: var(--ca-text-muted);
}

.opinion__answers {
  margin: 14px 0 0;
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.opinion__answers dt {
  font-size: 12.5px;
  font-weight: 600;
  color: var(--ca-text-muted);
}

.opinion__answers dd {
  margin: 3px 0 0;
  color: var(--ca-text);
  line-height: 1.55;
  white-space: pre-wrap;
}

.opinion__no-answers {
  margin: 12px 0 0;
  font-size: 13px;
  color: var(--ca-text-dim);
}

.paginator {
  margin-top: 14px;
  justify-content: flex-end;
}
</style>
