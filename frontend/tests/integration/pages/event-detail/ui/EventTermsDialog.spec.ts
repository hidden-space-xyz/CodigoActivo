import { flushPromises } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import EventTermsDialog from '@/pages/event-detail/ui/EventTermsDialog.vue'
import type { EventTermsDocumentState } from '@/entities/event'
import type { TermsDialogSection } from '@/pages/event-detail/model/terms-decisions'

import { renderWithProviders, t } from '../../../../support/render'
import { richText } from '../../../../support/builders'
import { click, findButton, findDialog, textOf } from '../../../../support/dom'
import { FAKE_SIGNATURE, fakePads, resetFakePads } from '../../../../support/signature-pad-mock'

vi.mock(
  'signature_pad',
  async () => (await import('../../../../support/signature-pad-mock')).signaturePadModule,
)

const REQUIRED_DOC: EventTermsDocumentState = {
  id: 'terms-required',
  name: 'Normas del campamento',
  description: richText('Respeta a los demás.'),
  required: true,
  kind: 'Conditions',
  requiresSignature: false,
  displayOrder: 0,
  version: 1,
}

const OPTIONAL_DOC: EventTermsDocumentState = {
  id: 'terms-optional',
  name: 'Boletín informativo',
  description: richText('Recibe noticias del evento.'),
  required: false,
  kind: 'Conditions',
  requiresSignature: false,
  displayOrder: 1,
  version: 1,
}

/** Finds the checkbox input for a terms document row, however Element Plus placed the id. */
function termsCheckbox(root: ParentNode, documentId: string, personId = 'user-1'): HTMLElement {
  const id = `terms-${personId}__${documentId}`
  const checkbox = root.querySelector<HTMLElement>(`#${id} input, input#${id}`)
  if (!checkbox) throw new Error(`Terms checkbox not found: ${documentId}`)
  return checkbox
}

function selfSection(documents: readonly EventTermsDocumentState[]): TermsDialogSection {
  return {
    personId: 'user-1',
    name: 'Ada',
    self: true,
    items: documents.map((document) => ({ document, decider: 'user' })),
  }
}

function renderDialog(
  documents: readonly EventTermsDocumentState[],
  sections: readonly TermsDialogSection[] = [selfSection(documents)],
) {
  return renderWithProviders(EventTermsDialog, {
    props: { visible: true, sections },
    attach: true,
  })
}

describe('EventTermsDialog document list', () => {
  it('lists every pending document with its required/optional badge', async () => {
    await renderDialog([REQUIRED_DOC, OPTIONAL_DOC])

    const rows = [...document.body.querySelectorAll('.terms-dialog__row')]
    expect(rows).toHaveLength(2)
    expect(textOf(rows[0]?.querySelector('.terms-dialog__link') ?? null)).toBe(REQUIRED_DOC.name)
    expect(textOf(rows[0]?.querySelector('.terms-dialog__tag') ?? null)).toBe(
      t('pages.eventDetail.terms.required'),
    )
    expect(rows[0]?.querySelector('.terms-dialog__tag')?.className).toContain(
      'terms-dialog__tag--required',
    )

    expect(textOf(rows[1]?.querySelector('.terms-dialog__link') ?? null)).toBe(OPTIONAL_DOC.name)
    expect(textOf(rows[1]?.querySelector('.terms-dialog__tag') ?? null)).toBe(
      t('pages.eventDetail.terms.optional'),
    )
    expect(rows[1]?.querySelector('.terms-dialog__tag')?.className).toContain(
      'terms-dialog__tag--optional',
    )
  })
})

describe('EventTermsDialog confirmation gate', () => {
  it('points out the unchecked required documents only after trying to confirm', async () => {
    const { wrapper } = await renderDialog([REQUIRED_DOC, OPTIONAL_DOC])

    expect(document.body.querySelector('.terms-dialog__warning')).toBeNull()
    await click(findButton(t('pages.eventDetail.terms.confirm')))

    expect(wrapper.emitted('confirm')).toBeUndefined()
    const warning = document.body.querySelector('.terms-dialog__warning')
    expect(textOf(warning)).toBe(t('pages.eventDetail.terms.missingRequired'))
    expect(warning?.getAttribute('role')).toBe('alert')

    await click(termsCheckbox(document.body, REQUIRED_DOC.id))

    expect(document.body.querySelector('.terms-dialog__warning')).toBeNull()
  })

  it('forgets an earlier attempt when it opens again', async () => {
    const { wrapper } = await renderDialog([REQUIRED_DOC])
    await click(findButton(t('pages.eventDetail.terms.confirm')))
    expect(document.body.querySelector('.terms-dialog__warning')).not.toBeNull()

    await wrapper.setProps({ visible: false })
    await wrapper.setProps({ visible: true })
    await flushPromises()

    expect(document.body.querySelector('.terms-dialog__warning')).toBeNull()
  })

  it('does not require checking optional documents', async () => {
    const { wrapper } = await renderDialog([REQUIRED_DOC, OPTIONAL_DOC])
    await click(termsCheckbox(document.body, REQUIRED_DOC.id))

    await click(findButton(t('pages.eventDetail.terms.confirm')))

    expect(wrapper.emitted('confirm')).toHaveLength(1)
    expect(document.body.querySelector('.terms-dialog__warning')).toBeNull()
  })
})

