import casualLatin from '@fontsource-variable/recursive/files/recursive-latin-casl-normal.woff2'
import casualLatinExt from '@fontsource-variable/recursive/files/recursive-latin-ext-casl-normal.woff2'

import type { AccountCertificate } from '@/entities/account'
import { logoMarkLarge } from '@/shared/branding'
import { LOCALE, ORGANIZATION } from '@/shared/config'
import type { Translate } from '@/shared/i18n'
import { fullName } from '@/entities/user'
import { parseDateOnly } from '@/shared/lib/date'
import { downloadBlob } from '@/shared/lib/download'

const SHEET_WIDTH_MM = 297
const SHEET_HEIGHT_MM = 210
/** Width/height ratio of the landscape A4 sheet; sizes the preview stage before it paints. */
export const SHEET_RATIO = SHEET_WIDTH_MM / SHEET_HEIGHT_MM

const EXPORT_PX_PER_MM = 11.811
const PREVIEW_PX_PER_MM = 3.6
const MAX_PREVIEW_DPR = 2

const PT_TO_MM = 0.352778

const PAPER = '#ffffff'
const INK = '#171717'
const MUTED = '#5d5d5d'
const ORANGE = '#f7a21b'
const LIME = '#76b11c'
const AZURE = '#1c8ad6'
const NAVY = '#18215a'

const CASUAL_AXES = "'CASL' 0.55"
const CASUAL_FACES = [
  ['Certificate Casual', casualLatin],
  ['Certificate Casual Extended', casualLatinExt],
] as const
const DISPLAY_FAMILY = `${CASUAL_FACES.map(([family]) => `'${family}'`).join(', ')}, 'Recursive Variable', system-ui, sans-serif`
const TEXT_FAMILY = "'Recursive Variable', system-ui, sans-serif"

const MARGIN = 24
const RIGHT = SHEET_WIDTH_MM - MARGIN
const FOOT = SHEET_HEIGHT_MM - MARGIN

const TITLE_BASELINE = 30

const NAME_PT = 72
const NAME_MIN_PT = 30
const NAME_WIDTH = 220
const NAME_BASELINE = 100
const NAME_LEADING = 0.98
const NAME_TRACKING = -0.035

const TRAIL_GAP = 0.22
const TRAIL_LIFT = 0.32
const STREAK_PITCH = 0.18
const STREAK_WEIGHT = 0.1

const CONNECTOR_BASELINE = 119
const EVENT_BASELINE = 130.5
const EVENT_WIDTH = RIGHT - MARGIN
const EVENT_LEADING = 1.2
const DATE_GAP = 10

const LOGO_SIZE = 18
const WORDMARK_X = MARGIN + LOGO_SIZE + 5
const WORDMARK_BASELINE = FOOT - 7

type Streak = readonly [row: number, color: string, from: number, to?: number]

const TRAILS: readonly (readonly Streak[])[] = [
  [
    [0, LIME, 0.9],
    [1, ORANGE, 0.05],
    [2, NAVY, 0.45, 0.95],
    [2, AZURE, 1.25],
  ],
  [
    [0, NAVY, 0.05, 0.12],
    [0, AZURE, 0.42],
    [1, ORANGE, 1.1, 1.5],
    [1, NAVY, 1.8],
    [2, LIME, 0.6],
  ],
]

const longDateFormatter = new Intl.DateTimeFormat(LOCALE, {
  day: 'numeric',
  month: 'long',
  year: 'numeric',
})

function font(weight: number, sizePt: number, family: string): string {
  return `${weight} ${(sizePt * PT_TO_MM).toFixed(4)}px ${family}`
}

function setType(
  ctx: CanvasRenderingContext2D,
  weight: number,
  sizePt: number,
  family: string,
  trackingEm = 0,
): void {
  ctx.font = font(weight, sizePt, family)
  ctx.letterSpacing = `${(sizePt * PT_TO_MM * trackingEm).toFixed(4)}px`
}

