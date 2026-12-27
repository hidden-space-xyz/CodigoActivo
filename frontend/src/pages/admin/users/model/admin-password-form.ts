import type { FormProblem, FormReading } from '@/shared/lib/form'

/** What the admin password dialog binds its inputs to. */
export interface AdminPasswordDraft {
  password: string
  code: string
}

/** A blank password and code. */
export function toAdminPasswordDraft(): AdminPasswordDraft {
  return { password: '', code: '' }
}

/**
 * Reads the admin password dialog: the password is required and sent as typed, and so is the code,
 * without the spaces around it, when the action asks for one.
 */
export function readAdminPasswordDraft(
  draft: AdminPasswordDraft,
  withCode: boolean,
): FormReading<keyof AdminPasswordDraft, AdminPasswordDraft> {
  const code = draft.code.trim()
  const problems: Partial<Record<keyof AdminPasswordDraft, FormProblem>> = {}
  if (!draft.password) {
    problems.password = 'pages.admin.users.adminPassword.form.problems.passwordRequired'
  }
  if (withCode && !code) {
    problems.code = 'pages.admin.users.adminPassword.form.problems.codeRequired'
  }
  return Object.keys(problems).length > 0
    ? { problems, value: null }
    : { problems, value: { password: draft.password, code } }
}
