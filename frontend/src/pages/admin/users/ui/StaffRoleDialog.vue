<script setup lang="ts">
import { ref, watch } from 'vue'

import {
  fullName,
  STAFF_ROLES,
  staffRoleLabelKey,
  type StaffRole,
  type User,
} from '@/entities/user'
import { FormField } from '@/shared/ui/form-field'

import AdminPasswordDialog from './AdminPasswordDialog.vue'

/** Opens the dialog; each time it opens the user's current staff role is preselected. */
const visible = defineModel<boolean>('visible', { required: true })

const props = defineProps<{
  /** User whose staff role changes. */
  user: User | null
  /** Shows a loading state on the confirm button while the parent saves the staff role. */
  saving: boolean
  /** Rejection reported by the parent, such as an incorrect password; empty hides it. */
  error: string
  /** The caller reads codes from an authenticator application, so none is emailed. */
  authenticator: boolean
  /** Shows a loading state on the button that emails the code. */
  sendingCode: boolean
}>()

const emit = defineEmits<{
  /** Fired with the chosen staff role and the caller's password and code, `null` for `None`. */
  submit: [staffRole: StaffRole, currentPassword: string | null, code: string | null]
  /** Fired with the caller's password when they ask for the emailed code. */
  requestCode: [currentPassword: string]
}>()

const staffRole = ref<StaffRole>('None')

watch(visible, (open) => {
  if (open) staffRole.value = props.user?.staffRole ?? 'None'
})

function confirm(currentPassword: string, code: string): void {
  if (staffRole.value === 'None') emit('submit', 'None', null, null)
  else emit('submit', staffRole.value, currentPassword, code)
}
</script>

<template>
  <AdminPasswordDialog
    v-model:visible="visible"
    data-testid="staff-role-dialog"
    :title="$t('pages.admin.users.staffRole.header')"
    :message="$t('pages.admin.users.staffRole.message', { fullName: fullName(user ?? {}) })"
    :confirm-label="$t('pages.admin.users.staffRole.confirm')"
    input-id="staff-role-password"
    width="min(460px, 92vw)"
    :saving="saving"
    :error="error"
    :passwordless="staffRole === 'None'"
    with-code
    :authenticator="authenticator"
    :sending-code="sendingCode"
    @request-code="emit('requestCode', $event)"
    @submit="confirm"
  >
    <FormField for="staff-role" :label="$t('pages.admin.users.staffRole.label')">
      <el-select id="staff-role" v-model="staffRole" data-testid="staff-role-dialog-role">
        <el-option
          v-for="role in STAFF_ROLES"
          :key="role"
          :label="$t(staffRoleLabelKey(role))"
          :value="role"
          :data-testid="`option-${role}`"
        />
      </el-select>
    </FormField>
  </AdminPasswordDialog>
</template>
