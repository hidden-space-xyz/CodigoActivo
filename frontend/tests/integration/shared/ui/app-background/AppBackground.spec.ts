import { describe, expect, it } from 'vitest'

import { renderWithProviders } from '../../../../support/render'
import { AppBackground } from '@/shared/ui/app-background'

describe('AppBackground', () => {
  it('hides the decorative background from assistive technology', async () => {
    const { wrapper } = await renderWithProviders(AppBackground)

    expect(wrapper.find('.backdrop').attributes('aria-hidden')).toBe('true')
    expect(wrapper.text()).toBe('')
  })

  it('runs pulses in every brand colour, each from its own point of its lane', async () => {
    const { wrapper } = await renderWithProviders(AppBackground)
    const pulses = wrapper.findAll('.backdrop__pulse')

    const colours = pulses.map((pulse) =>
      pulse.classes().find((name) => name.startsWith('backdrop__pulse--')),
    )
    expect(new Set(colours)).toEqual(
      new Set(['backdrop__pulse--lime', 'backdrop__pulse--orange', 'backdrop__pulse--azure']),
    )

    const starts = pulses.map(
      (pulse) => pulse.attributes('style')?.match(/--progress: ([\d.]+)/)?.[1],
    )
    expect(new Set(starts).size).toBe(pulses.length)
  })
})
