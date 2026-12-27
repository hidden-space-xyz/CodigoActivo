import { describe, expect, it } from 'vitest'

import { readAdminPasswordDraft } from '@/pages/admin/users/model/admin-password-form'

describe('readAdminPasswordDraft', () => {
  it('sends the password as typed and the code without spaces around it', () => {
    expect(readAdminPasswordDraft({ password: ' Str0ngPass!23 ', code: ' 482913 ' }, true)).toEqual(
      {
        problems: {},
        value: { password: ' Str0ngPass!23 ', code: '482913' },
      },
    )
  })

  it('requires a password, and a code only when the action asks for one', () => {
    const password = 'pages.admin.users.adminPassword.form.problems.passwordRequired'
    const code = 'pages.admin.users.adminPassword.form.problems.codeRequired'

    expect(readAdminPasswordDraft({ password: '', code: '' }, false)).toEqual({
      problems: { password },
      value: null,
    })
    expect(readAdminPasswordDraft({ password: '', code: ' ' }, true)).toEqual({
      problems: { password, code },
      value: null,
    })
  })
})
