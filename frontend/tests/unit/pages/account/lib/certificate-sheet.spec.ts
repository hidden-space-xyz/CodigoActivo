import { inflateSync } from 'node:zlib'

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'

import type { AccountCertificate } from '@/entities/account'

import { t } from '../../../../support/render'
import { createFakeContext, type StrokeDraw, type TextDraw } from '../../../../support/canvas'
import { buildCertificate } from '../../../../support/models'

type Sheet = typeof import('@/pages/account/lib/certificate-sheet')

const PT_TO_MM = 0.352778
const NAME_EM = 72 * PT_TO_MM
const DISPLAY_FAMILY =
  "'Certificate Casual', 'Certificate Casual Extended', 'Recursive Variable', system-ui, sans-serif"
const RANGE_FORMATTER = new Intl.DateTimeFormat('es-ES', {
  day: 'numeric',
  month: 'long',
  year: 'numeric',
})

let imageOutcome: 'load' | 'error' = 'load'
const createdImages: EventTarget[] = []

class FakeImage extends EventTarget {
  private source = ''

  get src(): string {
    return this.source
  }

  set src(value: string) {
    this.source = value
    createdImages.push(this)
    const outcome = imageOutcome
    queueMicrotask(() => this.dispatchEvent(new Event(outcome)))
  }
}

let faceFailure: Error | null = null
const createdFaces: FakeFontFace[] = []

class FakeFontFace {
  constructor(
    readonly family: string,
    readonly source: string,
    readonly descriptors: FontFaceDescriptors,
  ) {
    createdFaces.push(this)
  }

  load(): Promise<this> {
    return faceFailure ? Promise.reject(faceFailure) : Promise.resolve(this)
  }
}

function stubFonts() {
  const load = vi.fn<(specimen: string) => Promise<FontFace[]>>(() => Promise.resolve([]))
  const add = vi.fn()
  Object.defineProperty(document, 'fonts', { configurable: true, value: { load, add } })
  return { load, add }
}

/** Loads a fresh copy of the module so its logo and font caches start empty. */
async function loadSheet(): Promise<Sheet> {
  vi.resetModules()
  return import('@/pages/account/lib/certificate-sheet')
}

function useFakeContext(fake = createFakeContext()) {
  const canvases: { canvas: HTMLCanvasElement; width: number; height: number }[] = []
  vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockImplementation(function (
    this: HTMLCanvasElement,
  ) {
    canvases.push({ canvas: this, width: this.width, height: this.height })
    return fake.context
  })
  return { fake, canvases }
}

function textAt(texts: readonly TextDraw[], y: number): string {
  return texts
    .filter((draw) => Math.abs(draw.y - y) < 1e-6)
    .map((draw) => draw.text)
    .join('')
}

function sizeOf(draw: TextDraw): number {
  return Number.parseFloat(draw.font.split(' ')[1] ?? '0')
}

function nameDraws(texts: readonly TextDraw[]): TextDraw[] {
  return texts.filter(
    (draw) => draw.font.startsWith('800') && sizeOf(draw) >= Number((30 * PT_TO_MM).toFixed(4)),
  )
}

function titleDraws(texts: readonly TextDraw[]): TextDraw[] {
  return texts.filter((draw) => draw.font.startsWith('700'))
}

function expectStroke(stroke: StrokeDraw | undefined, points: [number, number][]): void {
  expect(stroke?.points).toHaveLength(points.length)
  points.forEach(([x, y], index) => {
    expect(stroke?.points[index]?.[0]).toBeCloseTo(x, 3)
    expect(stroke?.points[index]?.[1]).toBeCloseTo(y, 3)
  })
}

async function renderPreview(sheet: Sheet, certificate: AccountCertificate = buildCertificate()) {
  const canvas = document.createElement('canvas')
  await sheet.renderCertificatePreview(canvas, certificate, t)
  return canvas
}

function captureDownloads() {
  const downloads: { name: string; blob: Blob }[] = []
  let pending: Blob | null = null
  vi.spyOn(URL, 'createObjectURL').mockImplementation((blob) => {
    pending = blob as Blob
    return 'blob:test-object-url'
  })
  vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (
    this: HTMLAnchorElement,
  ) {
    if (pending) downloads.push({ name: this.download, blob: pending })
  })
  return downloads
}

function stubToBlob(result: Blob | null) {
  return vi
    .spyOn(HTMLCanvasElement.prototype, 'toBlob')
    .mockImplementation((callback: BlobCallback) => callback(result))
}

