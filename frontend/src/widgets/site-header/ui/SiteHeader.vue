<script setup lang="ts">
import { computed, ref, toRefs, watch } from 'vue'
import { useRoute } from 'vue-router'

import { useSession } from '@/entities/session'
import { useLogout } from '@/features/logout'
import type { NavSection } from '@/shared/routes'
import { AppIcon } from '@/shared/ui/app-icon'
import { BrandButton } from '@/shared/ui/brand-button'
import { BrandLogo } from '@/shared/ui/brand-logo'
import { ThemeToggle } from '@/shared/ui/theme-toggle'

import { PRIMARY_NAV } from '../config/navigation'

const route = useRoute()
const { isAuthenticated, isEditor, isPrivacyOfficer, displayName } = toRefs(useSession())
const logout = useLogout()

const opensAdmin = computed(() => isEditor.value || isPrivacyOfficer.value)
const menuOpen = ref(false)

watch(
  () => route.fullPath,
  () => {
    menuOpen.value = false
  },
)

function isActive(section: NavSection): boolean {
  return route.meta.section === section
}
</script>

<template>
  <header class="header" data-testid="site-header">
    <div class="header__inner">
      <RouterLink
        :to="{ name: 'home' }"
        class="header__brand"
        :aria-label="$t('common.brand.name')"
      >
        <BrandLogo />
      </RouterLink>

      <div class="header__spacer" />

      <nav
        class="header__nav"
        data-testid="site-nav"
        :aria-label="$t('widgets.siteHeader.navAria')"
      >
        <RouterLink
          v-for="item in PRIMARY_NAV"
          :key="item.routeName"
          :to="{ name: item.routeName }"
          class="header__link"
          :data-testid="`nav-${item.routeName}`"
          :class="{ 'header__link--active': isActive(item.section) }"
        >
          {{ $t(item.labelKey) }}
        </RouterLink>

        <template v-if="isAuthenticated">
          <RouterLink
            v-if="opensAdmin"
            :to="{ name: 'admin' }"
            class="header__link"
            data-testid="site-header-admin"
            >{{ $t('common.admin') }}</RouterLink
          >
          <RouterLink
            :to="{ name: 'account' }"
            class="header__link"
            data-testid="site-header-account"
            :class="{ 'header__link--active': isActive('account') }"
          >
            {{ $t('common.myAccount') }}
          </RouterLink>
          <span class="header__greeting" data-testid="site-header-greeting">{{
            $t('common.greeting', { name: displayName })
          }}</span>
          <ThemeToggle class="header__theme" data-testid="site-header-theme" />
          <BrandButton
            variant="ghost"
            class="header__cta"
            data-testid="site-header-logout"
            @click="logout()"
          >
            {{ $t('common.logout') }}
          </BrandButton>
        </template>
        <template v-else>
          <ThemeToggle class="header__theme" data-testid="site-header-theme" />
          <BrandButton
            :to="{ name: 'login' }"
            variant="link"
            class="header__login"
            data-testid="site-header-login"
          >
            {{ $t('common.login') }}
          </BrandButton>
          <BrandButton
            :to="{ name: 'register' }"
            variant="primary"
            class="header__cta"
            data-testid="site-header-register"
          >
            {{ $t('common.register') }}
          </BrandButton>
        </template>
      </nav>

      <button
        type="button"
        class="header__burger"
        data-testid="site-header-menu"
        :aria-label="$t('common.openMenu')"
        :aria-expanded="menuOpen"
        @click="menuOpen = true"
      >
        <AppIcon name="bars" />
      </button>
    </div>

    <el-drawer
      v-model="menuOpen"
      append-to-body
      direction="rtl"
      size="min(320px, 86vw)"
      class="header__drawer"
      data-testid="site-menu"
      :title="$t('widgets.siteHeader.menuTitle')"
      :aria-label="$t('widgets.siteHeader.menuTitle')"
    >
      <nav class="menu" :aria-label="$t('widgets.siteHeader.navAria')">
        <p v-if="isAuthenticated" class="menu__greeting" data-testid="site-menu-greeting">
          {{ $t('common.greeting', { name: displayName }) }}
        </p>

        <RouterLink
          v-for="item in PRIMARY_NAV"
          :key="item.routeName"
          :to="{ name: item.routeName }"
          class="menu__link"
          :data-testid="`nav-${item.routeName}`"
          :class="{ 'menu__link--active': isActive(item.section) }"
          @click="menuOpen = false"
        >
          {{ $t(item.labelKey) }}
        </RouterLink>

        <template v-if="isAuthenticated">
          <RouterLink
            v-if="opensAdmin"
            :to="{ name: 'admin' }"
            class="menu__link"
            data-testid="site-menu-admin"
            @click="menuOpen = false"
          >
            {{ $t('common.admin') }}
          </RouterLink>
          <RouterLink
            :to="{ name: 'account' }"
            class="menu__link"
            data-testid="site-menu-account"
            :class="{ 'menu__link--active': isActive('account') }"
            @click="menuOpen = false"
          >
            {{ $t('common.myAccount') }}
          </RouterLink>
        </template>

        <div class="menu__actions">
          <template v-if="isAuthenticated">
            <BrandButton variant="ghost" block data-testid="site-menu-logout" @click="logout()">
              {{ $t('common.logout') }}
            </BrandButton>
          </template>
          <template v-else>
            <BrandButton
              :to="{ name: 'register' }"
              variant="primary"
              block
              data-testid="site-menu-register"
            >
              {{ $t('common.register') }}
            </BrandButton>
            <BrandButton
              :to="{ name: 'login' }"
              variant="ghost"
              block
              data-testid="site-menu-login"
            >
              {{ $t('common.login') }}
            </BrandButton>
          </template>
        </div>
      </nav>
    </el-drawer>
  </header>
