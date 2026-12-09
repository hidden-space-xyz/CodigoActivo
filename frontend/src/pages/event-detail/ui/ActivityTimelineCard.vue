<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { signupStatusTagType, type ActivityRole } from '@/entities/activity'

import type { TimelineActivity } from '../model/types'
import { formatTimeRange } from '@/shared/lib/date'
import { ActionButton } from '@/shared/ui/action-button'
import { AppIcon } from '@/shared/ui/app-icon'
import { BrandButton } from '@/shared/ui/brand-button'

const props = defineProps<{
  /** Activity shown on the card, including the user's and household's signups. */
  activity: TimelineActivity
  /** Roles the current user may take; a single role is preselected and hides the selector. */
  roles: readonly ActivityRole[]
  /** Signup roles are still loading; shows a loading note or spins the household button. */
  rolesLoading: boolean
  /** A signup request for this activity is in flight; disables and spins its actions. */
  busy: boolean
  /** Whether a user is signed in; otherwise the card only offers a login button. */
  authenticated: boolean
  /** Whether the current user may sign up or withdraw right now. */
  signupOpen: boolean
  /** Signup is closed only because early signup is reserved to members and sponsors. */
  earlyOnly?: boolean
  /** The user manages household members, so signups go through the household dialog. */
  hasHousehold: boolean
  /**
   * People the household dialog offers, the user included; once all are signed up, a note replaces
   * the household button.
   */
  householdSize?: number
  /** Day of the timeline group; the schedule omits the date when the activity starts that day. */
  referenceDate?: Date | null
}>()
const emit = defineEmits<{
  /** Fired with the chosen role id when the user signs themselves up. */
  signup: [roleId: string]
  /** Fired when the user withdraws their own signup. */
  unassign: []
  /** Fired with the user id of a listed household signup to withdraw it, the user's own too. */
  unassignMember: [userId: string]
  /** Fired to open the household signup dialog for this activity. */
  household: []
  /** Fired when an anonymous visitor asks to sign in before signing up. */
  login: []
}>()

const { t } = useI18n()

const selectedRoleId = ref('')

watch(
  () => props.roles,
  (roles) => {
    if (roles.length === 1) selectedRoleId.value = roles[0]?.id ?? ''
  },
  { immediate: true },
)

const open = computed(() => props.signupOpen && !props.activity.started)
const householdComplete = computed(
  () =>
    (props.householdSize ?? 0) > 0 && props.activity.household.length >= (props.householdSize ?? 0),
)

const closedMessage = computed(() => {
  if (props.activity.started) return t('pages.eventDetail.card.activityStarted')
  return props.earlyOnly
    ? t('pages.eventDetail.card.earlySignupOnly')
    : t('pages.eventDetail.card.signupClosed')
})
const lockedMessage = computed(() =>
  props.activity.started
    ? t('pages.eventDetail.card.activityStarted')
    : t('pages.eventDetail.card.signupEnded'),
)

const selectedRoleHighDemand = computed(
  () =>
    props.authenticated &&
    open.value &&
    !props.hasHousehold &&
    !props.activity.assignment &&
    !!selectedRoleId.value &&
    props.activity.highDemandRoleIds.includes(selectedRoleId.value),
)

function scheduleLabel(): string {
  return formatTimeRange(props.activity.start, props.activity.end, props.referenceDate)
}

function onSignup(): void {
  if (selectedRoleId.value) emit('signup', selectedRoleId.value)
}
</script>

