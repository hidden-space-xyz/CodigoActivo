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
        <span class="hero__line hero__line--first"
          >{{ $t('pages.home.hero.titleLine1') }}
          <svg class="hero__trail" viewBox="0 0 2400 50" aria-hidden="true" focusable="false">
            <g class="hero__streak">
              <line class="hero__dash--lime" x1="90" y1="7" x2="2400" y2="7" />
            </g>
            <g class="hero__streak">
              <line class="hero__dash--orange" x1="5" y1="25" x2="2400" y2="25" />
            </g>
            <g class="hero__streak">
              <line class="hero__dash--navy" x1="45" y1="43" x2="95" y2="43" />
              <line class="hero__dash--azure" x1="125" y1="43" x2="2400" y2="43" />
            </g></svg
        ></span>
        <span class="hero__line hero__line--second"
          ><span
            >{{ $t('pages.home.hero.titleLine2') }}
            <span class="hero__highlight">{{ $t('pages.home.hero.titleHighlight') }}</span>.</span
          >
          <svg class="hero__trail" viewBox="0 0 2400 50" aria-hidden="true" focusable="false">
            <g class="hero__streak">
              <line class="hero__dash--navy" x1="5" y1="7" x2="12" y2="7" />
              <line class="hero__dash--azure" x1="42" y1="7" x2="2400" y2="7" />
            </g>
            <g class="hero__streak">
              <line class="hero__dash--orange" x1="110" y1="25" x2="150" y2="25" />
              <line class="hero__dash--navy" x1="180" y1="25" x2="2400" y2="25" />
            </g>
            <g class="hero__streak">
              <line class="hero__dash--lime" x1="60" y1="43" x2="2400" y2="43" />
            </g></svg
        ></span>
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
  gap: 0.22em;
}

.hero__highlight {
  color: var(--ca-primary);
}

.hero__trail {
  flex: none;
  width: 24em;
  max-width: none;
  height: 0.5em;
  margin-top: 0.06em;
  overflow: visible;
  fill: none;
  stroke-width: 10;
  stroke-linecap: round;
}

.hero__streak {
  animation: hero-streak 0.85s cubic-bezier(0.2, 0.8, 0.2, 1) both;
  animation-delay: calc(var(--hero-trail-delay, 0s) + var(--hero-streak-delay, 0s));
}

.hero__streak:nth-child(2) {
  --hero-streak-delay: 0.07s;
}

.hero__streak:nth-child(3) {
  --hero-streak-delay: 0.14s;
}

.hero__line--first {
  --hero-trail-delay: 0.1s;
}

.hero__line--second {
  --hero-trail-delay: 0.3s;
}

.hero__dash--lime {
  stroke: var(--ca-lime);
}

.hero__dash--orange {
  stroke: var(--ca-orange);
}

.hero__dash--azure {
  stroke: var(--ca-azure);
}

.hero__dash--navy {
  stroke: var(--ca-navy);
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

@keyframes hero-streak {
  from {
    opacity: 0;
    transform: translateX(260px);
  }
  to {
    opacity: 1;
    transform: none;
  }
}
</style>