interface SheetTexts {
  readonly title: string
  readonly connector: string
  readonly brandStart: string
  readonly brandEnd: string
  readonly issuer: string
  readonly registry: string
}

function sheetTexts(t: Translate): SheetTexts {
  return {
    title: t('pages.account.certificates.sheet.title'),
    connector: t('pages.account.certificates.sheet.connector'),
    brandStart: t('common.brand.nameStart'),
    brandEnd: t('common.brand.nameEnd'),
    issuer: t('pages.account.certificates.sheet.issuer', { locality: ORGANIZATION.locality }),
    registry: t('pages.account.certificates.sheet.registry'),
  }
}

let logoPromise: Promise<HTMLImageElement | null> | null = null

function loadLogo(): Promise<HTMLImageElement | null> {
  logoPromise ??= new Promise<HTMLImageElement | null>((resolve) => {
    const image = new Image()
    image.addEventListener('load', () => resolve(image))
    image.addEventListener('error', () => {
      logoPromise = null
      resolve(null)
    })
    image.src = logoMarkLarge
  })
  return logoPromise
}

let fontsPromise: Promise<void> | null = null

async function loadFontsOnce(): Promise<void> {
  const casual = await Promise.all(
    CASUAL_FACES.map(([family, url]) =>
      new FontFace(family, `url(${url})`, {
        weight: '300 1000',
        variationSettings: CASUAL_AXES,
      }).load(),
    ),
  )
  for (const face of casual) document.fonts.add(face)
  await Promise.all(
    [400, 500, 600].map((weight) => document.fonts.load(font(weight, 12, TEXT_FAMILY))),
  )
}

function loadFonts(): Promise<void> {
  fontsPromise ??= loadFontsOnce().catch((error: unknown) => {
    fontsPromise = null
    throw error
  })
  return fontsPromise
}

function ellipsize(ctx: CanvasRenderingContext2D, text: string, maxWidth: number): string {
  if (ctx.measureText(text).width <= maxWidth) return text
  const glyphs = [...text]
  while (glyphs.length > 1 && ctx.measureText(`${glyphs.join('')}…`).width > maxWidth) {
    glyphs.pop()
  }
  return `${glyphs.join('').trimEnd()}…`
}

function fitSize(
  ctx: CanvasRenderingContext2D,
  text: string,
  maxWidth: number,
  weight: number,
  family: string,
  basePt: number,
  minPt: number,
  trackingEm = 0,
): number {
  let size = basePt
  setType(ctx, weight, size, family, trackingEm)
  while (size > minPt && ctx.measureText(text).width > maxWidth) {
    size = Math.max(minPt, size - 0.25)
    setType(ctx, weight, size, family, trackingEm)
  }
  return size
}

function wrapLines(
  ctx: CanvasRenderingContext2D,
  text: string,
  maxWidth: number,
  maxLines: number,
): string[] {
  const words = text.split(/\s+/u).filter(Boolean)
  if (words.length === 0) return []

  const lines: string[] = []
  let current = ''
  let index = 0
  while (index < words.length) {
    const word = words[index] ?? ''
    const candidate = current ? `${current} ${word}` : word
    if (!current || ctx.measureText(candidate).width <= maxWidth) {
      current = candidate
      index += 1
      continue
    }
    if (lines.length === maxLines - 1) break
    lines.push(current)
    current = word
    index += 1
  }
  if (current) lines.push(current)

  const rest = words.slice(index).join(' ')
  const last = lines.length - 1
  if (rest && last >= 0) lines[last] = `${lines[last] ?? ''} ${rest}`

  return lines.map((line) => ellipsize(ctx, line, maxWidth))
}

function drawTitle(ctx: CanvasRenderingContext2D, texts: SheetTexts): void {
  setType(ctx, 800, 18, DISPLAY_FAMILY, -0.01)
  ctx.fillStyle = INK
  ctx.fillText(texts.title, MARGIN, TITLE_BASELINE)
}

