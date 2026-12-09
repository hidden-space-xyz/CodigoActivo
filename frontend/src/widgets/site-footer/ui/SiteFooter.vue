<script setup lang="ts">
import { useQuery } from '@tanstack/vue-query'

import { legalEntityQueries } from '@/entities/legal-entity'
import { ORGANIZATION } from '@/shared/config'
import { AppIcon } from '@/shared/ui/app-icon'
import { BrandLogo } from '@/shared/ui/brand-logo'

const { data: legalEntity } = useQuery(legalEntityQueries.detail())
</script>

<template>
  <footer class="footer" data-testid="site-footer">
    <div class="footer__inner">
      <div class="footer__brandcol">
        <BrandLogo class="footer__brand" />
        <p class="footer__tagline">
          {{ $t('widgets.siteFooter.tagline') }}
        </p>
      </div>

      <div class="footer__groups">
        <div class="footer__group">
          <div class="footer__heading">{{ $t('widgets.siteFooter.contact') }}</div>
          <div class="footer__links">
            <a
              v-if="legalEntity?.email"
              data-testid="site-footer-email"
              :href="`mailto:${legalEntity.email}`"
              class="footer__link footer__link--icon"
            >
              <AppIcon name="envelope" />
              {{ legalEntity.email }}
            </a>
            <a
              v-if="legalEntity?.phone"
              data-testid="site-footer-phone"
              :href="`tel:${legalEntity.phone.dialable}`"
              class="footer__link footer__link--icon"
            >
              <AppIcon name="phone" />
              {{ legalEntity.phone.text }}
            </a>
          </div>
        </div>

        <div class="footer__group">
          <div class="footer__heading">{{ $t('widgets.siteFooter.follow') }}</div>
          <div class="footer__channels">
            <a
              data-testid="site-footer-instagram"
              :href="ORGANIZATION.social.instagram"
              target="_blank"
              rel="noopener"
              class="footer__channel-link"
            >
              <AppIcon name="instagram" />
              {{ $t('widgets.siteFooter.social.instagram') }}
            </a>
            <a
              data-testid="site-footer-facebook"
              :href="ORGANIZATION.social.facebook"
              target="_blank"
              rel="noopener"
              class="footer__channel-link"
            >
              <AppIcon name="facebook" />
              {{ $t('widgets.siteFooter.social.facebook') }}
            </a>
            <a
              data-testid="site-footer-linkedin"
              :href="ORGANIZATION.social.linkedin"
              target="_blank"
              rel="noopener"
              class="footer__channel-link"
            >
              <AppIcon name="linkedin" />
              {{ $t('widgets.siteFooter.social.linkedIn') }}
            </a>
            <a
              data-testid="site-footer-youtube"
              :href="ORGANIZATION.social.youtube"
              target="_blank"
              rel="noopener"
              class="footer__channel-link"
            >
              <AppIcon name="youtube" />
              {{ $t('widgets.siteFooter.social.youTube') }}
            </a>
          </div>
        </div>

        <nav class="footer__group footer__legal" :aria-label="$t('widgets.siteFooter.legal')">
          <div class="footer__heading">{{ $t('widgets.siteFooter.legal') }}</div>
          <div class="footer__links">
            <RouterLink
              :to="{ name: 'privacy-policy' }"
              class="footer__legal-link"
              data-testid="nav-privacy-policy"
            >
              <AppIcon name="lock" />
              {{ $t('widgets.siteFooter.privacy') }}
            </RouterLink>
            <RouterLink
              :to="{ name: 'cookie-policy' }"
              class="footer__legal-link"
              data-testid="nav-cookie-policy"
            >
              <AppIcon name="cookie" />
              {{ $t('widgets.siteFooter.cookies') }}
            </RouterLink>
          </div>
        </nav>
      </div>
    </div>
  </footer>
</template>

<style scoped>
.footer {
  background: var(--ca-bg);
  border-top: 1px solid var(--ca-border);
  color: var(--ca-text);
  padding: 56px var(--ca-gutter) 48px;
}

.footer__inner {
  max-width: var(--ca-container);
  margin: 0 auto;
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 2fr);
  gap: 48px;
}

.footer__brandcol {
  min-width: 0;
}

.footer__brand :deep(.brand) {
  gap: 12px;
}

.footer__brand :deep(.brand__mark) {
  width: 38px;
  height: 38px;
}

.footer__brand :deep(.brand__word) {
  font-size: 24px;
}

.footer__tagline {
  max-width: 320px;
  margin-top: 16px;
  font-size: 15px;
  line-height: 1.6;
  color: var(--ca-text-muted);
}

.footer__groups {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 32px;
}

.footer__heading {
  margin-bottom: 14px;
  font-size: 14px;
  font-weight: 650;
  color: var(--ca-text-bright);
}

.footer__links,
.footer__channels {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 4px;
  font-size: 14.5px;
}

.footer__link,
.footer__channel-link,
.footer__legal-link {
  display: inline-flex;
  align-items: center;
  gap: 10px;
  min-height: 32px;
  border-radius: var(--ca-radius-sm);
  color: var(--ca-text-muted);
  text-decoration: none;
  overflow-wrap: anywhere;
  transition: color 0.15s ease;
}

.footer__link:hover,
.footer__channel-link:hover,
.footer__legal-link:hover {
  color: var(--ca-primary);
}

.footer__link--icon .app-icon,
.footer__channel-link .app-icon,
.footer__legal-link .app-icon {
  flex: none;
  color: var(--ca-primary);
  font-size: 15px;
}

@media (max-width: 1024px) {
  .footer__inner {
    grid-template-columns: 1fr;
    gap: 40px;
  }
}

@media (max-width: 640px) {
  .footer {
    padding-block: 40px 36px;
  }

  .footer__groups {
    grid-template-columns: 1fr 1fr;
  }

  .footer__legal {
    grid-column: 1 / -1;
  }
}

@media (pointer: coarse) {
  .footer__link,
  .footer__channel-link,
  .footer__legal-link {
    min-height: var(--ca-tap);
  }
}
</style>
