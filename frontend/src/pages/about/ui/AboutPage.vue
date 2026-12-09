<script setup lang="ts">
import { ref } from 'vue'
import { useQuery } from '@tanstack/vue-query'

import { legalEntityQueries } from '@/entities/legal-entity'
import { logoMarkLarge } from '@/shared/branding'
import { AppIcon } from '@/shared/ui/app-icon'
import { BrandButton } from '@/shared/ui/brand-button'

import { ORGANIZATION_ACTIVITIES, ORGANIZATION_VALUES } from '../config/organization'
import ActivityStep from './ActivityStep.vue'
import ValueCard from './ValueCard.vue'

const joinVisible = ref(false)
const { data: legalEntity } = useQuery(legalEntityQueries.detail())
</script>

<template>
  <div>
    <section class="about-hero">
      <div class="ca-container--narrow">
        <h1 class="about-hero__title" data-testid="about-hero-title">
          {{ $t('pages.about.hero.titleLine1') }}<br />{{ $t('pages.about.hero.titleLine2') }}
          {{ $t('pages.about.hero.titleHighlight') }}
        </h1>
        <p class="about-hero__lead">
          {{ $t('pages.about.hero.lead') }}
        </p>
      </div>
    </section>

    <section class="about-values">
      <div class="ca-container--narrow about-values__grid">
        <ValueCard v-for="value in ORGANIZATION_VALUES" :key="value.id" :value="value" />
      </div>
    </section>

    <section class="about-what">
      <div class="ca-container--narrow about-what__grid">
        <div class="about-what__brand" aria-hidden="true">
          <img class="about-what__logo" :src="logoMarkLarge" alt="" width="640" height="640" />
        </div>
        <div>
          <h2 class="about-what__title">{{ $t('pages.about.what.title') }}</h2>
          <div class="about-what__list">
            <ActivityStep
              v-for="activity in ORGANIZATION_ACTIVITIES"
              :key="activity.id"
              :activity="activity"
            />
          </div>
        </div>
      </div>
    </section>

    <section class="about-cta">
      <div class="ca-container--narrow about-cta__card">
        <div>
          <h2 class="about-cta__title">{{ $t('pages.about.cta.title') }}</h2>
          <p class="about-cta__text">
            {{ $t('pages.about.cta.text') }}
          </p>
        </div>
        <div class="about-cta__actions">
          <BrandButton variant="primary" data-testid="about-join" @click="joinVisible = true">
            {{ $t('pages.about.cta.join') }}
          </BrandButton>
        </div>
      </div>
    </section>

    <el-dialog
      v-model="joinVisible"
      :title="$t('pages.about.cta.dialog.header')"
      width="90vw"
      :style="{ maxWidth: '480px' }"
      data-testid="about-join-dialog"
    >
      <p class="join__lead">{{ $t('pages.about.cta.dialog.lead') }}</p>

      <ul class="join__contact">
        <li v-if="legalEntity?.email" class="join__item">
          <AppIcon name="envelope" />
          <span class="join__label">{{ $t('common.emailLong') }}</span>
          <a
            :href="`mailto:${legalEntity.email}`"
            class="join__value"
            data-testid="about-join-email"
            >{{ legalEntity.email }}</a
          >
        </li>
        <li v-if="legalEntity?.phone" class="join__item">
          <AppIcon name="phone" />
          <span class="join__label">{{ $t('common.phone') }}</span>
          <a
            :href="`tel:${legalEntity.phone.dialable}`"
            class="join__value"
            data-testid="about-join-phone"
          >
            {{ legalEntity.phone.text }}
          </a>
        </li>
      </ul>

      <p class="join__note">{{ $t('pages.about.cta.dialog.note') }}</p>
    </el-dialog>
  </div>
</template>

<style scoped>
.about-hero {
  padding: clamp(40px, 7vw, 80px) var(--ca-gutter) 24px;
}

.about-hero__title {
  max-width: 14em;
  font-family: var(--ca-font-display);
  font-weight: 800;
  font-size: clamp(34px, 6vw, 64px);
  line-height: 1.02;
  letter-spacing: -0.035em;
  color: var(--ca-text-bright);
}

.about-hero__lead {
  max-width: 40rem;
  margin-top: 24px;
  font-size: clamp(17px, 1.6vw, 19px);
  line-height: 1.65;
  color: var(--ca-text-muted);
}

.about-values {
  padding: 48px var(--ca-gutter);
}

.about-values__grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(220px, 100%), 1fr));
  gap: 40px 32px;
}

.about-what {
  padding: 48px var(--ca-gutter);
}

.about-what__grid {
  display: grid;
  grid-template-columns: minmax(0, 0.8fr) minmax(0, 1.2fr);
  gap: 64px;
  align-items: center;
}

.about-what__brand {
  display: flex;
  align-items: center;
  justify-content: center;
}

.about-what__logo {
  width: min(100%, 320px);
  height: auto;
}

.about-what__title {
  font-family: var(--ca-font-display);
  font-weight: 800;
  font-size: clamp(28px, 3.6vw, 40px);
  line-height: 1.05;
  letter-spacing: -0.03em;
  color: var(--ca-text-bright);
}

.about-what__list {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 28px 32px;
  margin-top: 32px;
}

.about-cta {
  padding: 48px var(--ca-gutter) 88px;
}

.about-cta__card {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 24px 48px;
  padding: 40px 44px;
  border: 1px solid var(--ca-border-strong);
  border-radius: var(--ca-radius-lg);
  background: var(--ca-surface);
}

.about-cta__title {
  font-family: var(--ca-font-display);
  font-weight: 800;
  font-size: clamp(24px, 3vw, 32px);
  letter-spacing: -0.025em;
  color: var(--ca-text-bright);
}

.about-cta__text {
  max-width: 36rem;
  margin-top: 10px;
  font-size: 16px;
  line-height: 1.6;
  color: var(--ca-text-muted);
}

.about-cta__actions {
  display: flex;
  flex: none;
  gap: 14px;
  flex-wrap: wrap;
}

.join__lead {
  margin: 0;
  font-size: 15px;
  line-height: 1.65;
  color: var(--ca-text-muted);
}

.join__contact {
  list-style: none;
  margin: 20px 0 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.join__item {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 12px 14px;
  border: 1px solid var(--ca-border-strong);
  border-radius: var(--ca-radius-md);
  background: var(--ca-surface-2);
}

.join__item .app-icon {
  font-size: 15px;
  color: var(--ca-orange-ink);
}

.join__label {
  font-size: 13.5px;
  color: var(--ca-text-muted);
}

.join__value {
  margin-left: auto;
  font-weight: 600;
  color: var(--ca-text-bright);
  text-decoration: none;
}

.join__value:hover {
  color: var(--ca-orange-ink);
  text-decoration: underline;
}

.join__note {
  margin: 18px 0 0;
  font-size: 14px;
  color: var(--ca-text-dim);
}

@media (max-width: 480px) {
  .join__item {
    flex-wrap: wrap;
  }
  .join__value {
    margin-left: 0;
    flex-basis: 100%;
  }
}

@media (max-width: 1024px) {
  .about-what__grid {
    grid-template-columns: 1fr;
    gap: 32px;
  }

  .about-what__brand {
    justify-content: flex-start;
  }

  .about-what__logo {
    width: min(60%, 220px);
  }
}

@media (max-width: 720px) {
  .about-what__list {
    grid-template-columns: 1fr;
  }

  .about-cta__card {
    flex-direction: column;
    align-items: flex-start;
    padding: 28px 24px;
  }
}
</style>
