<script setup lang="ts">
import type { OrganizationValue } from '../config/organization'

defineProps<{
  /** Organization value shown under its brand stripe with its title and description. */
  value: OrganizationValue
}>()
</script>

<template>
  <div class="value-card" data-testid="value-card" :style="{ '--stripe': value.stripe }">
    <h3 class="value-card__title" data-testid="value-card-title">{{ $t(value.titleKey) }}</h3>
    <p class="value-card__desc" data-testid="value-card-description">
      {{ $t(value.descriptionKey) }}
    </p>
  </div>
</template>

<style scoped>
.value-card::before {
  content: '';
  display: block;
  width: 40px;
  height: 6px;
  margin-bottom: 18px;
  border-radius: var(--ca-radius-pill);
  background: var(--stripe);
}

.value-card__title {
  font-family: var(--ca-font-display);
  font-weight: 750;
  font-size: 21px;
  letter-spacing: -0.01em;
  color: var(--ca-text-bright);
}

.value-card__desc {
  margin-top: 8px;
  font-size: 15.5px;
  line-height: 1.6;
  color: var(--ca-text-muted);
}
</style>