function drawTrail(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  em: number,
  streaks: readonly Streak[],
): void {
  ctx.lineWidth = STREAK_WEIGHT * em
  for (const [row, color, from, to] of streaks) {
    const rowY = y + (row - 1) * STREAK_PITCH * em
    ctx.strokeStyle = color
    ctx.beginPath()
    ctx.moveTo(x + from * em, rowY)
    ctx.lineTo(to === undefined ? SHEET_WIDTH_MM + em : x + to * em, rowY)
    ctx.stroke()
  }
}

function nameLines(certificate: AccountCertificate): string[] {
  const parts = [certificate.firstName, certificate.lastName]
    .map((part) => part.trim())
    .filter(Boolean)
  return parts.length > 0 ? parts : [fullName(certificate)]
}

function drawName(ctx: CanvasRenderingContext2D, certificate: AccountCertificate): void {
  const lines = nameLines(certificate)
  setType(ctx, 800, NAME_PT, DISPLAY_FAMILY, NAME_TRACKING)
  const widest = lines.reduce(
    (wide, line) => (ctx.measureText(line).width > ctx.measureText(wide).width ? line : wide),
    '',
  )
  const sizePt = fitSize(
    ctx,
    widest,
    NAME_WIDTH,
    800,
    DISPLAY_FAMILY,
    NAME_PT,
    NAME_MIN_PT,
    NAME_TRACKING,
  )
  const em = sizePt * PT_TO_MM

  ctx.fillStyle = INK
  lines.forEach((line, index) => {
    const shown = ellipsize(ctx, line, NAME_WIDTH)
    const baseline = NAME_BASELINE - (lines.length - 1 - index) * em * NAME_LEADING
    ctx.fillText(shown, MARGIN, baseline)
    const trailX = MARGIN + ctx.measureText(shown).width + TRAIL_GAP * em
    drawTrail(ctx, trailX, baseline - TRAIL_LIFT * em, em, TRAILS[index] ?? [])
  })
}

function ceremonialDate(certificate: AccountCertificate): string {
  const start = parseDateOnly(certificate.startsAt)
  const end = parseDateOnly(certificate.endsAt)
  if (!start) return ''
  if (!end || end <= start) return longDateFormatter.format(start)
  return longDateFormatter.formatRange(start, end)
}

function drawEvent(
  ctx: CanvasRenderingContext2D,
  certificate: AccountCertificate,
  texts: SheetTexts,
): void {
  setType(ctx, 400, 14, TEXT_FAMILY)
  ctx.fillStyle = MUTED
  ctx.fillText(texts.connector, MARGIN, CONNECTOR_BASELINE)

  const titlePt = fitSize(ctx, certificate.eventTitle, EVENT_WIDTH * 2, 700, DISPLAY_FAMILY, 24, 16)
  const leading = titlePt * PT_TO_MM * EVENT_LEADING
  const lines = wrapLines(ctx, certificate.eventTitle, EVENT_WIDTH, 2)
  ctx.fillStyle = INK
  lines.forEach((line, index) => {
    ctx.fillText(line, MARGIN, EVENT_BASELINE + index * leading)
  })

  setType(ctx, 500, 14, TEXT_FAMILY)
  ctx.fillStyle = MUTED
  ctx.fillText(
    ceremonialDate(certificate),
    MARGIN,
    EVENT_BASELINE + Math.max(lines.length - 1, 0) * leading + DATE_GAP,
  )
}

function drawIssuer(
  ctx: CanvasRenderingContext2D,
  logo: HTMLImageElement | null,
  texts: SheetTexts,
): void {
  if (logo) ctx.drawImage(logo, MARGIN, FOOT - LOGO_SIZE, LOGO_SIZE, LOGO_SIZE)

  setType(ctx, 800, 20, DISPLAY_FAMILY, -0.02)
  ctx.fillStyle = INK
  ctx.fillText(texts.brandStart, WORDMARK_X, WORDMARK_BASELINE)
  const startWidth = ctx.measureText(texts.brandStart).width
  ctx.fillStyle = ORANGE
  ctx.fillText(texts.brandEnd, WORDMARK_X + startWidth, WORDMARK_BASELINE)

  setType(ctx, 500, 10, TEXT_FAMILY)
  ctx.fillStyle = MUTED
  ctx.fillText(texts.issuer, WORDMARK_X, FOOT)
}

