import { flushPromises } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'

import AdminPasswordDialog from '@/pages/admin/users/ui/AdminPasswordDialog.vue'

import { renderWithProviders, t } from '../../../../../support/render'
import { click, findButton, inputValue, openDialog, typeInto } from '../../../../../support/dom'

const TITLE = 'Restablecer'
const MESSAGE = 'Vas a restablecer la verificación de Ada Lovelace.'
const CONFIRM = 'Restablecer ahora'

async function renderDialog(error = '', extra: { passwordless?: boolean; slot?: string } = {}) {
  const rendered = await renderWithProviders(AdminPasswordDialog, {
    ...(extra.slot ? { slots: { default: extra.slot } } : {}),
    props: {
      passwordless: extra.passwordless ?? false,
      visible: false,
      title: TITLE,
      message: MESSAGE,
      confirmLabel: CONFIRM,
      inputId: 'reset-two-factor-password',
      width: 'min(460px, 92vw)',
      saving: false,
      error,
    },
    attach: true,
  })
  await rendered.wrapper.setProps({ visible: true })
  await flushPromises()
  return { ...rendered, dialog: openDialog(TITLE) }
}

describe('AdminPasswordDialog', () => {
  it('explains the action, requires the password and emits it', async () => {
    const { wrapper, dialog } = await renderDialog()

    expect(dialog.textContent).toContain(MESSAGE)
    await click(findButton(CONFIRM, dialog))
    expect(dialog.textContent).toContain(
      t('pages.admin.users.adminPassword.form.problems.passwordRequired'),
    )
    expect(wrapper.emitted('submit')).toBeUndefined()

    await typeInto('#reset-two-factor-password', 'Str0ngPass!23')
    await click(findButton(CONFIRM, dialog))

    expect(wrapper.emitted('submit')).toEqual([['Str0ngPass!23', '']])
  })

  it('links the password error to the input so screen readers announce it', async () => {
    const { dialog } = await renderDialog(t('errors.UserCurrentPasswordIncorrect'))
    const input = dialog.querySelector('#reset-two-factor-password')

    expect(input?.getAttribute('aria-invalid')).toBe('true')
    expect(input?.getAttribute('aria-describedby')).toBe('reset-two-factor-password-error')
    expect(dialog.querySelector('#reset-two-factor-password-error')?.textContent.trim()).toBe(
      t('errors.UserCurrentPasswordIncorrect'),
    )
  })

  it('shows the parent error, and clears the password whenever it reopens', async () => {
    const { wrapper, dialog } = await renderDialog(t('errors.UserCurrentPasswordIncorrect'))
    expect(dialog.textContent).toContain(t('errors.UserCurrentPasswordIncorrect'))

    await typeInto('#reset-two-factor-password', 'secret')
    await click(findButton(t('common.cancel'), dialog))
    expect(wrapper.emitted('update:visible')).toEqual([[false]])

    await wrapper.setProps({ visible: false })
    await wrapper.setProps({ visible: true })
    await flushPromises()

    expect(inputValue('#reset-two-factor-password')).toBe('')
  })

  it('shows the fields of the action and confirms one that needs no password at once', async () => {
    const { wrapper, dialog } = await renderDialog('', {
      passwordless: true,
      slot: '<p class="choice">Sin cargo</p>',
    })

    expect(dialog.querySelector('.choice')?.textContent).toBe('Sin cargo')
    expect(dialog.querySelector('#reset-two-factor-password')).toBeNull()
    await click(findButton(CONFIRM, dialog))

    expect(wrapper.emitted('submit')).toEqual([['', '']])
  })
})