beforeEach(() => {
  imageOutcome = 'load'
  createdImages.length = 0
  faceFailure = null
  createdFaces.length = 0
  vi.stubGlobal('Image', FakeImage)
  vi.stubGlobal('FontFace', FakeFontFace)
  stubFonts()
})

afterEach(() => {
  Reflect.deleteProperty(document, 'fonts')
})

describe('renderCertificatePreview', () => {
  it('sizes the canvas at preview resolution and scales drawing to millimetres', async () => {
    vi.stubGlobal('devicePixelRatio', 1)
    const sheet = await loadSheet()
    const { fake } = useFakeContext()

    const canvas = await renderPreview(sheet)

    expect(canvas.width).toBe(1069)
    expect(canvas.height).toBe(756)
    expect(fake.scales).toEqual([[1069 / 297, 756 / 210]])
  })

  it('caps the device pixel ratio at two', async () => {
    vi.stubGlobal('devicePixelRatio', 3)
    const sheet = await loadSheet()
    useFakeContext()

    const canvas = await renderPreview(sheet)

    expect(canvas.width).toBe(2138)
    expect(canvas.height).toBe(1512)
  })

  it('falls back to a pixel ratio of one when the device reports none', async () => {
    vi.stubGlobal('devicePixelRatio', 0)
    const sheet = await loadSheet()
    useFakeContext()

    const canvas = await renderPreview(sheet)

    expect(canvas.width).toBe(1069)
  })

  it('registers the casual brand faces and waits for the text weights before painting', async () => {
    const { load, add } = stubFonts()
    const sheet = await loadSheet()
    useFakeContext()

    await renderPreview(sheet)

    expect(createdFaces.map((face) => face.family)).toEqual([
      'Certificate Casual',
      'Certificate Casual Extended',
    ])
    expect(createdFaces[0]?.source).toMatch(/^url\(.*recursive-latin-casl-normal\.woff2\)$/u)
    expect(createdFaces[1]?.source).toMatch(/^url\(.*recursive-latin-ext-casl-normal\.woff2\)$/u)
    createdFaces.forEach((face) => {
      expect(face.descriptors).toEqual({ weight: '300 1000', variationSettings: "'CASL' 0.55" })
    })
    expect(add.mock.calls.map(([face]) => face)).toEqual(createdFaces)
    expect(load).toHaveBeenCalledTimes(3)
    load.mock.calls.forEach(([specimen]) => {
      expect(specimen).toContain("'Recursive Variable'")
    })
  })

  it('draws the title, the event with its dates, the issuer and the reference code', async () => {
    const sheet = await loadSheet()
    const { fake } = useFakeContext()

    await renderPreview(sheet)

    expect(fake.texts).toContainEqual(
      expect.objectContaining({ text: t('pages.account.certificates.sheet.title'), x: 24, y: 30 }),
    )
    expect(textAt(fake.texts, 119)).toBe(t('pages.account.certificates.sheet.connector'))
    expect(titleDraws(fake.texts)).toEqual([
      expect.objectContaining({
        text: 'Hackathon de Primavera',
        x: 24,
        y: 130.5,
        font: `700 ${(24 * PT_TO_MM).toFixed(4)}px ${DISPLAY_FAMILY}`,
      }),
    ])
    expect(textAt(fake.texts, 140.5)).toBe(
      RANGE_FORMATTER.formatRange(new Date(2025, 4, 10), new Date(2025, 4, 12)),
    )

    expect(textAt(fake.texts, 179)).toBe(
      `${t('common.brand.nameStart')}${t('common.brand.nameEnd')}${t('pages.account.certificates.sheet.registry')}`,
    )
    expect(fake.texts).toContainEqual(
      expect.objectContaining({ text: t('common.brand.nameEnd'), fillStyle: '#f7a21b' }),
    )
    expect(fake.texts).toContainEqual(
      expect.objectContaining({
        text: t('pages.account.certificates.sheet.issuer', { locality: 'León' }),
        x: 47,
        y: 186,
      }),
    )
    expect(fake.texts).toContainEqual(
      expect.objectContaining({ text: 'CA-2025-0001', x: 273, y: 186, textAlign: 'right' }),
    )
  })

  it('sets the first name over the last name at the largest size that fits', async () => {
    const sheet = await loadSheet()
    const { fake } = useFakeContext()

    await renderPreview(sheet)

    const lines = nameDraws(fake.texts)
    expect(lines.map((draw) => draw.text)).toEqual(['Ada', 'Lovelace'])
    expect(lines[0]?.font).toBe(`800 ${NAME_EM.toFixed(4)}px ${DISPLAY_FAMILY}`)
    expect(lines[0]?.y).toBeCloseTo(100 - 0.98 * NAME_EM, 6)
    expect(lines[1]?.y).toBe(100)
    expect(lines.every((draw) => draw.x === 24)).toBe(true)
  })

  it('trails each name line with brand streaks that run off the sheet', async () => {
    const sheet = await loadSheet()
    const { fake } = useFakeContext()

    await renderPreview(sheet)

    expect(fake.context.lineCap).toBe('round')
    expect(fake.strokes.map((stroke) => stroke.strokeStyle)).toEqual([
      '#76b11c',
      '#f7a21b',
      '#18215a',
      '#1c8ad6',
      '#18215a',
      '#1c8ad6',
      '#f7a21b',
      '#18215a',
      '#76b11c',
    ])
    fake.strokes.forEach((stroke) => {
      expect(stroke.lineWidth).toBeCloseTo(0.1 * NAME_EM, 6)
    })

    const firstStart = 24 + 3 * 0.6 * NAME_EM + 0.22 * NAME_EM
    const firstAxis = 100 - 0.98 * NAME_EM - 0.32 * NAME_EM
    const edge = 297 + NAME_EM
    expectStroke(fake.strokes[1], [
      [firstStart + 0.05 * NAME_EM, firstAxis],
      [edge, firstAxis],
    ])
    expectStroke(fake.strokes[2], [
      [firstStart + 0.45 * NAME_EM, firstAxis + 0.18 * NAME_EM],
      [firstStart + 0.95 * NAME_EM, firstAxis + 0.18 * NAME_EM],
    ])

    const secondStart = 24 + 8 * 0.6 * NAME_EM + 0.22 * NAME_EM
    const secondAxis = 100 - 0.32 * NAME_EM
    expectStroke(fake.strokes[4], [
      [secondStart + 0.05 * NAME_EM, secondAxis - 0.18 * NAME_EM],
      [secondStart + 0.12 * NAME_EM, secondAxis - 0.18 * NAME_EM],
    ])
    expectStroke(fake.strokes[8], [
      [secondStart + 0.6 * NAME_EM, secondAxis + 0.18 * NAME_EM],
      [edge, secondAxis + 0.18 * NAME_EM],
    ])
  })

  it('keeps a name without last name on the lower line with a single trail', async () => {
    const sheet = await loadSheet()
    const { fake } = useFakeContext()

    await renderPreview(sheet, buildCertificate({ lastName: '  ' }))

    expect(nameDraws(fake.texts)).toEqual([expect.objectContaining({ text: 'Ada', y: 100 })])
    expect(fake.strokes).toHaveLength(4)
  })

  it('shrinks and ellipsizes names too long for the sheet', async () => {
    const sheet = await loadSheet()
    const { fake } = useFakeContext()
    const firstName = 'Maximiliana Wilhelmina Konstantina Bartholomea'
    const lastName = 'de la Santísima Trinidad Fernández-Villaverde'

    await renderPreview(sheet, buildCertificate({ firstName, lastName }))

    const lines = nameDraws(fake.texts)
    expect(lines).toHaveLength(2)
    lines.forEach((draw, index) => {
      const source = index === 0 ? firstName : lastName
      expect(draw.font).toContain(`${(30 * PT_TO_MM).toFixed(4)}px`)
      expect(draw.text.endsWith('…')).toBe(true)
      expect(source.startsWith(draw.text.slice(0, -1))).toBe(true)
    })
  })

  it('shows a dash when the participant has no name', async () => {
    const sheet = await loadSheet()
    const { fake } = useFakeContext()

    await renderPreview(sheet, buildCertificate({ firstName: '', lastName: '' }))

    expect(nameDraws(fake.texts).map((draw) => draw.text)).toEqual(['—'])
  })

  it('wraps long event titles over two lines and lowers the date', async () => {
    const sheet = await loadSheet()
    const { fake } = useFakeContext()
    const eventTitle =
      'Jornadas de introducción a la programación creativa para toda la familia y sus amistades'

    await renderPreview(sheet, buildCertificate({ eventTitle }))

    const lines = titleDraws(fake.texts)
    const leading = 24 * PT_TO_MM * 1.2
    expect(lines.map((draw) => draw.text).join(' ')).toBe(eventTitle)
    expect(lines.map((draw) => draw.y)).toEqual([130.5, 130.5 + leading])
    expect(textAt(fake.texts, 140.5)).toBe('')
    expect(textAt(fake.texts, 130.5 + leading + 10)).not.toBe('')
  })

  it('truncates event titles that would need more than two lines', async () => {
    const sheet = await loadSheet()
    const { fake } = useFakeContext()
    const eventTitle = Array.from({ length: 60 }, (_, index) => `palabra${index}`).join(' ')

    await renderPreview(sheet, buildCertificate({ eventTitle }))

    const lines = titleDraws(fake.texts).map((draw) => draw.text)
    expect(lines).toHaveLength(2)
    expect(lines[0]?.endsWith('…')).toBe(false)
    expect(lines[1]?.endsWith('…')).toBe(true)
  })

  it('draws no title lines for an event without a title', async () => {
    const sheet = await loadSheet()
    const { fake } = useFakeContext()

    await renderPreview(sheet, buildCertificate({ eventTitle: '   ' }))

    expect(titleDraws(fake.texts)).toHaveLength(0)
    expect(textAt(fake.texts, 140.5)).not.toBe('')
  })

  it('prints a single date when the event ends the day it starts or has no end', async () => {
    const sheet = await loadSheet()
    const expected = RANGE_FORMATTER.format(new Date(2025, 4, 10))

    const sameDay = useFakeContext().fake
    await renderPreview(sheet, buildCertificate({ endsAt: '2025-05-10' }))
    expect(textAt(sameDay.texts, 140.5)).toBe(expected)

    const openEnded = useFakeContext().fake
    await renderPreview(sheet, buildCertificate({ endsAt: '' }))
    expect(textAt(openEnded.texts, 140.5)).toBe(expected)
  })

  it('omits the date when the start date is missing', async () => {
    const sheet = await loadSheet()
    const { fake } = useFakeContext()

    await renderPreview(sheet, buildCertificate({ startsAt: '', endsAt: '' }))

    expect(textAt(fake.texts, 140.5)).toBe('')
  })

  it('draws the brand logo beside the issuer once it has loaded', async () => {
    const sheet = await loadSheet()
    const { fake } = useFakeContext()

    await renderPreview(sheet)

    expect(createdImages).toHaveLength(1)
    expect(fake.images).toEqual([{ image: createdImages[0], args: [24, 168, 18, 18] }])
  })

  it('reuses the loaded logo and fonts on later renders', async () => {
    const { load } = stubFonts()
    const sheet = await loadSheet()
    const { fake } = useFakeContext()

    await renderPreview(sheet)
    await renderPreview(sheet)

    expect(createdImages).toHaveLength(1)
    expect(createdFaces).toHaveLength(2)
    expect(load).toHaveBeenCalledTimes(3)
    expect(fake.images).toHaveLength(2)
  })

  it('paints without the logo when it fails to load and retries on the next render', async () => {
    imageOutcome = 'error'
    const sheet = await loadSheet()
    const { fake } = useFakeContext()

    await renderPreview(sheet)
    expect(fake.images).toHaveLength(0)

    imageOutcome = 'load'
    await renderPreview(sheet)

    expect(createdImages).toHaveLength(2)
    expect(fake.images).toHaveLength(1)
  })

  it('rejects and retries font loading when the fonts fail to load', async () => {
    const failure = new Error('font network error')
    faceFailure = failure
    const sheet = await loadSheet()
    const { fake } = useFakeContext()

    await expect(renderPreview(sheet)).rejects.toBe(failure)
    expect(fake.texts).toHaveLength(0)

    faceFailure = null
    await renderPreview(sheet)

    expect(createdFaces).toHaveLength(4)
    expect(fake.texts.length).toBeGreaterThan(0)
  })

  it('rejects with a localized error when the canvas has no 2D context', async () => {
    const sheet = await loadSheet()

    await expect(renderPreview(sheet)).rejects.toThrow(t('pages.account.certificates.renderError'))
  })
})