function drawRegistry(
  ctx: CanvasRenderingContext2D,
  certificate: AccountCertificate,
  texts: SheetTexts,
): void {
  ctx.textAlign = 'right'
  setType(ctx, 500, 10, TEXT_FAMILY)
  ctx.fillStyle = MUTED
  ctx.fillText(texts.registry, RIGHT, WORDMARK_BASELINE)

  setType(ctx, 600, 13, TEXT_FAMILY)
  ctx.fillStyle = INK
  ctx.fillText(certificate.code, RIGHT, FOOT)
  ctx.textAlign = 'left'
}

function paint(
  ctx: CanvasRenderingContext2D,
  certificate: AccountCertificate,
  logo: HTMLImageElement | null,
  texts: SheetTexts,
): void {
  ctx.fillStyle = PAPER
  ctx.fillRect(0, 0, SHEET_WIDTH_MM, SHEET_HEIGHT_MM)

  ctx.textAlign = 'left'
  ctx.textBaseline = 'alphabetic'
  ctx.lineCap = 'round'

  drawTitle(ctx, texts)
  drawName(ctx, certificate)
  drawEvent(ctx, certificate, texts)
  drawIssuer(ctx, logo, texts)
  drawRegistry(ctx, certificate, texts)
}

async function renderTo(
  canvas: HTMLCanvasElement,
  certificate: AccountCertificate,
  pxPerMm: number,
  t: Translate,
): Promise<void> {
  const [logo] = await Promise.all([loadLogo(), loadFonts()])

  canvas.width = Math.round(SHEET_WIDTH_MM * pxPerMm)
  canvas.height = Math.round(SHEET_HEIGHT_MM * pxPerMm)

  const ctx = canvas.getContext('2d')
  if (!ctx) throw renderError(t)

  ctx.scale(canvas.width / SHEET_WIDTH_MM, canvas.height / SHEET_HEIGHT_MM)
  paint(ctx, certificate, logo, sheetTexts(t))
}

/**
 * Paints the certificate onto an on-screen canvas at preview resolution, scaled by the device pixel
 * ratio (capped at 2), with the texts translated by `t`. Waits for the logo and fonts; a logo that
 * fails to load is left out, while fonts that fail to load or a missing 2D context reject.
 */
export async function renderCertificatePreview(
  canvas: HTMLCanvasElement,
  certificate: AccountCertificate,
  t: Translate,
): Promise<void> {
  const dpr = Math.min(window.devicePixelRatio || 1, MAX_PREVIEW_DPR)
  await renderTo(canvas, certificate, PREVIEW_PX_PER_MM * dpr, t)
}

function slug(value: string): string {
  return (
    value
      .normalize('NFD')
      .replace(/\p{Diacritic}/gu, '')
      .toLowerCase()
      .replace(/[^a-z0-9]+/gu, '-')
      .replace(/^-|-$/gu, '')
      .slice(0, 48) || 'certificate'
  )
}

function certificateFileName(
  certificate: AccountCertificate,
  extension: string,
  t: Translate,
): string {
  const prefix = t('pages.account.certificates.fileNamePrefix')
  return `${slug(prefix)}-${slug(certificate.eventTitle)}-${slug(fullName(certificate))}.${extension}`
}

function renderError(t: Translate): Error {
  return new Error(t('pages.account.certificates.renderError'))
}

function release(canvas: HTMLCanvasElement): void {
  canvas.width = 0
  canvas.height = 0
}

async function deflate(data: Uint8Array): Promise<Uint8Array> {
  const compressed = new Blob([data as BlobPart])
    .stream()
    .pipeThrough(new CompressionStream('deflate'))
  return new Uint8Array(await new Response(compressed).arrayBuffer())
}

