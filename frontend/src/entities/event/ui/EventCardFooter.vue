<script setup lang="ts">
import { statusLabelKey } from '../model/status'
import type { EventStatusKind } from '../model/types'

defineProps<{
  /** Stage of the event, which picks the label and its color. */
  status: EventStatusKind
}>()
</script>

<template>
  <div class="event-card-footer">
    <span class="event-card-footer__status" :class="`event-card-footer__status--${status}`">
      {{ $t(statusLabelKey(status)) }}
    </span>
  </div>
</template>

<style scoped>
.event-card-footer {
  display: flex;
  align-items: center;
  margin-top: auto;
  padding-top: 12px;
  border-top: 1px solid var(--ca-border);
}

.event-card-footer__status {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  font-size: 13.5px;
  font-weight: 600;
}

.event-card-footer__status::before {
  content: '';
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: currentcolor;
}

.event-card-footer__status--earlySignupOpen {
  color: var(--ca-primary-ink);
}

.event-card-footer__status--signupOpen {
  color: var(--ca-success-ink);
}

.event-card-footer__status--signupClosed {
  color: var(--ca-warning-ink);
}

.event-card-footer__status--upcoming {
  color: var(--ca-info-ink);
}

.event-card-footer__status--finished {
  color: var(--ca-text-dim);
}
</style>
