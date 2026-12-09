<script setup lang="ts">
import { useSession } from '@/entities/session'
import { ORGANIZATION } from '@/shared/config'
import { BrandButton } from '@/shared/ui/brand-button'

const session = useSession()
</script>

<template>
  <section class="hero">
    <div class="ca-container">
      <p class="hero__kicker">
        {{ $t('pages.home.hero.badge', { year: ORGANIZATION.foundingYear }) }}
      </p>
      <h1 class="hero__title" data-testid="home-hero-title">
        <span class="hero__line hero__line--first">{{ $t('pages.home.hero.titleLine1') }}</span>
        <span class="hero__line hero__line--second"
          >{{ $t('pages.home.hero.titleLine2') }} {{ $t('pages.home.hero.titleHighlight') }}.</span
        >
      </h1>

      <div class="hero__body">
        <p class="hero__subtitle">{{ $t('pages.home.hero.subtitle') }}</p>

        <div class="hero__actions">
          <BrandButton
            v-if="session.isAuthenticated"
            :to="{ name: 'events' }"
            variant="primary"
            data-testid="home-hero-events"
          >
            {{ $t('pages.home.hero.eventsCta') }}
          </BrandButton>
          <BrandButton
            v-else
            :to="{ name: 'register' }"
            variant="primary"
            data-testid="home-hero-register"
          >
            {{ $t('common.register') }}
          </BrandButton>
          <BrandButton :to="{ name: 'about' }" variant="ghost" data-testid="home-hero-about">
            {{ $t('pages.home.hero.aboutCta') }}
          </BrandButton>
        </div>
      </div>
    </div>
  </section>
</template>

<style scoped>
.hero {
  overflow: hidden;
  padding: clamp(48px, 9vw, 104px) var(--ca-gutter) clamp(40px, 6vw, 72px);
}

.hero__kicker {
  margin-bottom: 20px;
  font-size: 15px;
  font-weight: 500;
  color: var(--ca-text-muted);
}

.hero__title {
  display: flex;
  flex-direction: column;
  font-family: var(--ca-font-display);
  font-weight: 800;
  font-size: clamp(40px, 10.4vw, 116px);
  line-height: 0.98;
  letter-spacing: -0.035em;
  color: var(--ca-text-bright);
  text-wrap: nowrap;
}

.hero__line {
  display: flex;
  align-items: center;
  gap: 0.28em;
}

.hero__line::after {
  content: '';
  flex: 1 0 0.6em;
  height: 0.2em;
  margin-top: 0.06em;
  margin-right: -50vw;
  border-radius: var(--ca-radius-pill) 0 0 var(--ca-radius-pill);
  transform-origin: left center;
  animation: hero-stripe 0.9s cubic-bezier(0.2, 0.8, 0.2, 1) both;
}

.hero__line--first::after {
  background: var(--ca-orange);
  animation-delay: 0.1s;
}

.hero__line--second::after {
  background: var(--ca-lime);
  animation-delay: 0.22s;
}

.hero__body {
  max-width: 34rem;
  margin-top: clamp(28px, 4vw, 44px);
}

.hero__subtitle {
  font-size: clamp(17px, 1.6vw, 20px);
  line-height: 1.6;
  color: var(--ca-text-muted);
}

.hero__actions {
  display: flex;
  gap: 12px;
  flex-wrap: wrap;
  margin-top: 32px;
}

@keyframes hero-stripe {
  from {
    transform: scaleX(0);
  }
  to {
    transform: scaleX(1);
  }
}
</style>
