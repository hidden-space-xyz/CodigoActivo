import { flushPromises } from '@vue/test-utils'
import { ElButton, ElSelect } from 'element-plus'
import { describe, expect, it, vi } from 'vitest'

import { elementPlusLocale } from '@/app/config/element-plus-locale'
import { ResourcesPage } from '@/pages/admin/resources'
import ResourceFormDialog from '@/pages/admin/resources/ui/ResourceFormDialog.vue'
import type { ResourceListItemResponse } from '@/shared/api/generated/models'

import { setMediaQueryMatches } from '../../../../../support/media'
import { renderApp, renderWithProviders, t } from '../../../../../support/render'
import { apiError, http, HttpResponse, paged, server } from '../../../../../support/server'
import {
  buildResourceResponse,
  externalType,
  internalType,
  omit,
} from '../../../../../support/builders'
import {
  acceptMessageBox,
  click,
  dismissDialog,
  expectNotification,
  findButton,
  findButtons,
  isDialogOpen,
  openDialog,
  pickFiles,
  queryOf,
  tp,
  typeInto,
} from '../../../../../support/dom'
import { ColumnFilterDate, ColumnFilterSelect, ColumnSearch } from '@/shared/ui/column-filter'

function listItem(overrides: Partial<ResourceListItemResponse> = {}): ResourceListItemResponse {
  return { ...omit(buildResourceResponse(), 'description'), ...overrides }
}

function serveResources(items: ResourceListItemResponse[] = [listItem()]) {
  const urls: string[] = []
  server.use(
    http.get('/api/resources', ({ request }) => {
      urls.push(request.url)
      return HttpResponse.json(paged(items))
    }),
    http.get('/api/resources/types', () => HttpResponse.json([internalType, externalType])),
  )
  return urls
}

/** Detail handler that leaves `/api/resources/types` (same route shape) to the catalog response. */
function detail(resolver: () => Response | Promise<Response>) {
  return http.get('/api/resources/:id', ({ params }) =>
    params.id === 'types' ? HttpResponse.json([internalType, externalType]) : resolver(),
  )
}

async function renderPage() {
  return renderWithProviders(ResourcesPage, { attach: true })
}

