import { flushPromises } from '@vue/test-utils'
import { ElColorPicker } from 'element-plus'
import { describe, expect, it, vi } from 'vitest'

import EventCategoriesSection from '@/pages/admin/catalogs/ui/EventCategoriesSection.vue'
import type { EventCategoryTypeResponse } from '@/shared/api/generated/models'

import { setMediaQueryMatches } from '../../../../../support/media'
import { renderWithProviders, t } from '../../../../../support/render'
import { apiError, http, HttpResponse, paged, server } from '../../../../../support/server'
import { buildEventCategoryType } from '../../../../../support/builders'
import {
  acceptMessageBox,
  click,
  dismissDialog,
  expectNotification,
  findButton,
  inputValue,
  isDialogOpen,
  openDialog,
  queryOf,
  typeInto,
} from '../../../../../support/dom'
import { ColumnSearch } from '@/shared/ui/column-filter'
import { SearchInput } from '@/shared/ui/search-input'

const NEW_TITLE = 'pages.admin.catalogs.eventCategories.form.newHeader'
const EDIT_TITLE = 'pages.admin.catalogs.eventCategories.form.editHeader'

function serveCategories(items: EventCategoryTypeResponse[] = [buildEventCategoryType()]) {
  const urls: string[] = []
  server.use(
    http.get('/api/events/categoryType', ({ request }) => {
      urls.push(request.url)
      return HttpResponse.json(paged(items))
    }),
  )
  return urls
}

async function renderSection() {
  return renderWithProviders(EventCategoriesSection, { attach: true })
}

