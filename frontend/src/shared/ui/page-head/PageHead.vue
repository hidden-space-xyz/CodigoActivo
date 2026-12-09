<script setup lang="ts">
defineProps<{
  /** Page `<h1>`; the default slot renders below it, typically an intro paragraph. */
  title: string
  /** Narrows the heading to the centered column of a page that holds a single form. */
  form?: boolean
}>()
</script>

<template>
  <section class="page-head">
    <div :class="form ? 'page-head__form' : 'ca-container--narrow'">
      <h1 class="page-head__title" data-testid="page-head-title">{{ title }}</h1>
      <slot />
    </div>
  </section>
</template>

<style scoped>
.page-head {
  padding: clamp(40px, 7vw, 72px) var(--ca-gutter) 16px;
}

.page-head__form {
  max-width: 460px;
  margin: 0 auto;
}

.page-head__title {
  font-family: var(--ca-font-display);
  font-weight: 800;
  font-size: clamp(32px, 5.6vw, 52px);
  line-height: 1.05;
  letter-spacing: -0.03em;
  color: var(--ca-text-bright);
}
</style>
