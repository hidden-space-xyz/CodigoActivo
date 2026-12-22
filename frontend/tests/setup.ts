import { Blob as NodeBlob, File as NodeFile } from 'node:buffer'

import { enableAutoUnmount } from '@vue/test-utils'
import { afterAll, afterEach, beforeAll, expect, vi } from 'vitest'

import { resetCsrfToken } from '@/shared/api'

import { matchMediaMock, resetMediaQueries } from './support/media'
import { server } from './support/server'

installBrowserPolyfills()

const nodeFormData = await new Response(new URLSearchParams('probe=1')).formData()
defineGlobal('Blob', NodeBlob)
defineGlobal('File', NodeFile)
defineGlobal('FormData', nodeFormData.constructor)

const nativeFetch = globalThis.fetch
let unroutedRequests = 0
defineGlobal('fetch', (...args: Parameters<typeof fetch>) => {
  unroutedRequests += 1
  return nativeFetch(...args)
})
server.events.on('request:start', () => {
  unroutedRequests -= 1
})

function defineGlobal(name: 'Blob' | 'File' | 'FormData' | 'fetch', value: unknown): void {
  Object.defineProperty(globalThis, name, { configurable: true, writable: true, value })
}

beforeAll(() => {
  server.listen({ onUnhandledFrame: 'error' })
})

afterEach(async () => {
  vi.useRealTimers()
  await vi.waitFor(() => expect(unroutedRequests).toBe(0))
  server.resetHandlers()
  resetCsrfToken()
  resetMediaQueries()
  localStorage.clear()
  sessionStorage.clear()
  document.body.innerHTML = ''
  document.documentElement.className = ''
  document.title = ''
  document.head
    .querySelectorAll('meta, link[rel="canonical"], script[type="application/ld+json"]')
    .forEach((element) => element.remove())
})

enableAutoUnmount(afterEach)

afterAll(() => {
  server.close()
})

function installBrowserPolyfills(): void {
  Object.defineProperty(window, 'matchMedia', {
    configurable: true,
    writable: true,
    value: matchMediaMock,
  })

  class NoopObserver {
    constructor(readonly callback: unknown) {}

    observe(): void {}
    unobserve(): void {}
    disconnect(): void {}
    takeRecords(): [] {
      return []
    }
  }

  window.ResizeObserver ??= NoopObserver as unknown as typeof ResizeObserver
  window.IntersectionObserver ??= NoopObserver as unknown as typeof IntersectionObserver

  window.scrollTo = () => undefined
  Element.prototype.scrollIntoView = () => undefined
  Element.prototype.scrollTo = () => undefined

  const emptyRects = (): DOMRectList => Object.assign([], { item: () => null })
  const emptyRect = (): DOMRect => new DOMRect(0, 0, 0, 0)
  Range.prototype.getClientRects = emptyRects
  Range.prototype.getBoundingClientRect = emptyRect
  Element.prototype.getClientRects = emptyRects
  document.elementFromPoint = () => null

  URL.createObjectURL = () => 'blob:test-object-url'
  URL.revokeObjectURL = () => undefined

  HTMLCanvasElement.prototype.getContext = (() => null) as HTMLCanvasElement['getContext']
}
