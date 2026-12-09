import { describe, expect, it } from 'vitest'

import { renderWithProviders } from '../../../../support/render'
import { PageHeading } from '@/shared/ui/page-heading'

describe('PageHeading', () => {
  it('renders the title and the intro paragraph under it', async () => {
    const { wrapper } = await renderWithProviders(PageHeading, {
      props: { title: 'Resources', description: 'Learning material' },
    })

    expect(wrapper.find('h1').text()).toBe('Resources')
    expect(wrapper.find('h1 + p').text()).toBe('Learning material')
  })
})