</template>

<style scoped>
.header {
  position: sticky;
  top: 0;
  z-index: 50;
  background: var(--ca-glass-bg);
  backdrop-filter: blur(10px);
  -webkit-backdrop-filter: blur(10px);
  border-bottom: 1px solid var(--ca-border);
}

.header__inner {
  max-width: var(--ca-container);
  margin: 0 auto;
  min-height: 72px;
  padding: 12px var(--ca-gutter);
  display: flex;
  align-items: center;
  gap: 24px;
}

.header__brand {
  flex: none;
  border-radius: var(--ca-radius-sm);
  text-decoration: none;
}

.header__spacer {
  flex: 1;
}

.header__nav {
  display: flex;
  align-items: center;
  gap: 16px;
}

.header__burger {
  display: none;
  align-items: center;
  justify-content: center;
  flex: none;
  width: var(--ca-tap);
  height: var(--ca-tap);
  margin-right: -10px;
  padding: 0;
  border: none;
  border-radius: var(--ca-radius-sm);
  background: transparent;
  color: var(--ca-text);
  font-size: 22px;
  cursor: pointer;
}

.header__burger:hover {
  color: var(--ca-text-bright);
}

.header__link {
  position: relative;
  font-size: 14.5px;
  font-weight: 550;
  color: var(--ca-text-muted);
  text-decoration: none;
  white-space: nowrap;
  transition: color 0.15s ease;
}

.header__link::after {
  content: '';
  position: absolute;
  left: 0;
  bottom: -8px;
  width: 100%;
  height: 4px;
  border-radius: var(--ca-radius-pill);
  background: var(--ca-primary);
  opacity: 0;
}

.header__link:hover {
  color: var(--ca-text-bright);
}

.header__link--active {
  color: var(--ca-text-bright);
  font-weight: 650;
}

.header__link--active::after {
  opacity: 1;
}

.header__cta {
  min-height: 40px;
  font-size: 14.5px;
  padding: 10px 20px;
  white-space: nowrap;
}

.header__greeting {
  max-width: 18ch;
  overflow: hidden;
  font-size: 14px;
  font-weight: 500;
  color: var(--ca-text-muted);
  white-space: nowrap;
  text-overflow: ellipsis;
}

.menu {
  display: flex;
  flex-direction: column;
}

.menu__greeting {
  margin-bottom: 6px;
  padding: 0 4px 12px;
  border-bottom: 1px solid var(--ca-border);
  font-size: 15px;
  font-weight: 600;
  color: var(--ca-text-muted);
}

.menu__link {
  display: flex;
  align-items: center;
  gap: 12px;
  min-height: var(--ca-tap);
  padding: 10px 4px;
  border-radius: var(--ca-radius-sm);
  color: var(--ca-text);
  text-decoration: none;
  font-family: var(--ca-font-display);
  font-size: 18px;
  font-weight: 600;
}

.menu__link--active {
  color: var(--ca-text-bright);
}

.menu__link--active::before {
  content: '';
  width: 18px;
  height: 4px;
  border-radius: var(--ca-radius-pill);
  background: var(--ca-primary);
}

.menu__actions {
  display: flex;
  flex-direction: column;
  gap: 10px;
  margin-top: 18px;
  padding-top: 18px;
  border-top: 1px solid var(--ca-border);
}

@media (max-width: 1279px) {
  .header__greeting {
    display: none;
  }
}

@media (max-width: 1180px) {
  .header__inner {
    gap: 12px;
  }

  .header__burger {
    display: inline-flex;
  }

  .header__link,
  .header__greeting,
  .header__login,
  .header__cta {
    display: none;
  }
}
</style>
