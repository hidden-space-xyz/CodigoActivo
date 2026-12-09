<script setup lang="ts">
defineProps<{
  /** Page `<h1>`. */
  title: string
  /** Intro paragraph under the title. */
  description: string
}>()
</script>

<template>
  <div class="page-heading">
    <h1 class="page-heading__title">{{ title }}</h1>
    <p class="page-heading__lead">{{ description }}</p>
  </div>
</template>

<style scoped>
.page-heading__title {
  font-family: var(--ca-font-display);
  font-size: clamp(32px, 5.6vw, 52px);
  font-weight: 800;
  line-height: 1.05;
  letter-spacing: -0.03em;
  color: var(--ca-text-bright);
}

.page-heading__lead {
  max-width: 38rem;
  margin-top: 14px;
  font-size: clamp(16px, 1.6vw, 18px);
  line-height: 1.6;
  color: var(--ca-text-muted);
}
</style>