describe('EventTermsDialog document preview', () => {
  it('hides the content until the document name is opened, and can be closed', async () => {
    await renderDialog([REQUIRED_DOC])

    expect(findDialog(REQUIRED_DOC.name)).toBeUndefined()
    expect(document.body.textContent).not.toContain('Respeta a los demás.')

    await click(findButton(REQUIRED_DOC.name))

    const preview = findDialog(REQUIRED_DOC.name)
    expect(preview).toBeDefined()
    expect(textOf(preview?.querySelector('.rich-text') ?? null)).toContain('Respeta a los demás.')

    await click(findButton(t('pages.eventDetail.terms.close'), preview))

    expect(findDialog(REQUIRED_DOC.name)).toBeUndefined()
  })

  it('checks the document when accepted from the preview and unchecks it when rejected', async () => {
    await renderDialog([REQUIRED_DOC])
    const checkbox = termsCheckbox(document.body, REQUIRED_DOC.id) as HTMLInputElement

    await click(findButton(REQUIRED_DOC.name))
    let preview = findDialog(REQUIRED_DOC.name)
    await click(findButton(t('pages.eventDetail.terms.accept'), preview))

    expect(findDialog(REQUIRED_DOC.name)).toBeUndefined()
    expect(checkbox.checked).toBe(true)

    await click(findButton(REQUIRED_DOC.name))
    preview = findDialog(REQUIRED_DOC.name)
    await click(findButton(t('pages.eventDetail.terms.reject'), preview))

    expect(checkbox.checked).toBe(false)
  })
})

describe('EventTermsDialog confirm decisions', () => {
  it('sends one decision per pending document: true for checked, false for unchecked optional ones', async () => {
    const { wrapper } = await renderDialog([REQUIRED_DOC, OPTIONAL_DOC])

    await click(termsCheckbox(document.body, REQUIRED_DOC.id))
    await click(findButton(t('pages.eventDetail.terms.confirm')))

    expect(wrapper.emitted('confirm')).toEqual([
      [
        {
          'user-1': [
            { termsDocumentId: REQUIRED_DOC.id, version: 1, accepted: true },
            { termsDocumentId: OPTIONAL_DOC.id, version: 1, accepted: false },
          ],
        },
      ],
    ])
  })

  it('declines an unchecked optional document when nothing is required', async () => {
    const { wrapper } = await renderDialog([OPTIONAL_DOC])

    await click(findButton(t('pages.eventDetail.terms.confirm')))

    expect(wrapper.emitted('confirm')).toEqual([
      [{ 'user-1': [{ termsDocumentId: OPTIONAL_DOC.id, version: 1, accepted: false }] }],
    ])
  })
})

describe('EventTermsDialog signatures', () => {
  const SIGNED_DOC: EventTermsDocumentState = {
    id: 'terms-signed',
    name: 'Autorización de imagen',
    description: richText('Puedes revocarla cuando quieras.'),
    required: true,
    kind: 'Conditions',
    requiresSignature: true,
    displayOrder: 2,
    version: 1,
  }

  beforeEach(() => {
    resetFakePads()
  })

  function signatureCanvas(): HTMLCanvasElement | null {
    return document.body.querySelector<HTMLCanvasElement>('.signature-pad__canvas')
  }

  it('tags the documents that ask for a signature and shows the pad only once checked', async () => {
    await renderDialog([OPTIONAL_DOC, SIGNED_DOC])

    const rows = [...document.body.querySelectorAll('.terms-dialog__row')]
    expect(textOf(rows[1] ?? null)).toContain(t('pages.eventDetail.terms.signature.tag'))
    expect(textOf(rows[0] ?? null)).not.toContain(t('pages.eventDetail.terms.signature.tag'))
    expect(signatureCanvas()).toBeNull()

    await click(termsCheckbox(document.body, SIGNED_DOC.id))

    expect(signatureCanvas()?.closest('[role="img"]')?.getAttribute('aria-label')).toBe(
      t('pages.eventDetail.terms.signature.label', { name: SIGNED_DOC.name }),
    )
  })

  it('refuses to confirm a checked document until it is signed', async () => {
    const { wrapper } = await renderDialog([SIGNED_DOC])
    await click(termsCheckbox(document.body, SIGNED_DOC.id))

    await click(findButton(t('pages.eventDetail.terms.confirm')))

    expect(wrapper.emitted('confirm')).toBeUndefined()
    expect(textOf(document.body.querySelector('.terms-dialog__warning'))).toBe(
      t('pages.eventDetail.terms.signature.missing'),
    )
    expect(signatureCanvas()?.className).toContain('signature-pad__canvas--invalid')

    fakePads[0]?.draw()
    await flushPromises()
    await click(findButton(t('pages.eventDetail.terms.confirm')))

    expect(wrapper.emitted('confirm')).toEqual([
      [
        {
          'user-1': [
            {
              termsDocumentId: SIGNED_DOC.id,
              version: 1,
              accepted: true,
              signature: FAKE_SIGNATURE,
            },
          ],
        },
      ],
    ])
  })

  it('asks for a new signature after the document is unchecked and checked again', async () => {
    const { wrapper } = await renderDialog([SIGNED_DOC])
    await click(termsCheckbox(document.body, SIGNED_DOC.id))
    fakePads[0]?.draw()
    await flushPromises()

    await click(termsCheckbox(document.body, SIGNED_DOC.id))
    await click(termsCheckbox(document.body, SIGNED_DOC.id))
    await click(findButton(t('pages.eventDetail.terms.confirm')))

    expect(wrapper.emitted('confirm')).toBeUndefined()
    expect(textOf(document.body.querySelector('.terms-dialog__warning'))).toBe(
      t('pages.eventDetail.terms.signature.missing'),
    )
  })
})

