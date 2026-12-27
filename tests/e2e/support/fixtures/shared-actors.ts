import {
  changeUserType,
  designatePrivacyOfficer,
  findUser,
  grantStaffRole,
  registerAccount,
  resetPassword,
  signIn,
  type Account,
} from '../api/accounts'
import { ApiRequestError, type ApiClient } from '../api/api-client'
import { PASSWORD } from '../config/environment'
import type { Mailbox } from '../mail/mailbox'
import { accountOf } from './actors'

/**
 * Signs `email` in with the suite's password, first setting it through a password reset when the
 * account does not have it yet, as the initial administrator after a fresh start.
 */
export async function takeOver(api: ApiClient, mailbox: Mailbox, email: string): Promise<Account> {
  const credentials = { email, password: PASSWORD }
  try {
    await signIn(api, mailbox, credentials)
  } catch (error) {
    if (!(error instanceof ApiRequestError) || error.code !== 'InvalidCredentials') throw error
    await resetPassword(api, mailbox, credentials)
    await signIn(api, mailbox, credentials)
  }
  return accountOf(api, PASSWORD)
}

/**
 * Has the initial administrator make `email` a member and an administrator, registering it first
 * when nobody has it, and returns its id and whether it is designated for data protection.
 */
async function ensureAdministrator(
  initialAdmin: ApiClient,
  api: ApiClient,
  mailbox: Mailbox,
  email: string,
): Promise<{ id: string; isPrivacyOfficer: boolean }> {
  const existing = await findUser(initialAdmin, email)
  const id = existing?.id ?? (await registerAccount(api, mailbox, { label: 'admin', email })).id
  if (!existing?.staffRole) {
    await changeUserType(initialAdmin, id, 'member')
    await grantStaffRole(initialAdmin, mailbox, id, 'Administrator')
  }
  return { id, isPrivacyOfficer: existing?.isPrivacyOfficer ?? false }
}

/** Signs `email` in on `api`, making it an administrator first when it is not one yet. */
export async function takeOverAdministrator(
  initialAdmin: ApiClient,
  api: ApiClient,
  mailbox: Mailbox,
  email: string,
): Promise<Account> {
  await ensureAdministrator(initialAdmin, api, mailbox, email)
  return takeOver(api, mailbox, email)
}

/**
 * Signs `email` in on `api`, making it an administrator and designating it for data protection
 * first when it is not the privacy officer yet.
 */
export async function takeOverPrivacyOfficer(
  initialAdmin: ApiClient,
  api: ApiClient,
  mailbox: Mailbox,
  email: string,
): Promise<Account> {
  const { id, isPrivacyOfficer } = await ensureAdministrator(initialAdmin, api, mailbox, email)
  if (!isPrivacyOfficer) await designatePrivacyOfficer(initialAdmin, mailbox, id)
  return takeOver(api, mailbox, email)
}
