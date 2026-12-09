<script setup lang="ts">
import { computed, ref, toRefs, watch } from 'vue'
import { useRoute } from 'vue-router'

import { hasStaffAccess, useSession } from '@/entities/session'
import { useLogout } from '@/features/logout'
import { AppIcon } from '@/shared/ui/app-icon'
import { BrandButton } from '@/shared/ui/brand-button'
import { BrandLogo } from '@/shared/ui/brand-logo'
import { ThemeToggle } from '@/shared/ui/theme-toggle'

import { ADMIN_NAV } from '../config/navigation'

const route = useRoute()
const session = useSession()
const { displayName } = toRefs(session)
const logout = useLogout()

const navItems = computed(() =>
  ADMIN_NAV.filter((item) => hasStaffAccess(session.user, item.access)),
)
const menuOpen = ref(false)

watch(
  () => route.fullPath,
  () => {
    menuOpen.value = false
  },
)
</script>

<template>
  <div class="admin">
    <aside class="admin__sidebar">
      <RouterLink :to="{ name: 'home' }" class="admin__brand" :aria-label="$t('common.brand.name')">
        <BrandLogo />
      </RouterLink>
      <nav class="admin__nav" data-testid="admin-nav">
        <RouterLink
          v-for="item in navItems"
          :key="item.routeName"
          :to="{ name: item.routeName }"
          class="admin__link"
          :data-testid="`nav-${item.routeName}`"
          active-class="admin__link--active"
        >
          <AppIcon :name="item.icon" />
          <span>{{ $t(item.labelKey) }}</span>
        </RouterLink>
      </nav>
    </aside>

    <div class="admin__body">
      <header class="admin__topbar">
        <button
          type="button"
          class="admin__burger"
          data-testid="admin-shell-menu"
          :aria-label="$t('common.openMenu')"
          :aria-expanded="menuOpen"
          @click="menuOpen = true"
        >
          <AppIcon name="bars" />
        </button>
        <BrandButton
          variant="back"
          :to="{ name: 'home' }"
          class="admin__home"
          data-testid="admin-shell-home"
        >
          {{ $t('widgets.adminShell.goToSite') }}
        </BrandButton>
        <div class="admin__user">
          <ThemeToggle />
          <span class="admin__username">{{ displayName }}</span>
          <button
            type="button"
            class="admin__logout"
            data-testid="admin-shell-logout"
            :title="$t('common.logout')"
            @click="logout()"
          >
            {{ $t('common.logout') }}
          </button>
        </div>
      </header>

      <main class="admin__main" :data-testid="`page-${String(route.name)}`">
        <slot />
      </main>
    </div>

    <el-drawer
      v-model="menuOpen"
      data-testid="admin-menu"
      append-to-body
      direction="ltr"
      size="min(288px, 84vw)"
      :title="$t('widgets.adminShell.menuTitle')"
      :aria-label="$t('widgets.adminShell.menuTitle')"
    >
      <nav class="admin__nav">
        <RouterLink
          v-for="item in navItems"
          :key="item.routeName"
          :to="{ name: item.routeName }"
          class="admin__link admin__link--drawer"
          :data-testid="`nav-${item.routeName}`"
          active-class="admin__link--active"
          @click="menuOpen = false"
        >
          <AppIcon :name="item.icon" />
          <span>{{ $t(item.labelKey) }}</span>
        </RouterLink>
        <RouterLink
          :to="{ name: 'home' }"
          class="admin__link admin__link--drawer"
          data-testid="admin-menu-home"
          @click="menuOpen = false"
        >
          <AppIcon name="home" />
          <span>{{ $t('widgets.adminShell.goToSite') }}</span>
        </RouterLink>
      </nav>
    </el-drawer>
  </div>
</template>

<style scoped>
.admin {
  display: grid;
  grid-template-columns: 248px 1fr;
  min-height: 100vh;
  min-height: 100dvh;
  background: var(--ca-bg);
  color: var(--ca-text);
}

.admin__sidebar {
  border-right: 1px solid var(--ca-border);
  background: var(--ca-bg-deep);
  padding: 22px 16px;
  display: flex;
  flex-direction: column;
  gap: 22px;
  position: sticky;
  top: 0;
  height: 100vh;
  height: 100dvh;
}

.admin__brand {
  padding: 2px 8px;
  border-radius: var(--ca-radius-sm);
  text-decoration: none;
}

.admin__nav {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.admin__link {
  position: relative;
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 10px 12px;
  border-radius: var(--ca-radius-sm);
  color: var(--ca-text-muted);
  text-decoration: none;
  font-size: 14.5px;
  font-weight: 500;
  transition:
    background 0.15s ease,
    color 0.15s ease;
}

.admin__link--drawer {
  min-height: var(--ca-tap);
  font-size: 16px;
}

.admin__link .app-icon {
  font-size: 16px;
}

.admin__link:hover {
  background: var(--ca-surface);
  color: var(--ca-text);
}

.admin__link--active {
  background: var(--ca-surface);
  color: var(--ca-text-bright);
  font-weight: 600;
  box-shadow: var(--ca-shadow-sm);
}

.admin__link--active::before {
  content: '';
  position: absolute;
  top: 10px;
  bottom: 10px;
  left: -16px;
  width: 4px;
  border-radius: 0 var(--ca-radius-pill) var(--ca-radius-pill) 0;
  background: var(--ca-primary);
}

.admin__link--active .app-icon {
  color: var(--ca-primary-ink);
}

.admin__body {
  display: flex;
  flex-direction: column;
  min-width: 0;
}

.admin__topbar {
  display: flex;
  align-items: center;
  gap: 12px;
  justify-content: space-between;
  padding: 14px 28px;
  border-bottom: 1px solid var(--ca-border);
  background: var(--ca-glass-bg);
  backdrop-filter: blur(14px);
  -webkit-backdrop-filter: blur(14px);
  position: sticky;
  top: 0;
  z-index: 20;
}

.admin__burger {
  display: none;
  align-items: center;
  justify-content: center;
  flex: none;
  width: var(--ca-tap);
  height: var(--ca-tap);
  margin-left: -10px;
  padding: 0;
  border: none;
  border-radius: var(--ca-radius-sm);
  background: transparent;
  color: var(--ca-text);
  font-size: 22px;
  cursor: pointer;
}

.admin__home {
  margin-right: auto;
}

.admin__user {
  display: flex;
  align-items: center;
  gap: 16px;
  min-width: 0;
}

.admin__username {
  font-weight: 600;
  font-size: 14px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.admin__logout {
  flex: none;
  background: transparent;
  border: 1px solid var(--ca-border-strong);
  color: var(--ca-text-muted);
  padding: 8px 16px;
  border-radius: var(--ca-radius-pill);
  cursor: pointer;
  font-family: var(--ca-font-body);
  font-size: 13.5px;
  font-weight: 600;
}

.admin__logout:hover {
  color: var(--ca-text-bright);
  border-color: var(--ca-border-strong-2);
}

.admin__main {
  padding: 28px;
  flex: 1;
  min-width: 0;
}

@media (max-width: 1024px) {
  .admin {
    grid-template-columns: 1fr;
  }

  .admin__sidebar {
    display: none;
  }

  .admin__burger {
    display: inline-flex;
  }

  .admin__topbar {
    padding: 10px var(--ca-gutter);
    gap: 8px;
  }

  .admin__home {
    display: none;
  }

  .admin__user {
    gap: 10px;
    margin-left: auto;
  }

  .admin__main {
    padding: 20px var(--ca-gutter);
  }
}

@media (max-width: 640px) {
  .admin__username {
    display: none;
  }
}
</style>