describe('downloadCertificatePng', () => {
  it('renders at print resolution and downloads a PNG named after event and participant', async () => {
    const sheet = await loadSheet()
    const { fake, canvases } = useFakeContext()
    const png = new Blob(['png-bytes'], { type: 'image/png' })
    const toBlob = stubToBlob(png)
    const downloads = captureDownloads()

    await sheet.downloadCertificatePng(buildCertificate(), t)

    expect(canvases[0]).toMatchObject({ width: 3508, height: 2480 })
    expect(fake.scales).toEqual([[3508 / 297, 2480 / 210]])
    expect(toBlob).toHaveBeenCalledWith(expect.any(Function), 'image/png')
    expect(downloads).toEqual([
      { name: 'diploma-hackathon-de-primavera-ada-lovelace.png', blob: png },
    ])
    expect(canvases[0]?.canvas.width).toBe(0)
    expect(canvases[0]?.canvas.height).toBe(0)
  })

  it('strips accents and symbols from the file name and falls back when nothing remains', async () => {
    const sheet = await loadSheet()
    useFakeContext()
    stubToBlob(new Blob(['png']))
    const downloads = captureDownloads()

    await sheet.downloadCertificatePng(
      buildCertificate({
        eventTitle: '¡Programación & Ñandú!',
        firstName: 'José',
        lastName: 'Pérez',
      }),
      t,
    )
    await sheet.downloadCertificatePng(buildCertificate({ eventTitle: '***' }), t)
    await sheet.downloadCertificatePng(buildCertificate({ eventTitle: 'a'.repeat(60) }), t)

    expect(downloads.map((download) => download.name)).toEqual([
      'diploma-programacion-nandu-jose-perez.png',
      'diploma-certificate-ada-lovelace.png',
      `diploma-${'a'.repeat(48)}-ada-lovelace.png`,
    ])
  })

  it('rejects and releases the canvas when the image cannot be encoded', async () => {
    const sheet = await loadSheet()
    const { canvases } = useFakeContext()
    stubToBlob(null)
    const downloads = captureDownloads()

    await expect(sheet.downloadCertificatePng(buildCertificate(), t)).rejects.toThrow(
      t('pages.account.certificates.renderError'),
    )

    expect(downloads).toHaveLength(0)
    expect(canvases[0]?.canvas.width).toBe(0)
  })

  it('releases the canvas when rendering fails', async () => {
    const sheet = await loadSheet()
    const created = vi.spyOn(document, 'createElement')
    const downloads = captureDownloads()

    await expect(sheet.downloadCertificatePng(buildCertificate(), t)).rejects.toThrow(
      t('pages.account.certificates.renderError'),
    )

    const canvas = created.mock.results[0]?.value as HTMLCanvasElement
    expect(canvas.width).toBe(0)
    expect(canvas.height).toBe(0)
    expect(downloads).toHaveLength(0)
  })
})

