import { mutationOptions } from '@tanstack/vue-query'

import type { StaffRole } from '../model/staff-role'
import { userKeys } from './queries'
import {
  changeUserTypeRequest,
  deleteUserRequest,
  designatePrivacyOfficerRequest,
  resetUserTwoFactorRequest,
  setUserStaffRoleRequest,
} from './requests'

/** Mutation options of users; each one refreshes every user query once it succeeds. */
export const userMutations = {
  remove: () =>
    mutationOptions({
      mutationFn: (id: string) => deleteUserRequest(id),
      meta: { invalidates: [userKeys.all] },
    }),
  changeType: () =>
    mutationOptions({
      mutationFn: ({ id, userTypeId }: { id: string; userTypeId: string }) =>
        changeUserTypeRequest(id, userTypeId),
      meta: { invalidates: [userKeys.all] },
    }),
  /** Gives a staff role with both factors of the superadministrator, or removes it without them. */
  setStaffRole: () =>
    mutationOptions({
      mutationFn: ({
        id,
        staffRole,
        currentPassword,
        code,
      }: {
        id: string
        staffRole: StaffRole
        currentPassword: string | null
        code: string | null
      }) => setUserStaffRoleRequest(id, staffRole, currentPassword, code),
      meta: { invalidates: [userKeys.all] },
    }),
  /** Moves the data protection designation to a user with both factors of the superadministrator. */
  designatePrivacyOfficer: () =>
    mutationOptions({
      mutationFn: ({
        id,
        currentPassword,
        code,
      }: {
        id: string
        currentPassword: string
        code: string
      }) => designatePrivacyOfficerRequest(id, currentPassword, code),
      meta: { invalidates: [userKeys.all] },
    }),
  /** Returns a user's second factor to email with the signed-in admin's password. */
  resetTwoFactor: () =>
    mutationOptions({
      mutationFn: ({ id, currentPassword }: { id: string; currentPassword: string }) =>
        resetUserTwoFactorRequest(id, currentPassword),
      meta: { invalidates: [userKeys.all] },
    }),
}