describe('admin resources page', () => {
  it('lists resources newest first with type, url and creation date', async () => {
    const urls = serveResources([
      listItem({ url: 'https://vuejs.org', type: externalType }),
      listItem({ id: 'resource-2', title: 'Untyped', subtitle: '', url: null, type: internalType }),
    ])

    const { wrapper } = await renderPage()

    expect(queryOf(urls[0] ?? '')).toEqual({ page: '1', pageSize: '25', sort: '-createdAt' })
    expect(wrapper.find('.data-table__count').text()).toBe(tp('table.results', 2))
    const rows = wrapper.findAll('.el-table__body tr')
    expect(rows).toHaveLength(2)
    expect(rows[0]?.find('.table-primary-cell__title').text()).toBe('Guía de Python')
    expect(rows[0]?.find('.table-primary-cell__subtitle').text()).toBe('Primeros pasos')
    expect(rows[0]?.find('.table-primary-cell__leading .list-thumb--table').exists()).toBe(true)
    expect(rows[0]?.find('.list-thumb img').attributes('alt')).toBe('')
    expect(rows[0]?.find('.color-tag--dot').text()).toBe('Enlace')
    const link = rows[0]?.find('a')
    expect(link?.attributes('href')).toBe('https://vuejs.org')
    expect(link?.attributes('target')).toBe('_blank')
    expect(link?.find('.external-link__text').text()).toBe('vuejs.org')
    expect(rows[0]?.text()).toMatch(/2026/)
    expect(rows[0]?.find('.row-actions__more').exists()).toBe(false)
    expect(findButtons(t('common.edit'), rows[0]?.element)).toHaveLength(1)
    expect(findButtons(t('common.delete'), rows[0]?.element)).toHaveLength(1)
    expect(rows[1]?.find('.table-primary-cell__subtitle').exists()).toBe(false)
    expect(rows[1]?.find('.color-tag--dot').text()).toBe('Artículo')
    expect(rows[1]?.find('a').exists()).toBe(false)
    expect(rows[1]?.text()).toContain('—')
    expect(
      wrapper
        .findAll('.el-table__header .caret-wrapper')
        .map((sort) => sort.attributes('aria-label')),
    ).toEqual(
      [
        t('common.title'),
        t('pages.admin.resources.columns.type'),
        t('pages.admin.resources.columns.url'),
        t('pages.admin.resources.columns.created'),
      ].map((column) => elementPlusLocale.el.table.sortLabel.replace('{column}', column)),
    )
  })

  it('pins the title column on wide screens only', async () => {
    serveResources()
    const wide = await renderPage()
    expect(wide.wrapper.find('td.el-table-fixed-column--left .table-primary-cell').exists()).toBe(
      true,
    )
    wide.wrapper.unmount()

    setMediaQueryMatches((query) => query === '(max-width: 640px)')
    const narrow = await renderPage()
    expect(narrow.wrapper.find('.table-primary-cell').exists()).toBe(true)
    expect(narrow.wrapper.find('td.el-table-fixed-column--left').exists()).toBe(false)
  })

  it('renders through the application router for admins', async () => {
    serveResources()

    const { wrapper } = await renderApp('/admin/resources', {
      user: { staffRole: 'Administrator' },
    })

    await vi.waitFor(() => expect(wrapper.text()).toContain('Guía de Python'))
  })

  it('shows empty and error states', async () => {
    serveResources([])
    const empty = await renderPage()
    expect(empty.wrapper.text()).toContain(t('pages.admin.resources.empty.none'))
    empty.wrapper.unmount()

    server.use(http.get('/api/resources', () => apiError(500)))
    const failed = await renderPage()
    await vi.waitFor(() =>
      expect(failed.wrapper.text()).toContain(t('pages.admin.resources.empty.error')),
    )
  })

  it('sends search, type, url and creation filters and clears them all at once', async () => {
    const urls = serveResources()
    const { wrapper } = await renderPage()

    const search = wrapper.find<HTMLInputElement>('.data-table__search input')
    expect(search.attributes('aria-label')).toBe(t('common.searchByTitleOrSubtitle'))
    await search.setValue('vue')
    await search.trigger('keydown', { key: 'Enter' })
    const searches = wrapper.findAllComponents(ColumnSearch)
    expect(searches.map((filter) => filter.props('label'))).toEqual([
      t('pages.admin.resources.columns.url'),
    ])
    searches[0]?.vm.$emit('update:modelValue', 'vuejs.org')
    wrapper.findComponent(ColumnFilterSelect).vm.$emit('update:modelValue', 'type-link')
    wrapper
      .findComponent(ColumnFilterDate)
      .vm.$emit('update:modelValue', [new Date(2025, 0, 1), null])

    await vi.waitFor(() =>
      expect(queryOf(urls.at(-1) ?? '')).toEqual({
        page: '1',
        pageSize: '25',
        sort: '-createdAt',
        search: 'vue',
        url: 'vuejs.org',
        resourceTypeId: 'type-link',
        createdFrom: '2025-01-01',
      }),
    )
    expect(wrapper.findComponent(ColumnFilterSelect).props('options')).toEqual([
      { label: 'Artículo', value: 'type-article' },
      { label: 'Enlace', value: 'type-link' },
    ])
    const chips = wrapper.findAll('.filter-chip__label').map((chip) => chip.text())
    expect(chips).toHaveLength(3)
    expect(chips.slice(0, 2)).toEqual([
      t('table.filterChip', { label: t('pages.admin.resources.columns.type'), value: 'Enlace' }),
      t('table.filterChip', { label: t('pages.admin.resources.columns.url'), value: 'vuejs.org' }),
    ])

    await click(findButton(t('table.clearFilters'), wrapper.element))

    await vi.waitFor(() =>
      expect(queryOf(urls.at(-1) ?? '')).toEqual({ page: '1', pageSize: '25', sort: '-createdAt' }),
    )
    expect(search.element.value).toBe('')
    expect(wrapper.find('.data-table__chips').exists()).toBe(false)
  })

  it('creates an external resource', async () => {
    serveResources([])
    let created: unknown
    server.use(
      http.post('/api/files', () => HttpResponse.json({ id: 'new-thumb' })),
      http.post('/api/resources', async ({ request }) => {
        created = await request.json()
        return HttpResponse.json(buildResourceResponse(), { status: 201 })
      }),
    )
    const { wrapper } = await renderPage()

    await click(findButton(t('pages.admin.resources.newResource')))
    const dialog = openDialog(t('pages.admin.resources.form.newHeader'))
    await typeInto('#resource-title', 'Vue')
    await typeInto('#resource-subtitle', 'Docs')
    wrapper
      .findComponent(ResourceFormDialog)
      .findComponent(ElSelect)
      .vm.$emit('update:modelValue', 'type-link')
    await flushPromises()
    await typeInto('#resource-url', 'https://vuejs.org')
    const input = dialog.querySelector<HTMLInputElement>('.thumb input[type="file"]')
    if (!input) throw new Error('missing file input')
    await pickFiles(input, [new File(['x'], 'cover.png', { type: 'image/png' })])
    await click(findButton(t('common.save'), dialog))

    await expectNotification(t('pages.admin.resources.toasts.created'))
    expect(created).toEqual({
      title: 'Vue',
      subtitle: 'Docs',
      description: null,
      url: 'https://vuejs.org',
      resourceTypeId: 'type-link',
      thumbnailId: 'new-thumb',
    })
    await vi.waitFor(() =>
      expect(isDialogOpen(t('pages.admin.resources.form.newHeader'))).toBe(false),
    )
  })

  it('closes the resource dialog with its close button', async () => {
    serveResources([])
    const { wrapper } = await renderPage()

    await click(findButton(t('pages.admin.resources.newResource')))
    await dismissDialog(wrapper, t('pages.admin.resources.form.newHeader'))

    await vi.waitFor(() =>
      expect(isDialogOpen(t('pages.admin.resources.form.newHeader'))).toBe(false),
    )
  })

  it('shows an error toast when creating fails', async () => {
    serveResources([])
    server.use(
      http.post('/api/files', () => HttpResponse.json({ id: 'new-thumb' })),
      http.post('/api/resources', () => apiError(500)),
    )
    const { wrapper } = await renderPage()

    await click(findButton(t('pages.admin.resources.newResource')))
    const dialog = openDialog(t('pages.admin.resources.form.newHeader'))
    await typeInto('#resource-title', 'Vue')
    await typeInto('#resource-subtitle', 'Docs')
    wrapper
      .findComponent(ResourceFormDialog)
      .findComponent(ElSelect)
      .vm.$emit('update:modelValue', 'type-link')
    await flushPromises()
    await typeInto('#resource-url', 'https://vuejs.org')
    const input = dialog.querySelector<HTMLInputElement>('.thumb input[type="file"]')
    if (!input) throw new Error('missing file input')
    await pickFiles(input, [new File(['x'], 'cover.png', { type: 'image/png' })])
    await click(findButton(t('common.save'), dialog))

    await expectNotification(t('common.error'))
    expect(isDialogOpen(t('pages.admin.resources.form.newHeader'))).toBe(true)
  })

  it('loads the full resource before editing and saves the changes', async () => {
    serveResources()
    let updated: unknown
    server.use(
      detail(() => HttpResponse.json(buildResourceResponse())),
      http.put('/api/resources/:id', async ({ request, params }) => {
        updated = { id: params.id, body: await request.json() }
        return HttpResponse.json(buildResourceResponse())
      }),
    )
    await renderPage()

    await click(findButton(t('common.edit')))
    const dialog = openDialog(t('pages.admin.resources.form.editHeader'))
    await typeInto('#resource-title', 'Vue guide v2')
    await click(findButton(t('common.save'), dialog))

    await expectNotification(t('pages.admin.resources.toasts.updated'))
    expect(updated).toMatchObject({
      id: 'resource-1',
      body: { title: 'Vue guide v2', resourceTypeId: 'type-article' },
    })
  })

  it('shows an error toast when updating fails', async () => {
    serveResources()
    server.use(
      detail(() => HttpResponse.json(buildResourceResponse())),
      http.put('/api/resources/:id', () => apiError(500)),
    )
    await renderPage()

    await click(findButton(t('common.edit')))
    await click(
      findButton(t('common.save'), openDialog(t('pages.admin.resources.form.editHeader'))),
    )

    await expectNotification(t('common.error'))
    expect(isDialogOpen(t('pages.admin.resources.form.editHeader'))).toBe(true)
  })

  it('reports a resource that no longer exists with the not-found message without opening the editor', async () => {
    serveResources()
    server.use(detail(() => apiError(404)))
    await renderPage()

    await click(findButton(t('common.edit')))

    await expectNotification(t('pages.admin.resources.toasts.notFound'))
    expect(isDialogOpen(t('pages.admin.resources.form.editHeader'))).toBe(false)
  })

  it('reports a failure loading the resource detail', async () => {
    serveResources()
    server.use(detail(() => apiError(500)))
    await renderPage()

    await click(findButton(t('common.edit')))

    await expectNotification(t('common.error'))
    expect(isDialogOpen(t('pages.admin.resources.form.editHeader'))).toBe(false)
  })

  it('ignores new edit or create requests while a detail is loading', async () => {
    serveResources()
    let release: () => void = () => undefined
    let detailCalls = 0
    server.use(
      detail(async () => {
        detailCalls += 1
        await new Promise<void>((resolve) => {
          release = resolve
        })
        return HttpResponse.json(buildResourceResponse())
      }),
    )
    const { wrapper } = await renderPage()

    await click(findButton(t('common.edit')))
    await vi.waitFor(() => expect(detailCalls).toBe(1))
    expect(findButton(t('pages.admin.resources.newResource')).disabled).toBe(true)
    expect(findButton(t('common.edit')).disabled).toBe(true)
    expect(findButton(t('common.delete')).disabled).toBe(false)

    const buttons = wrapper.findAllComponents(ElButton)
    const create = buttons.find(
      (button) => button.text() === t('pages.admin.resources.newResource'),
    )
    const edit = buttons.find((button) => button.attributes('aria-label') === t('common.edit'))
    create?.vm.$emit('click', new MouseEvent('click'))
    edit?.vm.$emit('click', new MouseEvent('click'))
    await flushPromises()

    expect(detailCalls).toBe(1)
    expect(isDialogOpen(t('pages.admin.resources.form.newHeader'))).toBe(false)

    release()
    await vi.waitFor(() =>
      expect(isDialogOpen(t('pages.admin.resources.form.editHeader'))).toBe(true),
    )
  })

  it('deletes a resource after confirmation and reports failures', async () => {
    serveResources()
    const deleted: string[] = []
    let fail = false
    server.use(
      http.delete('/api/resources/:id', ({ params }) => {
        if (fail) return apiError(500)
        deleted.push(String(params.id))
        return new HttpResponse(null, { status: 204 })
      }),
    )
    await renderPage()

    await click(findButton(t('common.delete')))
    expect(document.body.querySelector('.el-message-box')?.textContent).toContain(
      '"Guía de Python"',
    )
    await acceptMessageBox()
    await expectNotification(t('pages.admin.resources.toasts.deleted'))
    expect(deleted).toEqual(['resource-1'])

    fail = true
    await click(findButtons(t('common.delete'))[0] ?? findButton(t('common.delete')))
    await acceptMessageBox()
    await expectNotification(t('common.error'))
  })
})