describe('EventCategoriesSection', () => {
  it('lists categories sorted by name with their color tag', async () => {
    const urls = serveCategories()

    const { wrapper } = await renderSection()

    expect(queryOf(urls[0] ?? '')).toEqual({ page: '1', pageSize: '25', sort: 'name' })
    expect(wrapper.find('th .caret-wrapper').attributes('aria-label')).toContain(t('common.name'))

    const row = wrapper.find('.el-table__body tr')
    const tag = row.find('.category-cell .color-tag')
    expect(tag.text()).toBe('Workshop')
    expect(tag.attributes('title')).toBe('Workshop')
    expect(tag.classes()).toContain('color-tag--truncate')
    expect(row.find('.category-cell__hex').text()).toBe('#FF0000')
  })

  it('offers edit and delete as inline row buttons', async () => {
    serveCategories()
    const { wrapper } = await renderSection()

    const row = wrapper.find('.el-table__body tr')
    const buttons = row.findAll('.row-actions__button')
    expect(buttons.map((button) => button.attributes('aria-label'))).toEqual([
      t('common.edit'),
      t('common.delete'),
    ])
    expect(buttons[1]?.classes()).toContain('row-actions__button--danger')
    expect(row.find('.row-actions__more').exists()).toBe(false)
  })

  it('pins the name column on wide screens only', async () => {
    serveCategories()
    const wide = await renderSection()
    expect(wide.wrapper.find('td.el-table-fixed-column--left').exists()).toBe(true)
    wide.wrapper.unmount()

    setMediaQueryMatches((query) => query === '(max-width: 640px)')
    const narrow = await renderSection()
    expect(narrow.wrapper.find('.el-table__body tr').exists()).toBe(true)
    expect(narrow.wrapper.find('td.el-table-fixed-column--left').exists()).toBe(false)
  })

  it('shows empty and error states', async () => {
    serveCategories([])
    const empty = await renderSection()
    expect(empty.wrapper.text()).toContain(t('pages.admin.catalogs.eventCategories.empty.none'))
    empty.wrapper.unmount()

    server.use(http.get('/api/events/categoryType', () => apiError(500)))
    const failed = await renderSection()
    await vi.waitFor(() =>
      expect(failed.wrapper.text()).toContain(
        t('pages.admin.catalogs.eventCategories.empty.error'),
      ),
    )
  })

  it('filters by name from the toolbar search without a chip', async () => {
    const urls = serveCategories()
    const { wrapper } = await renderSection()

    expect(wrapper.findAllComponents(ColumnSearch)).toHaveLength(0)
    const search = wrapper.findComponent(SearchInput)
    expect(search.props('label')).toBe(t('common.searchByName'))
    search.vm.$emit('update:modelValue', 'work')

    await vi.waitFor(() =>
      expect(queryOf(urls.at(-1) ?? '')).toEqual({
        page: '1',
        pageSize: '25',
        sort: 'name',
        name: 'work',
      }),
    )
    expect(wrapper.find('.filter-chip').exists()).toBe(false)
    expect(wrapper.find('.data-table__clear').exists()).toBe(true)
  })

  it('creates a category with the default color and a picked color', async () => {
    serveCategories([])
    const bodies: unknown[] = []
    server.use(
      http.post('/api/events/categoryType', async ({ request }) => {
        bodies.push(await request.json())
        return HttpResponse.json(buildEventCategoryType(), { status: 201 })
      }),
    )
    const { wrapper } = await renderSection()

    await click(findButton(t('pages.admin.catalogs.eventCategories.newButton')))
    let dialog = openDialog(t(NEW_TITLE))
    expect(dialog.textContent).toContain('#6366F1')
    expect(dialog.textContent).toContain(t('entities.eventCategory.fields.example'))
    await typeInto('#event-category-name', '  Talk ')
    await click(findButton(t('common.save'), dialog))

    await expectNotification(t('pages.admin.catalogs.eventCategories.toasts.created'))
    await vi.waitFor(() => expect(isDialogOpen(t(NEW_TITLE))).toBe(false))

    await click(findButton(t('pages.admin.catalogs.eventCategories.newButton')))
    dialog = openDialog(t(NEW_TITLE))
    expect(inputValue('#event-category-name')).toBe('')
    await typeInto('#event-category-name', 'Meetup')
    wrapper.findComponent(ElColorPicker).vm.$emit('update:modelValue', '00FF00')
    await flushPromises()
    expect(dialog.textContent).toContain('#00FF00')
    await click(findButton(t('common.save'), dialog))

    await vi.waitFor(() => expect(bodies).toHaveLength(2))
    expect(bodies).toEqual([
      { name: 'Talk', color: '#6366F1' },
      { name: 'Meetup', color: '#00FF00' },
    ])
  })

  it('falls back to the default color when the picker is cleared', async () => {
    serveCategories([buildEventCategoryType()])
    let body: unknown
    server.use(
      http.put('/api/events/categoryType/:id', async ({ request }) => {
        body = await request.json()
        return new HttpResponse(null, { status: 204 })
      }),
    )
    const { wrapper } = await renderSection()

    await click(findButton(t('common.edit')))
    const dialog = openDialog(t(EDIT_TITLE))
    expect(inputValue('#event-category-name')).toBe('Workshop')
    wrapper.findComponent(ElColorPicker).vm.$emit('update:modelValue', null)
    await click(findButton(t('common.save'), dialog))

    await expectNotification(t('pages.admin.catalogs.eventCategories.toasts.updated'))
    expect(body).toEqual({ name: 'Workshop', color: '#6366F1' })
  })

  it('requires a name', async () => {
    serveCategories([])
    let posted = false
    server.use(
      http.post('/api/events/categoryType', () => {
        posted = true
        return HttpResponse.json(buildEventCategoryType())
      }),
    )
    await renderSection()

    await click(findButton(t('pages.admin.catalogs.eventCategories.newButton')))
    const dialog = openDialog(t(NEW_TITLE))
    await typeInto('#event-category-name', '   ')
    await click(findButton(t('common.save'), dialog))

    expect(dialog.querySelector('.ca-invalid')).not.toBeNull()
    expect(posted).toBe(false)
    expect(isDialogOpen(t(NEW_TITLE))).toBe(true)
  })

  it('closes the dialog on cancel', async () => {
    serveCategories([])
    const { wrapper } = await renderSection()

    await click(findButton(t('pages.admin.catalogs.eventCategories.newButton')))
    await click(findButton(t('common.cancel'), openDialog(t(NEW_TITLE))))
    await vi.waitFor(() => expect(isDialogOpen(t(NEW_TITLE))).toBe(false))

    await click(findButton(t('pages.admin.catalogs.eventCategories.newButton')))
    await dismissDialog(wrapper, t(NEW_TITLE))
    await vi.waitFor(() => expect(isDialogOpen(t(NEW_TITLE))).toBe(false))
  })

  it('reports create and update failures', async () => {
    serveCategories([buildEventCategoryType()])
    server.use(
      http.post('/api/events/categoryType', () => apiError(500)),
      http.put('/api/events/categoryType/:id', () => apiError(500)),
    )
    await renderSection()

    await click(findButton(t('pages.admin.catalogs.eventCategories.newButton')))
    await typeInto('#event-category-name', 'Talk')
    await click(findButton(t('common.save'), openDialog(t(NEW_TITLE))))
    await vi.waitFor(() =>
      expect(document.body.querySelectorAll('.el-notification--error')).toHaveLength(1),
    )
    await click(findButton(t('common.cancel'), openDialog(t(NEW_TITLE))))

    await click(findButton(t('common.edit')))
    await click(findButton(t('common.save'), openDialog(t(EDIT_TITLE))))
    await vi.waitFor(() =>
      expect(document.body.querySelectorAll('.el-notification--error')).toHaveLength(2),
    )
    expect(isDialogOpen(t(EDIT_TITLE))).toBe(true)
  })

  it('deletes a category after confirmation', async () => {
    serveCategories([buildEventCategoryType()])
    const deleted: string[] = []
    server.use(
      http.delete('/api/events/categoryType/:id', ({ params }) => {
        deleted.push(String(params.id))
        return new HttpResponse(null, { status: 204 })
      }),
    )
    await renderSection()

    await click(findButton(t('common.delete')))
    await acceptMessageBox()

    await expectNotification(t('pages.admin.catalogs.eventCategories.toasts.deleted'))
    expect(deleted).toEqual(['category-1'])
  })

  it('reports delete failures', async () => {
    serveCategories([buildEventCategoryType()])
    const attempted: string[] = []
    server.use(
      http.delete('/api/events/categoryType/:id', ({ params }) => {
        attempted.push(String(params.id))
        return apiError(500)
      }),
    )
    await renderSection()

    await click(findButton(t('common.delete')))
    await acceptMessageBox()
    await expectNotification(t('common.error'))
    expect(attempted).toEqual(['category-1'])
  })
})