function toRgb(image: ImageData): Uint8Array {
  const rgb = new Uint8Array(image.width * image.height * 3)
  const source = image.data
  for (let read = 0, write = 0; read < source.length; read += 4, write += 3) {
    rgb[write] = source[read] ?? 0
    rgb[write + 1] = source[read + 1] ?? 0
    rgb[write + 2] = source[read + 2] ?? 0
  }
  return rgb
}

function buildPdf(width: number, height: number, image: Uint8Array): Blob {
  const encoder = new TextEncoder()
  const parts: BlobPart[] = []
  const offsets: number[] = []
  let cursor = 0

  const push = (chunk: Uint8Array | string): void => {
    const bytes = typeof chunk === 'string' ? encoder.encode(chunk) : chunk
    parts.push(bytes as BlobPart)
    cursor += bytes.length
  }
  const openObject = (): void => {
    offsets.push(cursor)
  }

  const pageWidth = ((SHEET_WIDTH_MM * 72) / 25.4).toFixed(2)
  const pageHeight = ((SHEET_HEIGHT_MM * 72) / 25.4).toFixed(2)
  const content = `q ${pageWidth} 0 0 ${pageHeight} 0 0 cm /Im0 Do Q\n`

  push('%PDF-1.4\n')
  openObject()
  push('1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n')
  openObject()
  push('2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n')
  openObject()
  push(
    `3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 ${pageWidth} ${pageHeight}]` +
      ' /Resources << /XObject << /Im0 4 0 R >> >> /Contents 5 0 R >>\nendobj\n',
  )
  openObject()
  push(
    `4 0 obj\n<< /Type /XObject /Subtype /Image /Width ${width} /Height ${height}` +
      ' /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode' +
      ` /Length ${image.length} >>\nstream\n`,
  )
  push(image)
  push('\nendstream\nendobj\n')
  openObject()
  push(`5 0 obj\n<< /Length ${content.length} >>\nstream\n${content}endstream\nendobj\n`)

  const xrefOffset = cursor
  let xref = 'xref\n0 6\n0000000000 65535 f \n'
  for (const offset of offsets) {
    xref += `${String(offset).padStart(10, '0')} 00000 n \n`
  }
  push(xref)
  push(`trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n${xrefOffset}\n%%EOF\n`)

  return new Blob(parts, { type: 'application/pdf' })
}

/**
 * Renders the certificate off-screen at 300 DPI and downloads it as a PNG named after the event and
 * the participant. Rejects when the sheet cannot be painted or encoded.
 */
export async function downloadCertificatePng(
  certificate: AccountCertificate,
  t: Translate,
): Promise<void> {
  const canvas = document.createElement('canvas')
  try {
    await renderTo(canvas, certificate, EXPORT_PX_PER_MM, t)

    const blob = await new Promise<Blob | null>((resolve) => {
      canvas.toBlob(resolve, 'image/png')
    })
    if (!blob) throw renderError(t)

    downloadBlob(certificateFileName(certificate, 'png', t), blob)
  } finally {
    release(canvas)
  }
}

/**
 * Renders the certificate at 300 DPI and downloads it as a single-page A4 PDF built in the browser,
 * embedding the canvas as a deflate-compressed RGB image (no text layer).
 */
export async function downloadCertificatePdf(
  certificate: AccountCertificate,
  t: Translate,
): Promise<void> {
  const canvas = document.createElement('canvas')
  try {
    await renderTo(canvas, certificate, EXPORT_PX_PER_MM, t)

    const ctx = canvas.getContext('2d')
    if (!ctx) throw renderError(t)

    const image = ctx.getImageData(0, 0, canvas.width, canvas.height)
    const pdf = buildPdf(canvas.width, canvas.height, await deflate(toRgb(image)))

    downloadBlob(certificateFileName(certificate, 'pdf', t), pdf)
  } finally {
    release(canvas)
  }
}