describe('EventTermsDialog household sections', () => {
  const IMAGE_DOC: EventTermsDocumentState = {
    id: 'terms-images',
    name: 'Uso de imágenes',
    description: richText('Publicaremos fotos.'),
    kind: 'Consent',
    required: false,
    requiresSignature: false,
    displayOrder: 3,
    version: 1,
  }

  const teenager: TermsDialogSection = {
    personId: 'child-1',
    name: 'Bea',
    self: false,
    items: [
      { document: REQUIRED_DOC, decider: 'user' },
      { document: IMAGE_DOC, decider: 'person' },
    ],
  }

  beforeEach(() => {
    resetFakePads()
  })

  it('names each person and tells who decides each document of a minor', async () => {
    await renderDialog([], [selfSection([REQUIRED_DOC]), teenager])

    expect([...document.body.querySelectorAll('.terms-dialog__person-name')].map(textOf)).toEqual([
      t('pages.eventDetail.terms.selfHeader'),
      'Bea',
    ])
    expect([...document.body.querySelectorAll('.terms-dialog__decider')].map(textOf)).toEqual([
      t('pages.eventDetail.terms.decidedByUser', { name: 'Bea' }),
      t('pages.eventDetail.terms.decidedByPerson', { name: 'Bea' }),
    ])
    expect(textOf(document.body.querySelector('.terms-dialog__hint'))).toBe(
      t('pages.eventDetail.terms.handOver', { name: 'Bea' }),
    )
    expect(
      termsCheckbox(document.body, REQUIRED_DOC.id, 'child-1')
        .closest('label')
        ?.getAttribute('aria-label'),
    ).toBe(
      t('pages.eventDetail.terms.checkboxLabelFor', { name: REQUIRED_DOC.name, person: 'Bea' }),
    )
    expect(
      termsCheckbox(document.body, IMAGE_DOC.id, 'child-1')
        .closest('label')
        ?.getAttribute('aria-label'),
    ).toBe(t('pages.eventDetail.terms.checkboxLabel', { name: IMAGE_DOC.name }))
  })

  it('requires the required documents of every person and sends the decisions of each', async () => {
    const { wrapper } = await renderDialog([], [selfSection([REQUIRED_DOC]), teenager])
    await click(termsCheckbox(document.body, REQUIRED_DOC.id))
    await click(findButton(t('pages.eventDetail.terms.confirm')))

    expect(wrapper.emitted('confirm')).toBeUndefined()

    await click(termsCheckbox(document.body, REQUIRED_DOC.id, 'child-1'))
    await click(termsCheckbox(document.body, IMAGE_DOC.id, 'child-1'))
    fakePads[0]?.draw()
    await flushPromises()
    await click(findButton(t('pages.eventDetail.terms.confirm')))

    expect(wrapper.emitted('confirm')).toEqual([
      [
        {
          'user-1': [{ termsDocumentId: REQUIRED_DOC.id, version: 1, accepted: true }],
          'child-1': [
            { termsDocumentId: REQUIRED_DOC.id, version: 1, accepted: true },
            {
              termsDocumentId: IMAGE_DOC.id,
              version: 1,
              accepted: true,
              signature: FAKE_SIGNATURE,
            },
          ],
        },
      ],
    ])
  })

  it('asks the minor to sign each consent they accept before confirming', async () => {
    const { wrapper } = await renderDialog([], [teenager])
    const rows = [...document.body.querySelectorAll('.terms-dialog__row')]
    expect(textOf(rows[1] ?? null)).toContain(t('pages.eventDetail.terms.signature.tag'))
    expect(textOf(rows[0] ?? null)).not.toContain(t('pages.eventDetail.terms.signature.tag'))

    await click(termsCheckbox(document.body, REQUIRED_DOC.id, 'child-1'))
    await click(termsCheckbox(document.body, IMAGE_DOC.id, 'child-1'))
    await click(findButton(t('pages.eventDetail.terms.confirm')))

    expect(wrapper.emitted('confirm')).toBeUndefined()
    expect(textOf(document.body.querySelector('.terms-dialog__warning'))).toBe(
      t('pages.eventDetail.terms.signature.missing'),
    )
  })
})
