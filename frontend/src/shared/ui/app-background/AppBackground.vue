<script setup lang="ts">
type BrandColour = 'lime' | 'orange' | 'azure'

const COLOURS: readonly BrandColour[] = ['lime', 'azure', 'orange']
const LENGTHS = [224, 352, 160, 288, 192, 320, 256]
const LANES = 18
const GOLDEN_RATIO = 0.618

const PULSES = Array.from({ length: LANES }, (_, lane) => ({
  row: (lane + 0.5) / LANES,
  colour: COLOURS[lane % COLOURS.length]!,
  length: LENGTHS[lane % LENGTHS.length]!,
  duration: 16 + ((lane * 7) % 19),
  progress: (lane * GOLDEN_RATIO) % 1,
}))
</script>

<template>
  <div class="backdrop" aria-hidden="true">
    <div
      v-for="(pulse, index) in PULSES"
      :key="index"
      class="backdrop__pulse"
      :class="`backdrop__pulse--${pulse.colour}`"
      :style="{
        '--row': pulse.row,
        '--length': `${pulse.length}px`,
        '--progress': pulse.progress,
        '--duration': `${pulse.duration}s`,
      }"
    >
      <div class="backdrop__lit" />
    </div>
  </div>
</template>

<style scoped>
.backdrop {
  --cell: 32px;

  position: fixed;
  inset: 0;
  z-index: -1;
  overflow: hidden;
  pointer-events: none;
  contain: strict;
  background-image: radial-gradient(circle, var(--ca-backdrop-dot) 1px, transparent 1.5px);
  background-size: var(--cell) var(--cell);
}

.backdrop__pulse {
  position: absolute;
  top: calc(var(--row) * 100%);
  top: round(down, var(--row) * 100vh, var(--cell));
  left: 0;
  width: var(--length);
  height: var(--cell);
  overflow: hidden;
  mask-image: linear-gradient(to right, transparent, black 78%, black 90%, transparent);
  transform: translateX(calc(var(--progress) * 100vw));
  will-change: transform;
  animation: backdrop-window var(--duration) linear infinite;
  animation-delay: calc(var(--duration) * var(--progress) * -1);
}

.backdrop__lit {
  width: 100vw;
  height: 100%;
  background-image: radial-gradient(circle, var(--lit) 1.75px, transparent 2.25px);
  background-size: var(--cell) var(--cell);
  transform: translateX(calc(var(--progress) * -100vw));
  will-change: transform;
  animation: backdrop-grid var(--duration) linear infinite;
  animation-delay: inherit;
}

.backdrop__pulse--lime {
  --lit: var(--ca-lime);
}

.backdrop__pulse--orange {
  --lit: var(--ca-orange);
}

.backdrop__pulse--azure {
  --lit: var(--ca-azure);
}

@keyframes backdrop-window {
  0% {
    transform: translateX(calc(var(--length) * -1));
  }

  88%,
  100% {
    transform: translateX(100vw);
  }
}

@keyframes backdrop-grid {
  0% {
    transform: translateX(var(--length));
  }

  88%,
  100% {
    transform: translateX(-100vw);
  }
}

@media print {
  .backdrop {
    display: none;
  }
}
</style>