<template>
  <article
    data-testid="activity-card"
    class="act"
    :class="{ 'act--mine': activity.assignment || activity.household.length }"
  >
    <div class="act__head">
      <h4 class="act__title">{{ activity.title }}</h4>
      <el-tag
        v-if="!hasHousehold && activity.assignment"
        data-testid="activity-card-status"
        :type="signupStatusTagType(activity.assignment.status)"
      >
        {{ activity.assignment.status }}
      </el-tag>
    </div>

    <div class="act__time"><AppIcon name="clock" /> {{ scheduleLabel() }}</div>

    <div class="act__meta">
      <AppIcon name="map-marker" />
      <span>{{ activity.modality }} · {{ activity.location }}</span>
    </div>

    <p class="act__desc">{{ activity.description }}</p>

    <ul v-if="hasHousehold && activity.household.length" class="act__members">
      <li
        v-for="member in activity.household"
        :key="member.userId"
        data-testid="activity-card-member"
        class="act__member"
      >
        <span class="act__member-info">
          <b>{{ member.name }}</b> · {{ member.roleName }}
          <el-tag :type="signupStatusTagType(member.status)" class="act__member-tag">
            {{ member.status }}
          </el-tag>
        </span>
        <button
          v-if="open"
          data-testid="activity-card-member-withdraw"
          type="button"
          class="act__member-remove"
          :aria-label="$t('pages.eventDetail.card.unassignMember')"
          :title="$t('pages.eventDetail.card.unassignMember')"
          :disabled="busy"
          @click="emit('unassignMember', member.userId)"
        >
          ✕
        </button>
      </li>
    </ul>

    <p v-if="selectedRoleHighDemand" data-testid="activity-card-high-demand" class="act__demand">
      <AppIcon name="exclamation-triangle" />
      <span>{{ $t('pages.eventDetail.highDemandWarning') }}</span>
    </p>

    <div class="act__actions">
      <template v-if="!authenticated">
        <BrandButton data-testid="activity-card-login" variant="ghost" @click="emit('login')">
          {{ $t('pages.eventDetail.card.loginToSignup') }}
        </BrandButton>
      </template>

      <template v-else-if="hasHousehold">
        <template v-if="!open">
          <span
            v-if="!activity.household.length || activity.started"
            data-testid="activity-card-note"
            class="act__note"
          >
            {{ closedMessage }}
          </span>
        </template>
        <span v-else-if="householdComplete" data-testid="activity-card-note" class="act__note">
          {{ $t('pages.eventDetail.household.allInscribed') }}
        </span>
        <ActionButton
          v-else
          data-testid="activity-card-household"
          :label="
            activity.household.length
              ? $t('pages.eventDetail.card.enrollAnother')
              : $t('pages.eventDetail.card.enrollFamily')
          "
          type="primary"
          size="small"
          :loading="busy || rolesLoading"
          @click="emit('household')"
        />
      </template>

      <template v-else-if="activity.assignment">
        <span data-testid="activity-card-note" class="act__note">
          {{ $t('pages.eventDetail.card.enrolledAs', { role: activity.assignment.roleName }) }}
        </span>
        <ActionButton
          v-if="open"
          data-testid="activity-card-withdraw"
          :label="$t('pages.eventDetail.card.unassignSelf')"
          size="small"
          :loading="busy"
          @click="emit('unassign')"
        />
        <span v-else data-testid="activity-card-note" class="act__note">{{ lockedMessage }}</span>
      </template>
      <template v-else-if="!open">
        <span data-testid="activity-card-note" class="act__note">{{ closedMessage }}</span>
      </template>
      <template v-else>
        <span v-if="rolesLoading" data-testid="activity-card-note" class="act__note">{{
          $t('pages.eventDetail.card.loadingRoles')
        }}</span>
        <span v-else-if="roles.length === 0" data-testid="activity-card-note" class="act__note">
          {{ $t('pages.eventDetail.activities.rolesLoadError') }}
        </span>
        <template v-else>
          <el-select
            v-if="roles.length > 1"
            v-model="selectedRoleId"
            data-testid="activity-card-role"
            :placeholder="$t('pages.eventDetail.chooseRole')"
            class="act__role-select"
          >
            <el-option
              v-for="role in roles"
              :key="role.id"
              :data-testid="`option-${role.id}`"
              :label="role.name"
              :value="role.id"
            />
          </el-select>
          <ActionButton
            data-testid="activity-card-sign-up"
            :label="$t('pages.eventDetail.card.enrollSelf')"
            type="primary"
            size="small"
            :loading="busy"
            :disabled="!selectedRoleId"
            @click="onSignup"
          />
        </template>
      </template>
    </div>
  </article>
</template>

<style scoped>
.act {
  display: flex;
  flex-direction: column;
  gap: 10px;
  background: var(--ca-surface);
  border: 1px solid var(--ca-border-soft);
  border-radius: var(--ca-radius-md);
  padding: 16px 18px;
}

.act--mine {
  border-color: var(--ca-primary);
  background: var(--ca-primary-soft);
}

.act__head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
}

.act__title {
  font-family: var(--ca-font-display);
  font-weight: 600;
  font-size: 17px;
  line-height: 1.2;
  color: var(--ca-text-bright);
}

.act__time {
  display: flex;
  align-items: center;
  gap: 7px;
  font-variant-numeric: tabular-nums;
  font-size: 12.5px;
  color: var(--ca-text-muted);
}

.act__meta {
  display: flex;
  align-items: center;
  gap: 7px;
  font-size: 13px;
  color: var(--ca-text-muted);
}

.act__desc {
  margin: 0;
  font-size: 14px;
  line-height: 1.5;
  color: var(--ca-text);
  white-space: pre-line;
}

.act__demand {
  display: flex;
  align-items: flex-start;
  gap: 8px;
  margin: 0;
  padding: 8px 10px;
  border-radius: var(--ca-radius-sm);
  background: var(--ca-warning-soft);
  color: var(--ca-warning-ink);
  font-size: 13px;
  line-height: 1.45;
}

.act__demand .app-icon {
  margin-top: 2px;
  font-size: 13px;
}

.act__members {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.act__member {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  background: var(--ca-bg-elevated);
  border: 1px solid var(--ca-border-soft);
  border-radius: var(--ca-radius-sm);
  padding: 7px 10px;
  font-size: 13px;
  color: var(--ca-text);
}

.act__member-info {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
  min-width: 0;
}

.act__member-tag {
  transform: scale(0.85);
  transform-origin: left center;
}

.act__member-remove {
  flex-shrink: 0;
  width: 24px;
  height: 24px;
  border-radius: 7px;
  border: 1px solid var(--ca-border-strong);
  background: var(--ca-surface);
  color: var(--ca-text-muted);
  cursor: pointer;
  font-size: 12px;
  line-height: 1;
}

.act__member-remove:disabled {
  opacity: 0.5;
  cursor: default;
}

.act__member-remove:hover:not(:disabled) {
  color: var(--ca-text-bright);
  border-color: var(--ca-danger);
}

.act__actions {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 10px;
  margin-top: 2px;
}

.act__role-select {
  min-width: 150px;
  width: auto;
  max-width: 100%;
}

.act__note {
  font-size: 13px;
  color: var(--ca-text-muted);
}
@media (pointer: coarse) {
  .act__member-remove {
    width: 34px;
    height: 34px;
    font-size: 14px;
  }
}

@media (max-width: 640px) {
  .act__actions :deep(.el-button) {
    flex: 1 1 auto;
  }

  .act__role-select {
    min-width: 0;
    width: 100%;
  }
}
</style>
