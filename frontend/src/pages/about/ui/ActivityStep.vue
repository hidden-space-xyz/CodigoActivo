<script setup lang="ts">
import type { OrganizationActivity } from '../config/organization'

defineProps<{
  /** Activity rendered with its title and description. */
  activity: OrganizationActivity
}>()
</script>

<template>
  <div class="activity">
    <h3 class="activity__title">{{ $t(activity.titleKey) }}</h3>
    <p class="activity__desc">{{ $t(activity.descriptionKey) }}</p>
  </div>
</template>

<style scoped>
.activity {
  padding-top: 16px;
  border-top: 1px solid var(--ca-border-strong);
}

.activity__title {
  font-family: var(--ca-font-display);
  font-weight: 700;
  font-size: 18px;
  color: var(--ca-text-bright);
}

.activity__desc {
  margin-top: 6px;
  font-size: 15px;
  line-height: 1.6;
  color: var(--ca-text-muted);
}
</style>
