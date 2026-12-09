<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import type { RouteLocationRaw } from 'vue-router'

import { AppIcon } from '@/shared/ui/app-icon'

type Variant = 'primary' | 'ghost' | 'light' | 'link' | 'back'

const props = withDefaults(
  defineProps<{
    /** Visual style; `back` includes the standard leading arrow for return actions. */
    variant?: Variant
    /** Renders a `RouterLink` to this route instead of a button. */
    to?: RouteLocationRaw | undefined
    /** Native button type; ignored when rendered as a link. */
    type?: 'button' | 'submit'
    /** Stretches the button to the full width of its container. */
    block?: boolean
    /** Disables the native button; links stay clickable. */
    disabled?: boolean
    /** Shows a spinner before the slot, sets `aria-busy` and disables a native button. */
    loading?: boolean
  }>(),
  {
    variant: 'primary',
    to: undefined,
    type: 'button',
    block: false,
    disabled: false,
    loading: false,
  },
)

const isButton = computed(() => !props.to)
const isInactive = computed(() => props.disabled || props.loading)

const componentTag = computed(() => {
  if (props.to) return RouterLink
  return 'button'
})

const bindings = computed(() => {
  if (props.to) return { to: props.to }
  return { type: props.type, disabled: isInactive.value }
})
</script>

<template>
  <component
    :is="componentTag"
    v-bind="bindings"
    class="base-button"
    :class="[
      `base-button--${variant}`,
      {
        'base-button--block': block,
        'base-button--loading': loading,
        'base-button--disabled': isInactive && isButton,
      },
    ]"
    :aria-busy="loading ? 'true' : undefined"
  >
    <AppIcon v-if="loading" name="spinner" spin class="base-button__spinner" />
    <AppIcon v-else-if="variant === 'back'" name="arrow-left" class="base-button__back-icon" />
    <slot />
  </component>
</template>

<style scoped>
.base-button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  min-height: 48px;
  font-family: var(--ca-font-display);
  font-weight: 650;
  font-size: 16px;
  line-height: 1;
  border: 1.5px solid transparent;
  border-radius: var(--ca-radius-pill);
  padding: 14px 26px;
  cursor: pointer;
  text-decoration: none;
  transition:
    background 0.15s ease,
    border-color 0.15s ease,
    color 0.15s ease;
}

.base-button:focus-visible {
  outline: 2px solid var(--ca-primary-ink);
  outline-offset: 3px;
}

.base-button--block {
  width: 100%;
}

.base-button--primary {
  color: var(--ca-on-primary);
  background: var(--ca-primary);
}
.base-button--primary:hover {
  background: var(--ca-primary-strong);
}

.base-button--light {
  color: var(--ca-bg);
  background: var(--ca-text);
}
.base-button--light:hover {
  background: var(--ca-text-bright);
}

.base-button--ghost {
  color: var(--ca-text-bright);
  background: transparent;
  border-color: var(--ca-border-strong-2);
}
.base-button--ghost:hover {
  border-color: var(--ca-text-bright);
}

.base-button--link {
  min-height: var(--ca-tap);
  border-radius: var(--ca-radius-sm);
  padding: 12px 6px;
  margin: -12px -6px;
  border: none;
  background: transparent;
  color: var(--ca-text-muted);
  font-family: var(--ca-font-body);
  font-size: 15px;
}
.base-button--link:hover {
  color: var(--ca-text-bright);
}

.base-button--back {
  min-height: var(--ca-tap);
  padding: 0 16px 0 12px;
  border-color: var(--ca-border-strong);
  background: var(--ca-surface);
  color: var(--ca-text-muted);
  font-size: 14px;
}
.base-button--back:hover {
  border-color: var(--ca-border-strong-2);
  color: var(--ca-text-bright);
}

.base-button__back-icon {
  flex: none;
  font-size: 17px;
  transition: transform 0.15s ease;
}
.base-button--back:hover .base-button__back-icon {
  transform: translateX(-2px);
}

.base-button--disabled,
.base-button--loading {
  opacity: 0.6;
  cursor: not-allowed;
}

.base-button__spinner {
  font-size: 0.9em;
}
</style>