describe('downloadCertificatePdf', () => {
  function latin1(bytes: Uint8Array): string {
    return Buffer.from(bytes).toString('latin1')
  }

  it('downloads a landscape A4 PDF embedding the deflated RGB pixels', async () => {
    const sheet = await loadSheet()
    useFakeContext()
    const downloads = captureDownloads()

    await sheet.downloadCertificatePdf(buildCertificate(), t)

    expect(downloads).toHaveLength(1)
    const [download] = downloads
    expect(download?.name).toBe('diploma-hackathon-de-primavera-ada-lovelace.pdf')
    expect(download?.blob.type).toBe('application/pdf')

    const bytes = new Uint8Array(await (download?.blob ?? new Blob()).arrayBuffer())
    const text = latin1(bytes)
    expect(text.startsWith('%PDF-1.4\n')).toBe(true)
    expect(text).toContain('/MediaBox [0 0 841.89 595.28]')
    expect(text).toContain('/Width 3508 /Height 2480')
    expect(text).toContain('q 841.89 0 0 595.28 0 0 cm /Im0 Do Q\n')
    expect(text.endsWith('%%EOF\n')).toBe(true)

    const header = /\/Length (\d+) >>\nstream\n/u.exec(text)
    expect(header).not.toBeNull()
    const length = Number(header?.[1])
    const start = (header?.index ?? 0) + (header?.[0].length ?? 0)
    const pixels = inflateSync(bytes.subarray(start, start + length))
    expect([...pixels]).toEqual([10, 20, 30, 40, 50, 60])
    expect(text.slice(start + length, start + length + 11)).toBe('\nendstream\n')

    const xrefStart = Number(/startxref\n(\d+)\n/u.exec(text)?.[1])
    expect(text.slice(xrefStart, xrefStart + 4)).toBe('xref')
    const offsets = [...text.slice(xrefStart).matchAll(/(\d{10}) 00000 n /gu)].map((match) =>
      Number(match[1]),
    )
    expect(offsets).toHaveLength(5)
    offsets.forEach((offset, index) => {
      expect(text.slice(offset, offset + 8)).toBe(`${index + 1} 0 obj\n`)
    })
  })

  it('rejects when the rendered canvas no longer provides a context', async () => {
    const sheet = await loadSheet()
    const fake = createFakeContext()
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext')
      .mockReturnValueOnce(fake.context)
      .mockReturnValueOnce(null)
    const downloads = captureDownloads()

    await expect(sheet.downloadCertificatePdf(buildCertificate(), t)).rejects.toThrow(
      t('pages.account.certificates.renderError'),
    )

    expect(downloads).toHaveLength(0)
  })
})
